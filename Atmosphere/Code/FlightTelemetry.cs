using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class FlightTelemetry
{
	public static bool Finite(float x)
	{
		if (!float.IsNaN(x))
		{
			return !float.IsInfinity(x);
		}
		return false;
	}

	public static bool Finite(Vector3 v)
	{
		if (Finite(v.x) && Finite(v.y))
		{
			return Finite(v.z);
		}
		return false;
	}

	public static AircraftAttitude Orientation(Vector3 forward, Vector3 up)
	{
		AircraftAttitude result = default;
		if (!Finite(forward) || !Finite(up) || forward.sqrMagnitude < 1E-08f || up.sqrMagnitude < 1E-08f)
		{
			return result;
		}
		forward.Normalize();
		up = Vector3.ProjectOnPlane(up, forward);
		if (up.sqrMagnitude < 1E-08f)
		{
			return result;
		}
		up.Normalize();
		Vector3 normalized = Vector3.Cross(up, forward).normalized;
		result.Valid = true;
		result.Forward = forward;
		result.Up = up;
		result.Right = normalized;
		float num = Mathf.Sqrt(forward.x * forward.x + forward.z * forward.z);
		result.Pitch = Mathf.Atan2(forward.y, num) * 57.29578f;
		result.BankValid = (result.HeadingValid = num > 0.0001f);
		result.Bank = (result.BankValid ? (Mathf.Atan2(0f - normalized.y, up.y) * 57.29578f) : float.NaN);
		result.Heading = (result.HeadingValid ? Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * 57.29578f, 360f) : float.NaN);
		return result;
	}

	public static FlightReadings Sample(PlaneContainer plane, AtmosphereModel model)
	{
		FlightReadings result = default;
		if (!plane || model == null)
		{
			return result;
		}
		result.Attitude = Orientation(plane.Forward, plane.transform.up);
		Rigidbody component = plane.GetComponent<Rigidbody>();
		Vector3 position = plane.transform.position;
		Vector3 vector = (component ? component.linearVelocity : Vector3.zero);
		result.MotionValid = (bool)component && Finite(position) && Finite(vector);
		if (result.MotionValid)
		{
			result.Altitude = position.y - -9f;
			result.VerticalSpeed = vector.y;
			result.GroundSpeed = vector.magnitude;
			result.ClearanceValid = TerrainField.TryHeight(position, out var height);
			result.Clearance = (result.ClearanceValid ? (position.y - Mathf.Max(-4f, height)) : float.NaN);
			Vector3 vector2 = model.WindAt(position, result.ClearanceValid ? result.Clearance : 100f);
			result.Airspeed = (vector - vector2).magnitude;
			result.AirspeedValid = Finite(vector2) && Finite(result.Airspeed);
			result.TrackValid = new Vector2(vector.x, vector.z).sqrMagnitude >= 0.25f;
			result.Track = (result.TrackValid ? Mathf.Repeat(Mathf.Atan2(vector.x, vector.z) * 57.29578f, 360f) : float.NaN);
		}
		PlaneController component2 = plane.GetComponent<PlaneController>();
		result.PowerValid = (bool)component2 && Finite(component2.currentThrottle);
		if (result.PowerValid)
		{
			result.Throttle = component2.currentThrottle * 100f;
		}
		result.FuelValid = Finite(plane.fuel) && Finite(plane.fuelCapacity) && plane.fuelCapacity > 0f;
		result.FuelPercent = (result.FuelValid ? (Mathf.Clamp01(plane.fuel / plane.fuelCapacity) * 100f) : float.NaN);
		return result;
	}
}
