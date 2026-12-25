using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class ArrivalRouteInfo
{
	internal static bool SameCourse(List<ArrivalGate> first, int firstGate, List<ArrivalGate> second, int secondGate)
	{
		if (first == null || second == null)
		{
			return false;
		}
		if (firstGate >= first.Count || secondGate >= second.Count)
		{
			if (firstGate >= first.Count)
			{
				return secondGate >= second.Count;
			}
			return false;
		}
		if (AlongCourse(first, firstGate, second, secondGate))
		{
			return AlongCourse(second, secondGate, first, firstGate);
		}
		return false;
	}

	private static bool AlongCourse(List<ArrivalGate> first, int firstGate, List<ArrivalGate> second, int secondGate)
	{
		for (int i = firstGate; i < first.Count; i++)
		{
			if (!NearCourse(first[i].Point, second, secondGate))
			{
				return false;
			}
			if (i > firstGate && !NearCourse((first[i - 1].Point + first[i].Point) * 0.5f, second, secondGate))
			{
				return false;
			}
		}
		return true;
	}

	private static bool NearCourse(Vector3 point, List<ArrivalGate> path, int firstGate)
	{
		Vector3 vector = path[firstGate].Point;
		for (int i = firstGate; i < path.Count; i++)
		{
			Vector3 point2 = path[i].Point;
			Vector3 vector2 = point2 - vector;
			float num = vector2.x * vector2.x + vector2.z * vector2.z;
			Vector3 vector3 = point - vector;
			float t = ((num < 0.01f) ? 0f : Mathf.Clamp01((vector3.x * vector2.x + vector3.z * vector2.z) / num));
			Vector3 vector4 = point - Vector3.LerpUnclamped(vector, point2, t);
			if (vector4.x * vector4.x + vector4.z * vector4.z <= 3600f && Mathf.Abs(vector4.y) <= 15f)
			{
				return true;
			}
			vector = point2;
		}
		return false;
	}

	internal static string Notice(List<ArrivalGate> path, int firstGate)
	{
		if (path == null || firstGate >= path.Count)
		{
			return "";
		}
		for (int i = firstGate + 1; i < path.Count; i++)
		{
			if (RunwayGlide.Steep(path[i - 1].Point, path[i].Point))
			{
				return "Steep entry";
			}
		}
		for (int j = firstGate + 1; j + 1 < path.Count; j++)
		{
			Vector3 vector = Vector3.ProjectOnPlane(path[j].Point - path[j - 1].Point, Vector3.up);
			Vector3 to = Vector3.ProjectOnPlane(path[j + 1].Point - path[j].Point, Vector3.up);
			if (Vector3.Angle(vector, to) > 24f)
			{
				return "Tight turn";
			}
		}
		int num = path.Count - 1;
		if (!path[num].StartsShortFinal && (num <= firstGate || !(Vector3.ProjectOnPlane(path[num].Point - path[num - 1].Point, Vector3.up).magnitude < 950f)))
		{
			return "";
		}
		return "Short final";
	}

	internal static string EntryReadout(ArrivalJoin join, Vector3 aircraft)
	{
		string text = Mathf.Floor(join.DistanceToEntry(aircraft)).ToString("#,0", CultureInfo.InvariantCulture) + " u to entry";
		float heightUnitsPerWorldUnit = NativeHudLayout.HeightUnitsPerWorldUnit;
		if (FlightTelemetry.Finite(heightUnitsPerWorldUnit))
		{
			text = text + "  |  GATE ALT " + ((join.Path[join.Gate].Point.y - -9f) * heightUnitsPerWorldUnit).ToString("0.0", CultureInfo.InvariantCulture);
		}
		return text;
	}
}
