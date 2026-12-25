using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MachWorks.BackCountryOperations;

internal static class BushGroundHandling
{
	private static readonly AccessTools.FieldRef<PlaneContainer, List<PlanePart>> PlaneParts = AccessTools.FieldRefAccess<PlaneContainer, List<PlanePart>>("planeParts");

	private static readonly Action<PlaneController, Vector3> ApplyPitchTorque = AccessTools.MethodDelegate<Action<PlaneController, Vector3>>(AccessTools.DeclaredMethod(typeof(PlaneController), "ApplyInertiaTensorAjustedTorque"));

	internal static bool Braking
	{
		get
		{
			Keyboard current = Keyboard.current;
			if (current != null && current.bKey.isPressed && (bool)Singleton<InputManager>.Instance)
			{
				return !Singleton<InputManager>.Instance.currentInputBlocker;
			}
			return false;
		}
	}

	internal static bool IsTailwheel(Wheel wheel, BushWheelPart gear)
	{
		if ((bool)gear)
		{
			return gear.IsTailwheel;
		}
		BuildingPart componentInParent = wheel.GetComponentInParent<BuildingPart>();
		if ((bool)componentInParent)
		{
			return componentInParent.name.StartsWith("SmallRearWheel", StringComparison.Ordinal);
		}
		return false;
	}

	internal static void BrakeWheel(Wheel wheel, BushWheelPart gear)
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if ((bool)wheel.rb && (bool)instance && instance.FlightModeInitialized)
		{
			Vector3 normalized = wheel.transform.TransformVector(Vector3.up).normalized;
			Vector3 origin = wheel.transform.position + normalized * wheel.rayUpOffset;
			float num = wheel.suspentionLength + wheel.rayUpOffset;
			if ((((bool)gear && gear.Large) ? gear.CastContact(origin, -normalized, out var hit, num, wheel.layerMask) : Physics.Raycast(origin, -normalized, out hit, num, wheel.layerMask)) && !(hit.rigidbody == wheel.rb))
			{
				float num2 = Mathf.Clamp01((num - hit.distance) / Mathf.Max(0.05f, wheel.suspentionLength));
				Vector3 normalized2 = Vector3.ProjectOnPlane(instance.Forward, hit.normal).normalized;
				Vector3 pointVelocity = wheel.rb.GetPointVelocity(wheel.transform.position);
				float num3 = Vector3.Dot(pointVelocity, normalized2);
				float num4 = (((bool)gear && gear.UpgradedBrakes) ? 0.34f : 0.19f);
				float num5 = wheel.suspensionStrenth * instance.GravityMultiplier * num2 * Mathf.Clamp(num3 * 0.28f, 0f - num4, num4) * SurfaceHandling.MovingContact(hit, pointVelocity).z;
				Vector3 position = Vector3.Lerp(wheel.transform.position, hit.point, 0.8f);
				wheel.rb.AddForceAtPosition(-normalized2 * num5, position);
			}
		}
	}

	internal static void AssistTailLift(PlaneController __instance, PlaneContainer ___container, Rigidbody ___rb, InputManager ___inputManager, float ___pitchControlSurfaceLift, float ___pitchForce)
	{
		if (!___container || !___rb || !___inputManager || (bool)___inputManager.currentInputBlocker || ___inputManager.pitchInput <= 0f || ___pitchControlSurfaceLift <= 0f || !___container.FlightModeInitialized || __instance.currentThrottle <= 0.14f)
		{
			return;
		}
		Vector3 forward = ___container.Forward;
		float value = Vector3.Dot(___rb.linearVelocity, forward);
		float num = Mathf.InverseLerp(1.2f, 6f, value) * (1f - Mathf.InverseLerp(16f, 34f, value));
		if (!(num <= 0f) && ___container.IsGrounded())
		{
			List<PlanePart> list = PlaneParts(___container);
			if (list != null && list.Exists((PlanePart part) => part is Wheel wheel && IsTailwheel(wheel, wheel.GetComponent<BushWheelPart>())))
			{
				float num2 = Mathf.InverseLerp(0.14f, 0.8f, __instance.currentThrottle);
				float num3 = Mathf.Clamp01(___pitchControlSurfaceLift * 40f);
				Vector3 normalized = Vector3.Cross(-forward, __instance.transform.up).normalized;
				ApplyPitchTorque(__instance, normalized * (___pitchForce * 0.095f * num * num2 * num3 * Mathf.Clamp01(___inputManager.pitchInput)));
			}
		}
	}
}
