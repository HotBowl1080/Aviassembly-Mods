using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class GroundEffect
{
	private const float MaximumHeight = 5f;

	private const float MaximumDragReduction = 0.18f;

	internal static void Install(Harmony harmony)
	{
		harmony.Patch(AccessTools.DeclaredMethod(typeof(Wing), "ApplyDrag"), new HarmonyMethod(typeof(GroundEffect), "Apply"), null, null, new HarmonyMethod(typeof(GroundEffect), "Restore"), null);
	}

	private static void Apply(Wing __instance, Vector3 __1, out float? __state)
	{
		__state = null;
		Transform orientation = __instance.orientation;
		if ((bool)orientation && (bool)__instance.rb && !(__1.sqrMagnitude < 1f) && __instance.rb.TryGetComponent<PlaneContainer>(out var component) && Physics.Raycast(orientation.position, Vector3.down, out var hitInfo, 5f, component.groundedCheckLayerMask, QueryTriggerInteraction.Ignore) && !(hitInfo.rigidbody == __instance.rb) && !(hitInfo.normal.y < 0.65f))
		{
			float num = Reduction(hitInfo.distance, orientation.up.y);
			if (!(num <= 0f))
			{
				__state = __instance.dragForce;
				__instance.dragForce *= 1f - num;
			}
		}
	}

	internal static float Reduction(float height, float verticalAlignment)
	{
		float t = 1f - Mathf.InverseLerp(0.4f, 5f, height);
		float num = Mathf.Abs(verticalAlignment);
		return 0.18f * Mathf.SmoothStep(0f, 1f, t) * num * num;
	}

	private static void Restore(Wing __instance, float? __state)
	{
		if (__state.HasValue)
		{
			__instance.dragForce = __state.Value;
		}
	}
}
