using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal readonly struct ArrivalJoin
{
	internal delegate bool Sight(Vector3 from, Vector3 to, out bool incomplete);

	internal enum SurveyStatus
	{
		Ready,
		Checking,
		Blocked,
		Unavailable,
		NoCourse
	}

	internal readonly List<ArrivalGate> Path;

	internal readonly int Gate;

	internal readonly List<Vector3> Connector;

	private readonly int legEnd;

	private readonly Vector3 surveyedFrom;

	private const float MaxClimbGrade = 0.22f;

	private const float MaxDescentGrade = 0.19f;

	private const float WidthTransition = 160f;

	private ArrivalJoin(List<ArrivalGate> path, int gate, List<Vector3> connector)
		: this(path, gate, connector, 0, default)
	{
	}

	private ArrivalJoin(List<ArrivalGate> path, int gate, List<Vector3> connector, int legEnd, Vector3 surveyedFrom)
	{
		Path = path;
		Gate = gate;
		Connector = connector;
		this.legEnd = legEnd;
		this.surveyedFrom = surveyedFrom;
	}

	private static Vector3 Flat(Vector3 value)
	{
		return new Vector3(value.x, 0f, value.z);
	}

	internal static ArrivalJoin Select(ArrivalEnd end, IReadOnlyList<List<ArrivalGate>> paths, bool finalOnly, Vector3 aircraft, Vector3 velocity, bool grounded, ArrivalJoin previous)
	{
		using (IEnumerator<ArrivalJoin> enumerator = Candidates(end, paths, finalOnly, aircraft, velocity, grounded, previous).GetEnumerator())
		{
			if (enumerator.MoveNext())
			{
				return enumerator.Current;
			}
		}
		return default;
	}

	private static IEnumerable<ArrivalJoin> Candidates(ArrivalEnd end, IReadOnlyList<List<ArrivalGate>> paths, bool finalOnly, Vector3 aircraft, Vector3 velocity, bool grounded, ArrivalJoin previous)
	{
		Vector3 vector = Flat(velocity);
		float num = Mathf.Max(grounded ? 50 : 30, vector.magnitude);
		float num2 = Mathf.Clamp(num * num / 11f, 180f, 1250f);
		float num3 = Mathf.Clamp(num * 6f, 220f, 900f);
		bool flag = !grounded && vector.sqrMagnitude > 25f;
		List<(List<ArrivalGate>, ReturnPath.Circuit, float)> list = new List<(List<ArrivalGate>, ReturnPath.Circuit, float)>();
		foreach (List<ArrivalGate> path in paths)
		{
			if (path.Count == 0)
			{
				continue;
			}
			ArrivalGate gate = path[0];
			if (finalOnly && end.IsRunway && !LandingIntercept.OnCenterline(end, gate))
			{
				continue;
			}
			Vector3 point = ArrivalLeg.LandingGate(end, path[path.Count - 1]).Point;
			float num4 = 0f;
			for (int num5 = path.Count - 1; num5 >= 0; num5--)
			{
				num4 += Flat(point - path[num5].Point).magnitude;
				point = path[num5].Point;
			}
			Vector3 vector2 = Flat(gate.Point - aircraft);
			Vector3 normalized = Flat(gate.Normal).normalized;
			bool flag2 = end.IsRunway && path.Count == 1;
			bool num6 = ((vector2.sqrMagnitude < 900f && Vector3.Dot(vector2, normalized) >= 0f && Mathf.Abs(aircraft.y - gate.Point.y) <= gate.Height * 0.5f) & flag) && Vector3.Angle(vector, normalized) <= 12f;
			Vector3 vector3 = (flag ? vector.normalized : vector2.normalized);
			if (vector3.sqrMagnitude < 0.5f)
			{
				vector3 = normalized;
			}
			float num7 = vector2.magnitude;
			float num8 = Vector3.Angle(vector3, vector2);
			bool flag3 = num6 || (Vector3.Dot(vector2, normalized) > 0f && Vector3.Angle(vector2, normalized) <= (float)(flag2 ? 12 : 28) && (num8 <= 8f || (num8 <= 32f && num7 > num3 * 0.4f + num2 * Mathf.Tan(num8 * (MathF.PI / 180f) * 0.5f))));
			ReturnPath.Circuit circuit = null;
			if (!flag3)
			{
				Vector3 vector4 = gate.Point - normalized * num3;
				if (!flag && Flat(vector4 - aircraft).sqrMagnitude > 100f)
				{
					vector3 = Flat(vector4 - aircraft).normalized;
				}
				circuit = ReturnPath.PreviewTurn(aircraft, vector3, vector4, normalized, num2);
				if (circuit == null)
				{
					continue;
				}
				num7 = circuit.Cost + num3;
			}
			float item = num7 + num4 + (float)((flag2 && !flag3) ? 280 : 0) - (float)((path == previous.Path) ? 100 : 0);
			list.Add((path, circuit, item));
		}
		list.Sort(((List<ArrivalGate> Path, ReturnPath.Circuit Turn, float Score) a, (List<ArrivalGate> Path, ReturnPath.Circuit Turn, float Score) b) => a.Score.CompareTo(b.Score));
		foreach (var item2 in list)
		{
			List<Vector3> connector = ((item2.Item2 == null) ? null : ReturnPath.PreviewTrack(item2.Item2, aircraft, item2.Item1[0].Point));
			yield return new ArrivalJoin(item2.Item1, 0, connector);
		}
	}

	internal static IEnumerable<(ArrivalJoin Join, SurveyStatus Status)> Survey(ArrivalEnd end, IReadOnlyList<List<ArrivalGate>> paths, bool finalOnly, Vector3 aircraft, Vector3 velocity, ArrivalJoin previous, Sight sight)
	{
		bool blocked = false;
		bool unknown = false;
		foreach (ArrivalJoin candidate in Candidates(end, paths, finalOnly, aircraft, velocity, grounded: false, previous))
		{
			ArrivalGate gate = candidate.Path[candidate.Gate];
			List<Vector3> track = candidate.Connector ?? new List<Vector3> { aircraft, gate.Point };
			float length = 0f;
			for (int i = 1; i < track.Count; i++)
			{
				length += Flat(track[i] - track[i - 1]).magnitude;
			}
			float rise = gate.Point.y - aircraft.y;
			if (length < 1f || rise > length * 0.22f + 0.15f || 0f - rise > length * 0.19f + 0.15f)
			{
				continue;
			}
			List<Vector3> course = ElevationProfile(track, aircraft, gate.Point.y, length);
			SurveyStatus result = SurveyStatus.NoCourse;
			foreach (SurveyStatus item2 in CheckCourse(course, gate.Width, sight))
			{
				result = item2;
				yield return (Join: default, Status: SurveyStatus.Checking);
			}
			bool climbFirst = result == SurveyStatus.Blocked && velocity.y > 1f && rise > 3f && rise / 0.22f < length - 160f;
			if (climbFirst)
			{
				blocked = true;
				course = ElevationProfile(track, aircraft, gate.Point.y, rise / 0.22f);
				foreach (SurveyStatus item3 in CheckCourse(course, gate.Width, sight))
				{
					result = item3;
					yield return (Join: default, Status: SurveyStatus.Checking);
				}
			}
			if (result == SurveyStatus.Ready)
			{
				List<Vector3> connector = (((candidate.Connector != null) | climbFirst) ? course : null);
				yield return (Join: new ArrivalJoin(candidate.Path, candidate.Gate, connector, 1, aircraft), Status: SurveyStatus.Ready);
				yield break;
			}
			unknown |= result == SurveyStatus.Unavailable;
			blocked |= result == SurveyStatus.Blocked;
		}
		SurveyStatus item;
		if (unknown)
		{
			item = SurveyStatus.Unavailable;
		}
		else
		{
			item = (blocked ? SurveyStatus.Blocked : SurveyStatus.NoCourse);
		}
		yield return (Join: default, Status: item);
	}

	private static List<Vector3> ElevationProfile(List<Vector3> track, Vector3 aircraft, float target, float climbDistance)
	{
		List<Vector3> list = new List<Vector3>(track.Count + 1) { aircraft };
		float num = 0f;
		for (int i = 1; i < track.Count; i++)
		{
			Vector3 vector = track[i];
			float magnitude = Flat(vector - track[i - 1]).magnitude;
			if (!(magnitude < 0.0001f))
			{
				if (climbDistance > num && climbDistance < num + magnitude - 0.0001f)
				{
					Vector3 item = Vector3.Lerp(track[i - 1], vector, (climbDistance - num) / magnitude);
					item.y = target;
					list.Add(item);
				}
				num += magnitude;
				vector.y = Mathf.Lerp(aircraft.y, target, num / climbDistance);
				list.Add(vector);
			}
		}
		return list;
	}

	private static IEnumerable<SurveyStatus> CheckCourse(List<Vector3> course, float width, Sight sight)
	{
		float halfWidth = Mathf.Max(4f, width * 0.5f);
		int halfColumns = Mathf.CeilToInt(halfWidth / 7f);
		float distance = 0f;
		for (int i = 1; i < course.Count; i++)
		{
			Vector3 from = course[i - 1];
			Vector3 to = course[i];
			Vector3 vector = Flat(to - from);
			float length = vector.magnitude;
			Vector3 side = Vector3.Cross(Vector3.up, vector / length);
			int sections = Mathf.Max(1, Mathf.CeilToInt(length / 160f));
			for (int column = -halfColumns; column <= halfColumns; column++)
			{
				float offset = halfWidth * (float)column / (float)halfColumns;
				Vector3 start = At(0f, offset);
				for (int section = 1; section <= sections; section++)
				{
					Vector3 vector2 = At((float)section / (float)sections, offset);
					if (!sight(start, vector2, out var incomplete))
					{
						yield return incomplete ? SurveyStatus.Unavailable : SurveyStatus.Blocked;
						yield break;
					}
					start = vector2;
					yield return SurveyStatus.Checking;
				}
			}
			distance += length;
			Vector3 At(float fraction, float num)
			{
				float t = Mathf.Clamp01((distance + length * fraction) / 160f);
				return Vector3.Lerp(from, to, fraction) + side * (num * Mathf.Lerp(0.25f, 1f, t)) - Vector3.up * Mathf.Lerp(0.1f, 2f, t);
			}
		}
		yield return SurveyStatus.Ready;
	}

	internal bool TryContinue(Vector3 aircraft, out ArrivalJoin next)
	{
		next = this;
		if (legEnd <= 0)
		{
			return false;
		}
		ArrivalGate arrivalGate = Path[Gate];
		int num = ((Connector == null) ? 1 : CurrentLeg(aircraft, legEnd));
		int num2 = ((Connector != null) ? Mathf.Min(num, Connector.Count - 1) : 0);
		Vector3 vector = ((Connector == null) ? surveyedFrom : Connector[num2 - 1]);
		Vector3 vector2 = ((Connector == null) ? arrivalGate.Point : Connector[num2]);
		Vector3 vector3 = Flat(vector2 - vector);
		float magnitude = vector3.magnitude;
		if (magnitude < 0.1f)
		{
			return false;
		}
		Vector3 rhs = vector3 / magnitude;
		Vector3 lhs = Flat(aircraft - vector);
		float num3 = Vector3.Dot(lhs, rhs);
		float num4 = Mathf.Abs(Vector3.Dot(lhs, Vector3.Cross(Vector3.up, rhs)));
		float num5 = Mathf.Lerp(vector.y, vector2.y, Mathf.Clamp01(num3 / magnitude));
		if (num4 > Mathf.Max(80f, arrivalGate.Width * 1.5f) || num3 < -100f || Mathf.Abs(aircraft.y - num5) > Mathf.Max(45f, arrivalGate.Height))
		{
			return false;
		}
		if (Vector3.Dot(aircraft - arrivalGate.Point, arrivalGate.Normal) > 80f && (Connector == null || num == Connector.Count))
		{
			return false;
		}
		next = new ArrivalJoin(Path, Gate, Connector, num, surveyedFrom);
		return true;
	}

	private int CurrentLeg(Vector3 aircraft, int first)
	{
		for (int i = first; i < Connector.Count; i++)
		{
			Vector3 rhs = Flat(Connector[i] - Connector[i - 1]);
			if (Vector3.Dot(aircraft - Connector[i], rhs) < 0f)
			{
				return i;
			}
		}
		return Connector.Count;
	}

	internal float SteeringBearing(Vector3 aircraft)
	{
		Vector3 point = Path[Gate].Point;
		if (Connector != null)
		{
			int num = CurrentLeg(aircraft, Mathf.Max(1, legEnd));
			if (num < Connector.Count)
			{
				return HudProjection.Heading(Connector[num] - Connector[num - 1]);
			}
			return HudProjection.Heading(Path[Gate].Normal);
		}
		float num2 = HudProjection.Heading((legEnd > 0) ? (point - surveyedFrom) : (point - aircraft));
		if (!FlightTelemetry.Finite(num2))
		{
			return HudProjection.Heading(Path[Gate].Normal);
		}
		return num2;
	}

	internal int FirstConnectorPoint(Vector3 aircraft)
	{
		if (Connector != null)
		{
			return Mathf.Min(CurrentLeg(aircraft, Mathf.Max(1, legEnd)), Connector.Count - 1);
		}
		return 1;
	}

	internal bool TryAltitude(Vector3 aircraft, float climbLead, out float target, out bool withinCorridor)
	{
		target = 0f;
		withinCorridor = false;
		if (legEnd <= 0)
		{
			return false;
		}
		ArrivalGate arrivalGate = Path[Gate];
		int num = FirstConnectorPoint(aircraft);
		Vector3 vector = ((Connector == null) ? surveyedFrom : Connector[num - 1]);
		Vector3 vector2 = ((Connector == null) ? arrivalGate.Point : Connector[num]);
		Vector3 rhs = Flat(vector2 - vector);
		float magnitude = rhs.magnitude;
		if (magnitude < 0.1f)
		{
			return false;
		}
		rhs /= magnitude;
		Vector3 lhs = Flat(aircraft - vector);
		float num2 = Vector3.Dot(lhs, rhs);
		float num3 = Mathf.Abs(Vector3.Dot(lhs, Vector3.Cross(Vector3.up, rhs)));
		float t = Mathf.Clamp01(Flat(aircraft - surveyedFrom).magnitude / 160f);
		withinCorridor = num2 >= 0f && num2 <= magnitude && num3 <= Mathf.Max(4f, arrivalGate.Width * 0.5f) * Mathf.Lerp(0.25f, 1f, t);
		float num4 = ((vector2.y > vector.y) ? climbLead : 0f);
		target = Mathf.Lerp(vector.y, vector2.y, (num2 + num4) / magnitude);
		return true;
	}

	internal float DistanceToEntry(Vector3 aircraft)
	{
		return DistanceAlongJoin(Connector, aircraft, Path[Gate].Point, FirstConnectorPoint(aircraft));
	}

	internal static float DistanceAlongJoin(List<Vector3> connector, Vector3 aircraft, Vector3 target, int first = 1)
	{
		if (connector == null || connector.Count < 2)
		{
			return Flat(target - aircraft).magnitude;
		}
		float num = Flat(connector[first] - aircraft).magnitude;
		for (int i = first + 1; i < connector.Count; i++)
		{
			num += Flat(connector[i] - connector[i - 1]).magnitude;
		}
		return num;
	}
}
