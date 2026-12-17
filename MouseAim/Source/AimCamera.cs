using UnityEngine;

namespace MachWorks.MouseAim
{
    internal sealed class AimCamera
    {
        float heading, elevation, viewYaw, viewEl, lookYaw, lookEl, zoom = 1f, radius;
        float freshStockDistance, focus;
        Camera current;
        CameraPose stock, last, start;
        float elapsed, duration, arc;
        public bool Active => current;
        public float Progress => duration > 0f ? Mathf.SmoothStep(0f, 1f, elapsed / duration) : 1f;
        public Vector3 Aim { get; private set; }

        // Orbit the moving aircraft even when the pilot was looking sideways or aft.
        struct CameraPose
        {
            public Vector3 offset;
            public Quaternion rotation;
            public float fov;

            public static CameraPose Mix(CameraPose a, CameraPose b, float t, ref float arc)
            {
                if (t >= 1f) return b;
                if (t <= 0f) return a;
                var from = -a.offset.normalized;
                var to = -b.offset.normalized;
                if (from.sqrMagnitude < .5f || to.sqrMagnitude < .5f) return b;
                // Keep the same side if the relative angle crosses 180 during a blend.
                float initial = Azimuth(from);
                arc += Mathf.DeltaAngle(initial + arc, Azimuth(to));
                float yaw = initial + arc * t;
                float pitch = Mathf.Lerp(Elevation(from), Elevation(to), t);
                var orbit = Quaternion.Euler(-pitch, yaw, 0f);
                var biasA = Quaternion.Inverse(Quaternion.LookRotation(from)) * a.rotation;
                var biasB = Quaternion.Inverse(Quaternion.LookRotation(to)) * b.rotation;
                return new CameraPose {
                    offset = orbit * Vector3.back * Mathf.Lerp(a.offset.magnitude, b.offset.magnitude, t),
                    rotation = orbit * Quaternion.Slerp(biasA, biasB, t),
                    fov = Mathf.Lerp(a.fov, b.fov, t)
                };
            }
        }

        static float Azimuth(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        static float Elevation(Vector3 v) => Mathf.Asin(Mathf.Clamp(v.y, -1f, 1f)) * Mathf.Rad2Deg;

        public void Acquire(Vector3 direction)
        {
            heading = viewYaw = Azimuth(direction);
            elevation = viewEl = Mathf.Clamp(Elevation(direction), -89f, 89f);
            lookYaw = lookEl = 0f;
            if (!current) radius = 0f;
            Aim = direction.normalized;
        }

        public void Move(Vector2 delta, bool looking, float scroll, bool helicopter)
        {
            if (looking)
            {
                lookYaw = Mathf.DeltaAngle(0f, lookYaw + delta.x);
                lookEl = Mathf.Clamp(lookEl + delta.y, -83f - elevation, 83f - elevation);
            }
            else
            {
                heading = Mathf.DeltaAngle(0f, heading + delta.x);
                float limit = helicopter ? 35f : 89f;
                elevation = Mathf.Clamp(elevation + delta.y, -limit, limit);
                lookYaw = lookEl = 0f;
            }
            if (scroll != 0f) zoom = Mathf.Clamp(zoom * (scroll > 0f ? .90f : 1f / .90f), .70f, 1.75f);
            Aim = Quaternion.Euler(-elevation, heading, 0f) * Vector3.forward;
        }

        public void Follow(PlaneContainer plane, float dt, bool zoomIn)
        {
            // Follow the world-space marker with a little room between the marker and the nose.
            // Camera lag never changes the commanded direction, even through a 180 degree turn.
            float tailYaw = Mathf.Clamp(Mathf.DeltaAngle(heading, Azimuth(plane.Forward)) * .23f, -11f, 11f);
            float tailEl = Mathf.Clamp((Elevation(plane.Forward) - elevation) * .23f, -6f, 6f);
            float blend = 1f - Mathf.Exp(-12f * dt);
            viewYaw = Mathf.LerpAngle(viewYaw, heading + lookYaw + tailYaw, blend);
            viewEl = Mathf.Lerp(viewEl, elevation + lookEl + tailEl, blend);
            focus = Mathf.Lerp(focus, zoomIn ? 1f : 0f, blend);
            Vector3 origin = plane.transform.position;
            if (radius <= 0f) radius = Mathf.Max(3f, stock.offset.magnitude);
            if (freshStockDistance > 0f)
            {
                radius = Mathf.Lerp(radius, freshStockDistance, 1f - Mathf.Exp(-6f * Time.fixedDeltaTime));
                freshStockDistance = 0f;
            }
            float distance = radius * zoom;
            float orbit = Mathf.Clamp(viewEl - 14f + 3f * focus, -88f, 82f);
            // Avoid placing the camera under the runway when a taildragger pitches up.
            if (orbit > -2f && Physics.Raycast(origin, Vector3.down, out var ground, distance + 2f,
                plane.groundedCheckLayerMask, QueryTriggerInteraction.Ignore))
            {
                float maxSlope = Mathf.Clamp((ground.distance - 1.3f) / distance, -.2f, 1f);
                orbit = Mathf.Min(orbit, Mathf.Asin(maxSlope) * Mathf.Rad2Deg);
            }
            Vector3 back = Quaternion.Euler(-orbit, viewYaw, 0f) * Vector3.back;
            if (Physics.Raycast(origin, back, out var hit, distance + .4f, plane.groundedCheckLayerMask,
                QueryTriggerInteraction.Ignore))
                distance = Mathf.Clamp(hit.distance - .4f, 1f, distance);
            float sightLine = Mathf.Clamp(viewEl - 4f + 2f * focus, orbit - 8f, orbit + 12f);
            Render(origin, new CameraPose {
                offset = back * distance,
                rotation = Quaternion.Euler(-sightLine, viewYaw, 0f),
                fov = stock.fov * (1f - .43f * focus)
            }, dt);
        }

        public void StockCamera(Camera cam, Vector3 origin)
        {
            if (!cam) return;
            current = cam;
            stock.offset = cam.transform.position - origin;
            stock.rotation = cam.transform.rotation;
            stock.fov = cam.fieldOfView;
            freshStockDistance = stock.offset.magnitude;
        }

        public void Begin(Camera cam, Vector3 origin, bool returning)
        {
            if (current != cam)
            {
                StockCamera(cam, origin);
                last = stock;
                radius = 0f;
            }
            start = last;
            elapsed = arc = 0f;
            float angle = Quaternion.Angle(start.rotation, stock.rotation);
            duration = returning ? Mathf.Clamp(.4f + angle * .0025f, .4f, .85f) : .32f;
        }

        void Render(Vector3 origin, CameraPose target, float dt)
        {
            last = CameraPose.Mix(start, target, Progress, ref arc);
            current.transform.SetPositionAndRotation(origin + last.offset, last.rotation);
            current.fieldOfView = last.fov;
            elapsed += Mathf.Min(dt, .05f);
        }

        public void ReturnToGame(Vector3 origin, float dt)
        {
            if (elapsed >= duration)
            {
                Render(origin, stock, 0f);
                Release();
            }
            else Render(origin, stock, dt);
        }

        public void Release()
        {
            if (current) current.fieldOfView = stock.fov;
            current = null;
            focus = freshStockDistance = duration = elapsed = 0f;
        }
    }
}
