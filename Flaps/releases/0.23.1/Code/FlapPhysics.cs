using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(Wing), "UpdatePart")]
public static class FlapPhysics
{
	private static void Prefix(Wing __instance, out float __state)
	{
		__state = __instance.liftForce;
		FlapMarker component = __instance.GetComponent<FlapMarker>();
		if ((bool)component && component.IsReady)
		{
			__instance.liftForce *= 1f - 0.55f * component.SpoilerFraction;
		}
	}

	private static void Postfix(Wing __instance, PlaneContainer __0, float __state)
	{
		__instance.liftForce = __state;
		FlapMarker component = __instance.GetComponent<FlapMarker>();
		if (!component || !component.CanOperate(__0) || !__instance.orientation)
		{
			return;
		}
		if (component.NativeSurface != null)
		{
			component.NativeSurface.ApplyForces(__0, component.CurrentAngle);
			return;
		}
		if (component.IsStraight)
		{
			if (!__0 || !__0.FlightModeInitialized || !component.CanOperate(__0))
			{
				return;
			}
			float num = __instance.GetWingArea() * Mathf.Max(0f, __instance.liftForce);
			float num2 = 0f;
			foreach (PlanePart planePart in __0.planeParts)
			{
				Wing wing = planePart as Wing;
				if ((bool)wing && wing.isActiveAndEnabled && wing.gameObject.activeInHierarchy && wing.rb == __instance.rb)
				{
					num2 += wing.GetWingArea() * Mathf.Max(0f, wing.liftForce);
				}
			}
			StraightWingAerodynamics.Forces forces = StraightWingAerodynamics.Evaluate(__instance.rb.GetPointVelocity(__instance.orientation.position), __instance.orientation.forward, __instance.orientation.right, Mathf.Sign(__instance.transform.localScale.y), component.CurrentAngle, component.FlapAreaFraction, __instance.GetWingArea(), __instance.liftForce, __instance.dragForce, __0.GravityMultiplier, __0.liftMultiplier, __instance.rb.mass, __0.RealGravity, (num2 > 0f) ? (num / num2) : 0f);
			__instance.rb.AddForceAtPosition(forces.lift, __0.GetLiftOrigin());
			__instance.rb.AddForce(forces.drag);
			return;
		}
		float spoilerFraction = component.SpoilerFraction;
		__0.airbreakDrag += 0.65f * spoilerFraction;
		if (spoilerFraction > 0f && __0.IsGrounded())
		{
			Vector3 vector = Vector3.ProjectOnPlane(__instance.rb.linearVelocity, Vector3.up);
			int num3 = 0;
			foreach (FlapMarker fittedWing in FlapsPlugin.fittedWings)
			{
				if ((bool)fittedWing && fittedWing.HasSpoilers && fittedWing.CanOperate(__0))
				{
					num3++;
				}
			}
			float num4 = Mathf.Min(2f, vector.magnitude / (Time.fixedDeltaTime * (float)Mathf.Max(1, num3)));
			__instance.rb.AddForce(-vector.normalized * num4 * spoilerFraction, ForceMode.Acceleration);
		}
		if (component.HasFlaps && FlapsPlugin.stage != 0)
		{
			Vector3 pointVelocity = __instance.rb.GetPointVelocity(__instance.orientation.position);
			float magnitude = pointVelocity.magnitude;
			if (!(magnitude < 0.1f))
			{
				float num5 = BigWingPreset.Angle(FlapsPlugin.stage) / 30f;
				float num6 = magnitude * magnitude * __instance.GetWingArea() * __instance.liftForce * __0.GravityMultiplier * __0.liftMultiplier;
				float num7 = (component.IsStraight ? 0f : (0.08f * BigWingPreset.SlatExtension(BigWingPreset.Angle(FlapsPlugin.stage))));
				Vector3 vector2 = Vector3.ProjectOnPlane(__instance.rb.transform.up, pointVelocity.normalized).normalized * num6 * (0.25f * num5 + num7) * (1f - 0.55f * spoilerFraction);
				Vector3 vector3 = -pointVelocity.normalized * num6 * 0.18f * num5;
				__instance.rb.AddForceAtPosition(vector2 + vector3, __instance.orientation.position);
			}
		}
	}
}
