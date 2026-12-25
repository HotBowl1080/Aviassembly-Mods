using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class ReturnPath
{
	internal sealed class Circuit
	{
		internal Vector3 Start;

		internal Vector3 End;

		internal Vector3 FirstCenter;

		internal Vector3 SecondCenter;

		internal Vector3 Tangent;

		internal float Radius;

		internal float FirstArc;

		internal float SecondArc;

		internal float Cost;

		internal int FirstSign;

		internal int SecondSign;

		internal Vector3 MiddleCenter;

		internal float MiddleArc;
	}

	private static Vector3 Right(Vector3 heading)
	{
		return Vector3.Cross(Vector3.up, heading);
	}

	private static Vector3 Turn(Vector3 v, float degrees)
	{
		return Quaternion.AngleAxis(degrees, Vector3.up) * v;
	}

	private static float Arc(Vector3 a, Vector3 b, int sign)
	{
		float num = (float)sign * Vector3.SignedAngle(a, b, Vector3.up);
		if (!(Mathf.Abs(num) < 0.02f))
		{
			return Mathf.Repeat(num, 360f);
		}
		return 0f;
	}

	internal static Circuit TangentCircuit(Vector3 start, Vector3 forward, Vector3 end, Vector3 inbound, float radius, int first, int second)
	{
		start.y = (end.y = 0f);
		Vector3 vector = start + first * Right(forward) * radius;
		Vector3 vector2 = end + second * Right(inbound) * radius;
		Vector3 vector3 = vector2 - vector;
		float magnitude = vector3.magnitude;
		if (magnitude < 1f)
		{
			return null;
		}
		float num = (float)(second - first) * radius / magnitude;
		if (Mathf.Abs(num) >= 0.9999f)
		{
			return null;
		}
		Vector3 vector4 = Turn(vector3 / magnitude, (0f - Mathf.Asin(num)) * 57.29578f);
		float num2 = Arc(start - vector, -first * Right(vector4), first);
		float num3 = Arc(-second * Right(vector4), end - vector2, second);
		if (num2 + num3 > 430f)
		{
			return null;
		}
		return new Circuit
		{
			Start = start,
			End = end,
			FirstCenter = vector,
			SecondCenter = vector2,
			Tangent = vector4,
			Radius = radius,
			FirstArc = num2,
			SecondArc = num3,
			FirstSign = first,
			SecondSign = second,
			Cost = magnitude * Mathf.Sqrt(1f - num * num) + (num2 + num3) * (MathF.PI / 180f) * radius
		};
	}

	private static void ReversalCircuits(List<Circuit> choices, Vector3 start, Vector3 forward, Vector3 end, Vector3 inbound, float radius, float penalty)
	{
		start.y = (end.y = 0f);
		for (int i = -1; i <= 1; i += 2)
		{
			Vector3 vector = start + i * Right(forward) * radius;
			Vector3 vector2 = end + i * Right(inbound) * radius;
			Vector3 vector3 = vector2 - vector;
			float magnitude = vector3.magnitude;
			if (magnitude < 1f || magnitude >= 4f * radius)
			{
				continue;
			}
			float num = Mathf.Sqrt(4f * radius * radius - magnitude * magnitude * 0.25f);
			for (int j = -1; j <= 1; j += 2)
			{
				Vector3 vector4 = (vector + vector2) * 0.5f + Right(vector3 / magnitude) * ((float)j * num);
				Vector3 vector5 = (vector + vector4) * 0.5f;
				Vector3 vector6 = (vector4 + vector2) * 0.5f;
				float num2 = Arc(start - vector, vector5 - vector, i);
				float num3 = Arc(vector5 - vector4, vector6 - vector4, -i);
				float num4 = Arc(vector6 - vector2, end - vector2, i);
				float num5 = num2 + num3 + num4;
				if (!(num3 < 0.1f) && !(num5 > 450f))
				{
					choices.Add(new Circuit
					{
						Start = start,
						End = end,
						FirstCenter = vector,
						MiddleCenter = vector4,
						SecondCenter = vector2,
						Radius = radius,
						FirstArc = num2,
						MiddleArc = num3,
						SecondArc = num4,
						FirstSign = i,
						SecondSign = i,
						Cost = penalty + num5 * (MathF.PI / 180f) * radius
					});
				}
			}
		}
	}

	private static void Line(List<Vector3> points, Vector3 target)
	{
		target.y = 0f;
		Vector3 a = points[points.Count - 1];
		float num = Vector3.Distance(a, target);
		if (!(num < 0.1f))
		{
			int num2 = Mathf.Max(1, Mathf.RoundToInt(num / 1750f));
			for (int i = 1; i <= num2; i++)
			{
				points.Add(Vector3.Lerp(a, target, (float)i / (float)num2));
			}
		}
	}

	private static void Bend(List<Vector3> points, Vector3 center, float arc, int sign, float maxStep)
	{
		if (!(arc < 0.02f))
		{
			Vector3 v = points[points.Count - 1] - center;
			int num = Mathf.CeilToInt(arc / maxStep);
			for (int i = 1; i <= num; i++)
			{
				points.Add(center + Turn(v, (float)sign * arc * (float)i / (float)num));
			}
		}
	}

	private static List<Vector3> Trace(Circuit circuit, Vector3 plane, Vector3 entry, float maxStep, float minimumSegment = 85f)
	{
		plane.y = (entry.y = 0f);
		List<Vector3> list = new List<Vector3> { plane };
		Line(list, circuit.Start);
		Bend(list, circuit.FirstCenter, circuit.FirstArc, circuit.FirstSign, maxStep);
		if (circuit.MiddleArc > 0f)
		{
			Bend(list, circuit.MiddleCenter, circuit.MiddleArc, -circuit.FirstSign, maxStep);
		}
		else
		{
			Line(list, circuit.SecondCenter - circuit.SecondSign * Right(circuit.Tangent) * circuit.Radius);
		}
		Bend(list, circuit.SecondCenter, circuit.SecondArc, circuit.SecondSign, maxStep);
		Line(list, entry);
		for (int num = list.Count - 2; num > 0; num--)
		{
			if (Vector3.Distance(list[num], list[num + 1]) < minimumSegment || Vector3.Distance(list[num - 1], list[num]) < minimumSegment)
			{
				list.RemoveAt(num);
			}
		}
		return list;
	}

	internal static Circuit PreviewTurn(Vector3 aircraft, Vector3 forward, Vector3 finish, Vector3 inbound, float radius)
	{
		Circuit circuit = null;
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				Circuit circuit2 = TangentCircuit(aircraft, forward, finish, inbound, radius, i, j);
				if (circuit2 != null && (circuit == null || circuit2.Cost < circuit.Cost))
				{
					circuit = circuit2;
				}
			}
		}
		if (circuit != null)
		{
			return circuit;
		}
		List<Circuit> list = new List<Circuit>(4);
		ReversalCircuits(list, aircraft, forward, finish, inbound, radius, 0f);
		foreach (Circuit item in list)
		{
			if (circuit == null || item.Cost < circuit.Cost)
			{
				circuit = item;
			}
		}
		return circuit;
	}

	internal static List<Vector3> PreviewTrack(Circuit circuit, Vector3 aircraft, Vector3 entry)
	{
		return Trace(circuit, aircraft, entry, 15f, 0.5f);
	}

	private static List<ArrivalGate> Climb(List<Vector3> points, List<ArrivalGate> arrival, Vector3 plane, Vector3 forward, float limit, bool training, ArrivalPath.Surface terrain)
	{
		int num = points.Count - 1;
		if (num < 2)
		{
			return null;
		}
		ArrivalGate arrivalGate = arrival[0];
		Vector3 vector = forward;
		float[] array = new float[points.Count];
		for (int i = 1; i <= num; i++)
		{
			Vector3 vector2 = points[i] - points[i - 1];
			if (Vector3.Angle(vector, vector2) > limit)
			{
				return null;
			}
			array[i] = array[i - 1] + vector2.magnitude;
			vector = vector2;
		}
		if (Vector3.Angle(vector, arrivalGate.Normal) > limit)
		{
			return null;
		}
		float num2 = array[num];
		if (plane.y + num2 * 0.22f < arrivalGate.Point.y || arrivalGate.Point.y + num2 * 0.19f < plane.y)
		{
			return null;
		}
		List<ArrivalGate> list = new List<ArrivalGate>(points.Count + arrival.Count);
		float[] array2 = new float[points.Count];
		float num3 = (training ? 0.095f : 0.13f);
		for (int j = 0; j <= num; j++)
		{
			float num4 = num2 - array[j];
			array2[j] = Mathf.Min(plane.y + array[j] * 0.22f, arrivalGate.Point.y + num4 * 0.19f);
			Vector3 p = points[j];
			p.y = Mathf.Min(plane.y + array[j] * num3, Mathf.Max(plane.y + 85f, arrivalGate.Point.y + 50f), arrivalGate.Point.y + num4 * num3);
			p.y = Mathf.Clamp(p.y, Mathf.Max(plane.y - array[j] * 0.19f, arrivalGate.Point.y - num4 * 0.22f), array2[j]);
			ArrivalGate item;
			if (j != 0)
			{
				item = ((j == num) ? arrivalGate : new ArrivalGate(p, training ? 128 : 92, training ? 54 : 42));
			}
			else
			{
				item = new ArrivalGate(plane, 0f, 0f);
			}
			list.Add(item);
		}
		ArrivalPath.Orient(list, arrivalGate.Normal);
		list[num] = arrivalGate;
		float num5 = ArrivalPath.TerrainMix(list, array2, terrain, departure: true);
		if (num5 > 1f)
		{
			return null;
		}
		for (int k = 1; k < num; k++)
		{
			ArrivalGate value = list[k];
			value.Point.y = Mathf.Lerp(value.Point.y, array2[k], num5);
			list[k] = value;
		}
		list.RemoveAt(num);
		list.RemoveAt(0);
		list.AddRange(arrival);
		return list;
	}

	internal static bool CanJoin(Vector3 plane, Vector3 heading, ArrivalGate first, ArrivalPath.Surface terrain)
	{
		if (!JoinDirection(plane, heading, first, out var leg))
		{
			return false;
		}
		ArrivalGate arrivalGate = new ArrivalGate(plane, 0f, 0f);
		arrivalGate.Normal = leg.normalized;
		ArrivalGate item = arrivalGate;
		return ArrivalPath.TerrainMix(new List<ArrivalGate> { item, first }, new float[2]
		{
			plane.y,
			first.Point.y
		}, terrain, departure: true) <= 1f;
	}

	internal static bool JoinDirection(Vector3 plane, Vector3 heading, ArrivalGate target, out Vector3 leg)
	{
		leg = Vector3.ProjectOnPlane(target.Point - plane, Vector3.up);
		float magnitude = leg.magnitude;
		float num = target.Point.y - plane.y;
		if (magnitude >= 10f && Vector3.Dot(leg, target.Normal) > 0f && Vector3.Angle(leg, heading) <= 40f && num <= magnitude * 0.22f + 0.15f)
		{
			return 0f - num <= magnitude * 0.19f + 0.15f;
		}
		return false;
	}

	internal static List<ArrivalGate> RecoveryLeg(ArrivalEnd end, List<ArrivalGate> arrival)
	{
		for (int num = arrival.Count - 2; num > 0; num--)
		{
			Vector3 vector = arrival[num].Point - end.Threshold;
			vector.y = 0f;
			if (!(vector.sqrMagnitude < 422500f))
			{
				List<ArrivalGate> range = arrival.GetRange(num, arrival.Count - num);
				if (ArrivalPath.LengthToRunway(range, end) >= ApproachZones.MinimumApproachLength)
				{
					return range;
				}
			}
		}
		return arrival;
	}

	internal static IEnumerable<List<ArrivalGate>> Search(ArrivalEnd end, List<ArrivalGate> arrival, Vector3 plane, Vector3 heading, ArrivalPath.Surface terrain, float groundSpeed = 0f)
	{
		Vector3 forward = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
		if (forward.sqrMagnitude < 0.5f)
		{
			forward = end.Forward;
		}
		ArrivalGate entry = arrival[0];
		bool training = end.Training;
		float angle = (training ? 18 : 22);
		float preferredRadius = Mathf.Clamp(groundSpeed * groundSpeed / 13f, 330f, 1250f);
		for (int pass = 0; pass < 2; pass++)
		{
			List<Circuit> list = new List<Circuit>();
			float[] array = ((pass != 0) ? new float[3]
			{
				Mathf.Max(245f, preferredRadius * 0.78f),
				preferredRadius,
				preferredRadius * 1.35f
			} : new float[3]
			{
				preferredRadius,
				preferredRadius * 1.23f,
				preferredRadius * 1.5f
			});
			float[] array2 = ((pass != 0) ? new float[4] { 65f, 130f, 260f, 500f } : new float[4] { 170f, 330f, 570f, 790f });
			float[] array3 = ((pass == 0) ? new float[1] : new float[5]
			{
				0f,
				0f - angle,
				angle,
				(0f - angle) * 0.5f,
				angle * 0.5f
			});
			foreach (float num in array3)
			{
				float[] array4 = array;
				foreach (float radius in array4)
				{
					float[] array5 = new float[4] { 165f, 335f, 550f, 800f };
					foreach (float num2 in array5)
					{
						float[] array6 = array2;
						foreach (float num3 in array6)
						{
							Vector3 start = plane + forward * num2;
							Vector3 vector = Turn(entry.Normal, num);
							Vector3 end2 = entry.Point - vector * num3;
							float num4 = num2 + num3 + Mathf.Abs(num) * 3f;
							if (Vector3.Dot(forward, vector) < -0.3f)
							{
								ReversalCircuits(list, start, forward, end2, vector, radius, num4);
							}
							for (int m = -1; m <= 1; m += 2)
							{
								for (int n = -1; n <= 1; n += 2)
								{
									Circuit circuit = TangentCircuit(start, forward, end2, vector, radius, m, n);
									if (circuit != null)
									{
										circuit.Cost += num4;
										list.Add(circuit);
									}
								}
							}
						}
					}
				}
			}
			list.Sort((Circuit a, Circuit b) => a.Cost.CompareTo(b.Cost));
			foreach (Circuit item in list)
			{
				if (item.Cost > 4300f)
				{
					break;
				}
				List<ArrivalGate> list2 = Climb(Trace(item, plane, entry.Point, angle), arrival, plane, forward, angle + 3f, training, terrain);
				if (list2 != null)
				{
					yield return list2;
					yield break;
				}
				yield return null;
			}
		}
	}
}
