using UnityEngine;

namespace MachWorks.MouseAim
{
    // The controller works in radians. Positive rates mean right wing down, nose up and nose right.
    internal sealed class Instructor
    {
        const float D = Mathf.Deg2Rad;
        readonly Servo aileron = new Servo(), elevator = new Servo(), rudder = new Servo();
        float turnSide = 1f;
        float clearance;
        bool haveClearance;

        public void Reset()
        {
            aileron.Reset();
            elevator.Reset();
            rudder.Reset();
            turnSide = 1f;
            haveClearance = false;
        }

        // Avoid a second scan/array of every renderer on each physics step.
        float Height(PlaneContainer plane, Rigidbody rb)
        {
            Vector3 centre = rb.worldCenterOfMass;
            if (!haveClearance)
            {
                clearance = Mathf.Clamp(centre.y - plane.GetRigidBodyBounds().min.y, .35f, 6f);
                haveClearance = true;
            }
            return Physics.Raycast(centre, Vector3.down, out var ground, 48f, plane.groundedCheckLayerMask,
                QueryTriggerInteraction.Ignore) ? ground.distance - clearance : centre.y - clearance;
        }

        public Vector3 Fly(PlaneController pc, PlaneContainer plane, Rigidbody rb, InputManager input,
            Vector3 aim, float maxBank, float response, out float extraYaw)
        {
            extraYaw = 0f;
            Vector3 nose = plane.Forward.normalized;
            Vector3 right = Vector3.Cross(plane.transform.up, nose).normalized;
            Vector3 up = Vector3.Cross(nose, right);
            Vector3 omega = rb.angularVelocity;
            float roll = -Vector3.Dot(omega, nose);
            float pitch = -Vector3.Dot(omega, right);
            float yaw = Vector3.Dot(omega, up);
            Vector3 velocity = rb.linearVelocity;
            float speed = velocity.magnitude;
            float ahead = Vector3.Dot(velocity, nose);
            float alignment = ahead / Mathf.Max(.01f, speed);
            float height = Height(plane, rb);
            float airborne = Ease(.65f, 3.8f, height);
            float bankFreedom = Ease(.85f, 18f, height) * Ease(6f, 25f, ahead);
            float dt = Time.fixedDeltaTime;

            // Resolve a world-space heading and elevation before rotating into the banked aircraft's axes.
            Vector3 flat = Vector3.ProjectOnPlane(nose, Vector3.up);
            float horizontal = flat.magnitude;
            Vector3 levelRight = horizontal > .001f ? Vector3.Cross(Vector3.up, flat / horizontal) : right;
            Vector3 levelUp = Vector3.Cross(nose, levelRight);
            float sinBank = Vector3.Dot(up, levelRight);
            float cosBank = Vector3.Dot(up, levelUp);
            float bank = Mathf.Atan2(sinBank, cosBank);
            float heading = Mathf.Atan2(Vector3.Dot(aim, levelRight), Vector3.Dot(aim, flat.normalized));
            // Remember the chosen side through the small discontinuity directly aft.
            if (Mathf.Abs(heading) < 175f * D && Mathf.Abs(heading) > 1f * D)
                turnSide = Mathf.Sign(heading);
            if (Mathf.Abs(heading) >= 178f * D) heading = Mathf.Abs(heading) * turnSide;
            float elevation = Elevation(aim) - Elevation(nose);
            float turning = pitch * sinBank + yaw * cosBank;
            float vertical = Ease(.04f, .34f, horizontal);
            float pathError = heading * Mathf.Max(.12f, horizontal);
            // Match the available roll and pitch authority in PlaneController.
            float flow = Mathf.Clamp01(speed / 50f);
            float handicap = .4f + .6f * Mathf.InverseLerp(50f, 0f, plane.GetMass() * 15f);
            float rollPower = 3.5f * Mathf.Lerp(flow, 1f, plane.helicopter) *
                Mathf.Clamp01(pc.rollControlSurfaceLift * 150f * handicap + plane.helicopter);
            float pitchPower = pc.pitchForce * Mathf.Lerp(flow * alignment, 1f, plane.helicopter) *
                Mathf.Clamp01(handicap + pc.pitchControlSurfaceLift * 40f);

            if (plane.helicopter >= .5f)
            {
                // Rotate around the mast in a hover. As forward speed builds, lean into
                // turns gently. Keep pitch independent of the direction of travel.
                float spin = Rate(heading, 2.5f * response, .56f, 1.8f);
                float tilt = Mathf.Min(maxBank, 20f) * D * Ease(3f, 24f, ahead) *
                    Ease(.4f, 7f, height) * Mathf.Clamp(spin / .56f, -1f, 1f);
                float level = Mathf.DeltaAngle(bank * Mathf.Rad2Deg, tilt * Mathf.Rad2Deg) * D;
                float cyclic = Rate(elevation, 2.5f * response, .85f, 1.8f);
                float turn = spin * horizontal;
                float rollGoal = Rate(level, 2.8f * response, 1.15f, 2f) - spin * nose.y;
                float pitchGoal = cyclic * cosBank + turn * sinBank;
                float yawGoal = turn * cosBank - cyclic * sinBank;
                // The game scales rudder torque by signed forward airflow. Supply only
                // the difference from full rudder authority, including in reverse flight.
                float native = pc.yawForce * Mathf.Clamp01(speed / 10f) * alignment;
                extraYaw = Mathf.Max(0f, 6f - native);
                return new Vector3(
                    aileron.Step(roll, rollGoal, rollPower, plane.rollDrag, rb.angularDamping, dt, input.rollInput, airborne),
                    -elevator.Step(pitch, pitchGoal, pitchPower, plane.pitchDrag, rb.angularDamping, dt, -input.pitchInput, airborne),
                    rudder.Step(yaw, yawGoal, 6f, .2f, rb.angularDamping, dt, input.yawInput, airborne));
            }

            // Start rolling out before the nose reaches the marker. A high target calls for more
            // elevator and less bank. Tiny lateral errors can be handled almost entirely with rudder.
            float lead = Mathf.Clamp(turning * .31f, -.65f, .65f);
            float remaining = Mathf.Sign(pathError) * Mathf.Max(0f, Mathf.Abs(pathError) -
                Mathf.Max(0f, Mathf.Sign(pathError) * lead));
            float targetBank = Mathf.Atan2(remaining, .255f + Mathf.Max(0f, elevation));
            targetBank *= Ease(3f * D, 19f * D, Mathf.Abs(remaining));
            float bankLimit = maxBank * D * bankFreedom;
            targetBank = Mathf.Clamp(targetBank, -bankLimit, bankLimit);
            float bankError = Mathf.DeltaAngle(bank * Mathf.Rad2Deg, targetBank * Mathf.Rad2Deg) * D;
            float targetRoll = Rate(bankError, 3.1f * response, 1.55f, 3.0f) * vertical;
            targetRoll -= Mathf.Clamp(turning * nose.y / Mathf.Max(horizontal, .25f), -.85f, .85f) * vertical;

            // As the wings come over, trade rudder for the stronger elevator. At high speed
            // a large rudder command with wings level rapidly builds sideslip.
            float lateralLimit = .32f + .58f * sinBank * sinBank;
            float targetTurn = Rate(pathError, 2.65f * response, lateralLimit, 1.95f);
            float targetClimb = Rate(elevation, 2.7f * response, 1.02f, 2.25f);
            float targetPitch = targetClimb * cosBank + targetTurn * sinBank;
            float targetYaw = targetTurn * cosBank - targetClimb * sinBank;

            // The horizon has no stable heading at the poles. Use the shortest local arc there.
            float dot = Mathf.Clamp(Vector3.Dot(aim, nose), -1f, 1f);
            Vector3 tangent = (aim - nose * dot).normalized * Rate(Mathf.Acos(dot), 2.5f * response, 1f, 2f);
            targetPitch = Mathf.Lerp(Vector3.Dot(tangent, up), targetPitch, vertical);
            targetYaw = Mathf.Lerp(Vector3.Dot(tangent, right), targetYaw, vertical);

            // Limit skidding and excessive incidence in hard turns, then relax near the marker.
            float pressure = Ease(9f, 26f, ahead) * airborne;
            float aoa = Mathf.Atan2(-Vector3.Dot(velocity, up), Mathf.Max(1f, ahead));
            float slip = Mathf.Atan2(Vector3.Dot(velocity, right), Mathf.Max(1f, ahead));
            float hard = Ease(.08f, .35f, Mathf.Abs(pathError)) * pressure * vertical;
            targetYaw = Mathf.Clamp(targetYaw, -.47f, .47f);
            float yawCorrection = hard * Mathf.Clamp(slip * .75f, -.13f, .13f);
            targetYaw = Mathf.Clamp(targetYaw + yawCorrection, -.47f, .47f);
            targetPitch += yawCorrection * sinBank * Mathf.Max(0f, cosBank);
            targetPitch -= pressure * Mathf.Clamp(aoa - Mathf.Clamp(aoa, -23f * D, 29f * D), -.5f, .5f) * 2.2f;
            targetPitch = Mathf.Lerp(Mathf.Clamp(targetPitch, -.24f, .46f), targetPitch, airborne);
            targetYaw = Mathf.Lerp(Mathf.Clamp(heading * 2.2f, -.34f, .34f), targetYaw, airborne);

            float yawPower = 6f * Mathf.Clamp01(speed / 10f) * alignment * (height < 1f ? 1.25f : 1f);

            return new Vector3(
                aileron.Step(roll, targetRoll, rollPower, plane.rollDrag, rb.angularDamping, dt, input.rollInput, airborne),
                -elevator.Step(pitch, targetPitch, pitchPower, plane.pitchDrag, rb.angularDamping, dt, -input.pitchInput, airborne),
                rudder.Step(yaw, targetYaw, yawPower, .2f, rb.angularDamping, dt, input.yawInput, airborne));
        }

        static float Elevation(Vector3 v) => Mathf.Asin(Mathf.Clamp(v.y, -1f, 1f));
        static float Ease(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
        static float Rate(float error, float gain, float limit, float braking) =>
            Mathf.Sign(error) * Mathf.Min(limit, Mathf.Min(Mathf.Abs(error) * gain,
                Mathf.Sqrt(2f * braking * Mathf.Abs(error))));

        sealed class Servo
        {
            float predicted, trim;
            bool tracking;

            public void Reset() { tracking = false; trim = 0f; }

            public float Step(float rate, float goal, float power, float drag, float damping,
                float dt, float manual, float airborne)
            {
                if (Mathf.Abs(manual) > .025f || power < .025f)
                {
                    Reset();
                    return Mathf.Abs(manual) > .025f ? manual : 0f;
                }
                // Estimate persistent moments from the previous prediction error, including asymmetric
                // thrust and the game's slip stabilizer. Discard corrections on ground contact.
                float retain = Mathf.Clamp01(1f - damping * dt);
                float loss = (1f - retain * (1f - drag)) / dt;
                float authority = Mathf.Max(.02f, power * retain);
                if (tracking)
                {
                    float residual = Mathf.Clamp((rate - predicted) / dt, -authority, authority);
                    trim = Mathf.Lerp(trim, residual, 7f * dt) * airborne;
                }
                float accel = (goal - rate) * 8.5f + loss * goal - trim;
                float command = Mathf.Clamp(accel / authority, -1f, 1f);
                predicted = rate + (command * authority - rate * loss) * dt;
                tracking = true;
                return command;
            }
        }
    }
}

