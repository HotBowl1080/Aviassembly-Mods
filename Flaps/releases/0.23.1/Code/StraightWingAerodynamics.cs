using System;
using UnityEngine;

internal static class StraightWingAerodynamics
{
	internal struct Forces
	{
		internal Vector3 lift;

		internal Vector3 drag;
	}

	internal static Forces Evaluate(Vector3 velocity, Vector3 forward, Vector3 span, float mirrorSign, float angle, float flapAreaFraction, float wingArea, float liftCoefficient, float dragCoefficient, float gravityMultiplier, float liftMultiplier, float mass, float gravity, float supportShare)
	{
		Forces result = default;
		float magnitude = velocity.magnitude;
		if (magnitude < 0.1f || angle <= 0f || wingArea <= 0f || mass <= 0f)
		{
			return result;
		}
		Vector3 vector = velocity / magnitude;
		float num = Mathf.Clamp01(Vector3.Dot(vector, forward.normalized));
		float num2 = Mathf.Clamp01(flapAreaFraction) * num * num;
		float num3 = Mathf.Clamp(angle, 0f, 30f) * (MathF.PI / 180f);
		float num4 = magnitude * magnitude * wingArea;
		float a = num4 * Mathf.Max(0f, liftCoefficient) * Mathf.Max(0f, gravityMultiplier) * Mathf.Max(0f, liftMultiplier) * num2 * 0.5f * (float)Math.Sin(2f * num3);
		float num5 = (float)Math.Sin(num3);
		float a2 = num4 * magnitude * Mathf.Max(0f, dragCoefficient) * num2 * num5 * num5;
		float num6 = mass * Math.Abs(gravity) * Mathf.Clamp01(supportShare);
		a = Mathf.Min(a, num6 * 0.25f);
		a2 = Mathf.Min(a2, num6 * 0.04f);
		result.lift = Vector3.Cross(vector, span.normalized) * ((mirrorSign < 0f) ? (-1f) : 1f) * a;
		result.drag = -vector * a2;
		return result;
	}
}
