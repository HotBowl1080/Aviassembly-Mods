using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class LandingIntercept
{
	internal const float MaxHeight = 560f;

	internal static float StartRange => Mathf.Max(7800f, ApproachZones.PreferredApproachLimit + 1600f);

	internal static float ReleaseRange => StartRange + 1000f;

	internal static bool CanStart(Vector3 field, Vector3 aircraft, Vector3 velocity, bool grounded, bool manual)
	{
		Vector3 vector = field - aircraft;
		float num = 0f - vector.y;
		vector.y = 0f;
		if (grounded || vector.sqrMagnitude > StartRange * StartRange || num > 560f)
		{
			return false;
		}
		if (manual)
		{
			return true;
		}
		if (velocity.y <= 2.5f)
		{
			return Vector3.Dot(vector.normalized, velocity) > 4f;
		}
		return false;
	}

	internal static bool Leaving(Vector3 field, Vector3 aircraft)
	{
		Vector3 vector = aircraft - field;
		if (!(vector.y > 730f))
		{
			return vector.x * vector.x + vector.z * vector.z > ReleaseRange * ReleaseRange;
		}
		return true;
	}

	internal static bool OnCenterline(ArrivalEnd end, ArrivalGate gate)
	{
		if (Mathf.Abs(Vector3.Dot(gate.Point - end.Threshold, end.Right)) < 4f)
		{
			return Vector3.Dot(gate.Normal, end.Forward) > 0.95f;
		}
		return false;
	}

	internal static int Find(ArrivalEnd end, List<ArrivalGate> path, Vector3 aircraft, Vector3 heading, bool finalOnly, ArrivalPath.Surface terrain)
	{
		heading.y = 0f;
		if (path == null || path.Count == 0 || heading.sqrMagnitude < 4f || (end.IsRunway && Vector3.Dot(aircraft - end.Threshold, end.Forward) >= 0f))
		{
			return -1;
		}
		ArrivalGate arrivalGate = path[0];
		if (finalOnly && end.IsRunway && !OnCenterline(end, arrivalGate))
		{
			return -1;
		}
		Vector3 vector = Vector3.ProjectOnPlane(arrivalGate.Point - aircraft, Vector3.up);
		float num = ((path.Count == 1 && end.IsRunway) ? 1450 : 4200);
		if (vector.sqrMagnitude > num * num || Vector3.Angle(vector, arrivalGate.Normal) > (float)((path.Count == 1) ? 18 : 32))
		{
			return -1;
		}
		if (!ReturnPath.CanJoin(aircraft, heading, arrivalGate, terrain))
		{
			return -1;
		}
		return 0;
	}
}
