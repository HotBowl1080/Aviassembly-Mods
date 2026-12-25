using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class FlightTelemetry
{
	internal static bool Finite(float value)
	{
		if (!float.IsNaN(value))
		{
			return !float.IsInfinity(value);
		}
		return false;
	}

	internal static bool Finite(Vector3 value)
	{
		if (Finite(value.x) && Finite(value.y))
		{
			return Finite(value.z);
		}
		return false;
	}

	internal static bool TryAltitude(PlaneContainer plane, out float altitude)
	{
		altitude = 0f;
		if (!plane || !plane.TryGetComponent<Rigidbody>(out var component))
		{
			return false;
		}
		Vector3 position = plane.transform.position;
		if (!Finite(position) || !Finite(component.linearVelocity))
		{
			return false;
		}
		altitude = position.y - -9f;
		return true;
	}

	internal static float Heading(Vector3 direction)
	{
		if (!(new Vector2(direction.x, direction.z).sqrMagnitude < 1E-06f))
		{
			return Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * 57.29578f, 360f);
		}
		return float.NaN;
	}
}
