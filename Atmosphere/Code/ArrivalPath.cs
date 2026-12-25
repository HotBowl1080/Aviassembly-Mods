using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class ArrivalPath
{
	internal delegate bool Surface(Vector3 p, out float h);

	private readonly struct Corridor
	{
		private readonly ArrivalGate start;

		private readonly ArrivalGate end;

		private readonly Vector3 lateral;

		private readonly float startClearance;

		private readonly float endClearance;

		internal readonly int Steps;

		internal Corridor(ArrivalGate start, ArrivalGate end, float startClearance, float endClearance)
		{
			this.start = start;
			this.end = end;
			this.startClearance = startClearance;
			this.endClearance = endClearance;
			Vector3 vector = Horizontal(end.Point - start.Point);
			lateral = Vector3.Cross(Vector3.up, vector.normalized);
			Steps = Mathf.Max(1, Mathf.CeilToInt(vector.magnitude / 8f));
		}

		internal float Deficit(int row, Surface sample)
		{
			float t = (float)row / (float)Steps;
			Vector3 vector = Vector3.Lerp(start.Point, end.Point, t);
			Vector3 vector2 = lateral * (Mathf.Lerp(start.Width, end.Width, t) / 6f);
			float num = vector.y - Mathf.Lerp(start.Height, end.Height, t) * 0.5f - Mathf.Lerp(startClearance, endClearance, t);
			float num2 = 0f;
			for (int i = -3; i <= 3; i++)
			{
				if (!sample(vector + vector2 * i, out var h))
				{
					return float.PositiveInfinity;
				}
				num2 = Mathf.Max(num2, Mathf.Max(-8f, h) - num);
			}
			return num2;
		}
	}

	private sealed class Branch
	{
		internal List<ArrivalGate> Gates;

		internal float Cost;
	}

	internal const float Glide = 0.05240778f;

	private const float FinalHandoff = 165f;

	internal const float TargetSpacing = 1750f;

	private const float MaxArrivalLength = 4600f;

	internal const float EntryLead = 270f;

	private static readonly float[] finalLengths = new float[12]
	{
		3665f, 3500f, 3100f, 2550f, 2050f, 1580f, 1280f, 1020f, 820f, 670f,
		540f, 420f
	};

	private static readonly float[] turnRadii = new float[4] { 750f, 950f, 1150f, 1400f };

	private static readonly float[] turnSweeps = new float[4] { 38f, 55f, 75f, 95f };

	private static ArrivalGate Handoff(ArrivalEnd end, float eye, float station = 165f)
	{
		return Gate(end, station, 0f, 9f, Mathf.Clamp(end.Size.x * 0.9f, 20f, 37f), eye);
	}

	private static Vector3 Horizontal(Vector3 v)
	{
		return Vector3.ProjectOnPlane(v, Vector3.up);
	}

	private static ArrivalGate Gate(ArrivalEnd end, float along, float side, float height, float width, float eye)
	{
		Vector3 p = end.Threshold - end.Forward * along + end.Right * side;
		p.y += eye + 0.05240778f * along;
		return new ArrivalGate(p, width, height);
	}

	private static float Deficit(ArrivalGate a, ArrivalGate b, Surface sample, float startClearance, float endClearance)
	{
		Corridor corridor = new Corridor(a, b, startClearance, endClearance);
		float num = 0f;
		for (int i = 0; i <= corridor.Steps; i++)
		{
			float num2 = corridor.Deficit(i, sample);
			if (float.IsPositiveInfinity(num2))
			{
				return num2;
			}
			num = Mathf.Max(num, num2);
		}
		return num;
	}

	private static IEnumerable<bool?> CheckCorridor(ArrivalGate a, ArrivalGate b, Surface sample, float startClearance, float endClearance)
	{
		Corridor corridor = new Corridor(a, b, startClearance, endClearance);
		for (int row = 0; row <= corridor.Steps; row++)
		{
			if (corridor.Deficit(row, sample) > 0.01f)
			{
				yield return false;
				yield break;
			}
			if ((row + 1) % 6 == 0)
			{
				yield return null;
			}
		}
		yield return true;
	}

	internal static bool ClearLandingLine(Vector3 aircraft, ArrivalGate aim, Surface terrain)
	{
		aim.Width = Mathf.Min(aim.Width, 5f);
		aim.Height = 0f;
		return Deficit(new ArrivalGate(aircraft, 0f, 0f), aim, terrain, 0.35f, 0f) <= 0.01f;
	}

	private static float Fraction(float missing, float available)
	{
		if (!(missing <= 0.01f))
		{
			if (!(available > 0.01f))
			{
				return 2f;
			}
			return missing / available;
		}
		return 0f;
	}

	internal static void Orient(List<ArrivalGate> gates, Vector3 final)
	{
		for (int i = 0; i < gates.Count; i++)
		{
			ArrivalGate value = gates[i];
			Vector3 vector = ((i + 1 < gates.Count) ? Horizontal(gates[i + 1].Point - value.Point).normalized : final);
			Vector3 vector2 = ((i > 0) ? Horizontal(value.Point - gates[i - 1].Point).normalized : vector);
			value.Normal = (vector2 + vector).normalized;
			gates[i] = value;
		}
	}

	private static float Margin(int remaining)
	{
		if (remaining != 0)
		{
			return (remaining == 1) ? 4 : 18;
		}
		return 1.5f;
	}

	internal static float TerrainMix(List<ArrivalGate> gates, float[] peak, Surface terrain, bool departure = false)
	{
		float num = 0f;
		int count = gates.Count;
		for (int i = 0; i < count; i++)
		{
			ArrivalGate arrivalGate = gates[i];
			float num2 = (departure ? ((float)((i != 0) ? 4 : 0)) : Margin(count - i - 1));
			Vector3 vector = Vector3.Cross(Vector3.up, arrivalGate.Normal) * arrivalGate.Width * 0.5f;
			for (int j = -2; j <= 2; j++)
			{
				for (int k = -1; k <= 1; k++)
				{
					Vector3 p = arrivalGate.Point + vector * ((float)j * 0.5f) + arrivalGate.Normal * ((float)k * ((arrivalGate.Height == 0f) ? 0f : Mathf.Clamp(arrivalGate.Height * 0.18f, 2f, 8f)));
					if (!terrain(p, out var h))
					{
						num = 2f;
						break;
					}
					num = Mathf.Max(num, Fraction(Mathf.Max(-8f, h) + arrivalGate.Height * 0.5f + num2 - arrivalGate.Point.y, peak[i] - arrivalGate.Point.y));
				}
			}
			if (i == count - 1 || num > 1f)
			{
				break;
			}
			ArrivalGate arrivalGate2 = gates[i + 1];
			Vector3 vector2 = Horizontal(arrivalGate2.Point - arrivalGate.Point);
			Vector3 vector3 = Vector3.Cross(Vector3.up, vector2.normalized);
			int num3 = Mathf.Max(1, Mathf.CeilToInt(vector2.magnitude / 8f));
			for (int l = 0; l <= num3; l++)
			{
				if (!(num <= 1f))
				{
					break;
				}
				float t = (float)l / (float)num3;
				Vector3 vector4 = Vector3.Lerp(arrivalGate.Point, arrivalGate2.Point, t);
				float num4 = Mathf.Lerp(arrivalGate.Width, arrivalGate2.Width, t);
				float num5 = vector4.y - Mathf.Lerp(arrivalGate.Height, arrivalGate2.Height, t) * 0.5f - Mathf.Lerp(num2, departure ? 4f : Margin(count - i - 2), t);
				for (int m = -6; m <= 6; m++)
				{
					if (!terrain(vector4 + vector3 * ((float)m * num4 * 0.5f / 6f), out var h2))
					{
						num = 2f;
						break;
					}
					num = Mathf.Max(num, Fraction(Mathf.Max(-8f, h2) - num5, Mathf.Lerp(peak[i], peak[i + 1], t) - vector4.y));
				}
			}
		}
		return num;
	}

	private static float EntryMix(ArrivalGate entry, float highest, Surface terrain)
	{
		float num = 0f;
		Vector3 vector = Vector3.Cross(Vector3.up, entry.Normal);
		int num2 = Mathf.CeilToInt(33.75f);
		for (int i = 0; i <= num2; i++)
		{
			float num3 = 270f * (float)i / (float)num2;
			Vector3 vector2 = entry.Point - entry.Normal * num3;
			float num4 = entry.Point.y + num3 * 0.05240778f - entry.Height * 0.5f - 4f;
			for (int j = -3; j <= 3; j++)
			{
				if (!terrain(vector2 + vector * (entry.Width * (float)j / 6f), out var h))
				{
					return 2f;
				}
				num = Mathf.Max(num, Fraction(Mathf.Max(-8f, h) - num4, highest - entry.Point.y));
				if (num > 1f)
				{
					return num;
				}
			}
		}
		return num;
	}

	private static List<ArrivalGate> Fit(List<ArrivalGate> gates, ArrivalEnd end, Surface terrain, Surface cached, float gateScale, float mixLimit, float climbLimit)
	{
		int count = gates.Count;
		for (int i = 0; i < count; i++)
		{
			ArrivalGate value = gates[i];
			value.Width *= gateScale;
			value.Height *= gateScale;
			gates[i] = value;
		}
		float[] array = new float[count];
		array[count - 1] = gates[count - 1].Point.y;
		for (int num = count - 2; num >= 0; num--)
		{
			ArrivalGate value2 = gates[num];
			float magnitude = Horizontal(value2.Point - gates[num + 1].Point).magnitude;
			value2.Point.y = gates[num + 1].Point.y + magnitude * 0.05240778f;
			gates[num] = value2;
			array[num] = ((num == count - 2) ? value2.Point.y : (array[num + 1] + magnitude * climbLimit));
		}
		Orient(gates, end.Forward);
		float num2 = 0f;
		for (int num3 = count - 2; num3 >= 0; num3--)
		{
			ArrivalGate arrivalGate = gates[num3];
			ArrivalGate arrivalGate2 = gates[num3 + 1];
			Vector3 vector = Horizontal(arrivalGate2.Point - arrivalGate.Point);
			Vector3 vector2 = Vector3.Cross(Vector3.up, vector.normalized);
			int num4 = Mathf.Max(1, Mathf.CeilToInt(vector.magnitude / 130f));
			for (int j = 0; j <= num4; j++)
			{
				float t = (float)j / (float)num4;
				Vector3 vector3 = Vector3.Lerp(arrivalGate.Point, arrivalGate2.Point, t);
				float num5 = Mathf.Lerp(arrivalGate.Width, arrivalGate2.Width, t) * 0.5f;
				float num6 = vector3.y - Mathf.Lerp(arrivalGate.Height, arrivalGate2.Height, t) * 0.5f - 2f;
				for (int k = -1; k <= 1; k++)
				{
					if (!cached(vector3 + vector2 * ((float)k * num5), out var h))
					{
						return null;
					}
					num2 = Mathf.Max(num2, Fraction(Mathf.Max(-8f, h) - num6, Mathf.Lerp(array[num3], array[num3 + 1], t) - vector3.y));
					if (num2 > mixLimit)
					{
						return null;
					}
				}
			}
		}
		num2 = Mathf.Max(num2, EntryMix(gates[0], array[0], terrain));
		if (num2 > mixLimit)
		{
			return null;
		}
		float num7 = Mathf.Max(num2, TerrainMix(gates, array, terrain));
		if (num7 > 1f)
		{
			return null;
		}
		for (int l = 0; l < count - 2; l++)
		{
			ArrivalGate value3 = gates[l];
			value3.Point.y = Mathf.Lerp(value3.Point.y, array[l], num7);
			gates[l] = value3;
		}
		return gates;
	}

	private static bool TurnsFit(List<ArrivalGate> path, bool training, float scale)
	{
		float num = (training ? 1250 : 1100);
		float num2 = 0f;
		for (int i = 1; i < path.Count; i++)
		{
			Vector3 vector = Horizontal(path[i].Point - path[i - 1].Point);
			float num3 = 0f;
			if (i + 1 < path.Count)
			{
				Vector3 to = Horizontal(path[i + 1].Point - path[i].Point);
				float num4 = Vector3.Angle(vector, to);
				if (num4 > (float)(training ? 20 : 25))
				{
					return false;
				}
				float f = num4 * (MathF.PI / 180f) * 0.5f;
				if (num * (1f / Mathf.Cos(f) - 1f) > path[i].Width * scale * 0.44f)
				{
					return false;
				}
				num3 = num * Mathf.Tan(f);
			}
			if (num3 + num2 > vector.magnitude * 0.92f)
			{
				return false;
			}
			num2 = num3;
		}
		return true;
	}

	internal static float LengthToRunway(List<ArrivalGate> path, ArrivalEnd end)
	{
		float num = Horizontal(path[path.Count - 1].Point - end.Threshold).magnitude;
		for (int i = 1; i < path.Count; i++)
		{
			num += Horizontal(path[i].Point - path[i - 1].Point).magnitude;
		}
		return num;
	}

	internal static IEnumerable<List<ArrivalGate>> SizeRoutes(ArrivalEnd end, IEnumerable<List<ArrivalGate>> routes, Vector3 aircraft, Surface terrain, bool straightEntry)
	{
		float minimum = ApproachZones.MinimumApproachLength;
		float desired = ApproachZones.PreferredApproachLength(end, aircraft);
		bool nearby = IsShortHop(end, aircraft, ApproachZones.ClosestRunwayGap);
		bool hospitalHop = IsBaseHospitalHop(end, aircraft);
		if (straightEntry)
		{
			List<ArrivalGate> list = CompactApproach(end, aircraft, ApproachZones.ClosestRunwayGap, minimum, terrain);
			if (list != null)
			{
				foreach (List<ArrivalGate> item in Prepare(list))
				{
					yield return item;
				}
			}
		}
		foreach (List<ArrivalGate> route in routes)
		{
			if (route == null)
			{
				yield return null;
				continue;
			}
			if (nearby)
			{
				List<ArrivalGate> list2 = ShortHopEntry(end, route, aircraft, minimum, desired, terrain);
				if (list2 != null)
				{
					foreach (List<ArrivalGate> item2 in Prepare(list2))
					{
						yield return item2;
					}
				}
			}
			foreach (List<ArrivalGate> item3 in ApproachLength.Extend(end, route, minimum, desired, terrain))
			{
				if (item3 == null)
				{
					yield return null;
					continue;
				}
				foreach (List<ArrivalGate> item4 in Prepare(item3))
				{
					yield return item4;
				}
			}
		}
		IEnumerable<List<ArrivalGate>> Prepare(List<ArrivalGate> path)
		{
			return TaperGates(end, hospitalHop ? AddFirstLegMidpoint(path, terrain) : path, terrain);
		}
	}

	internal static IEnumerable<List<ArrivalGate>> TaperGates(ArrivalEnd end, List<ArrivalGate> path, Surface terrain)
	{
		if (path.Count < 2)
		{
			yield return path;
			yield break;
		}
		int last = path.Count - 1;
		ArrivalGate entry = path[0];
		ArrivalGate reference = path[1];
		ArrivalGate final = path[last];
		for (int pass = 4; pass > 0; pass--)
		{
			float t = (float)pass * 0.25f;
			float num = Mathf.Lerp(final.Width, reference.Width, t);
			float num2 = Mathf.Lerp(final.Height, reference.Height, t);
			float a = Mathf.Max(entry.Width, num * 1.2f);
			float a2 = Mathf.Max(entry.Height, num2 * 1.2f);
			for (int i = 1; i < last; i++)
			{
				float num3 = 1f - (float)i / (float)last;
				a = Mathf.Max(a, num + (path[i].Width - num) / num3);
				a2 = Mathf.Max(a2, num2 + (path[i].Height - num2) / num3);
			}
			List<ArrivalGate> tapered = new List<ArrivalGate>(path.Count);
			for (int j = 0; j <= last; j++)
			{
				float t2 = (float)j / (float)last;
				ArrivalGate item = path[j];
				item.Width = Mathf.Lerp(a, num, t2);
				item.Height = Mathf.Lerp(a2, num2, t2);
				tapered.Add(item);
			}
			bool clear = true;
			if (Expands(tapered[0], entry))
			{
				ArrivalGate b = tapered[0];
				b.Point += 270f * (Vector3.up * 0.05240778f - b.Normal);
				foreach (bool? item2 in CheckCorridor(tapered[0], b, terrain, 4f, 4f))
				{
					if (item2.HasValue)
					{
						clear = item2.Value;
					}
					else
					{
						yield return null;
					}
				}
			}
			for (int k = 0; (k <= last) & clear; k++)
			{
				ArrivalGate arrivalGate = tapered[k];
				if (Expands(arrivalGate, path[k]))
				{
					Vector3 vector = arrivalGate.Normal * Mathf.Clamp(arrivalGate.Height * 0.18f, 2f, 8f);
					ArrivalGate b2 = arrivalGate;
					ArrivalGate a3 = arrivalGate;
					b2.Point += vector;
					a3.Point -= vector;
					clear = Deficit(a3, b2, terrain, 2f, 2f) <= 0.01f;
				}
				if (clear && k > 0 && (Expands(arrivalGate, path[k]) || Expands(tapered[k - 1], path[k - 1])))
				{
					foreach (bool? item3 in CheckCorridor(tapered[k - 1], arrivalGate, terrain, 2f, 2f))
					{
						if (item3.HasValue)
						{
							clear = item3.Value;
						}
						else
						{
							yield return null;
						}
					}
				}
				yield return null;
			}
			if (clear && Expands(tapered[last], final))
			{
				ArrivalGate b3 = ArrivalLeg.LandingGate(end, tapered[last]);
				b3.Width = Mathf.Min(5f, b3.Width);
				b3.Height = 0f;
				foreach (bool? item4 in CheckCorridor(tapered[last], b3, terrain, 1.5f, 0.35f))
				{
					if (item4.HasValue)
					{
						clear = item4.Value;
					}
					else
					{
						yield return null;
					}
				}
			}
			if (clear)
			{
				yield return tapered;
				yield break;
			}
		}
		yield return path;
		static bool Expands(ArrivalGate gate, ArrivalGate baseline)
		{
			if (!(gate.Width > baseline.Width + 0.01f))
			{
				return gate.Height > baseline.Height + 0.01f;
			}
			return true;
		}
	}

	private static bool IsBaseHospitalHop(ArrivalEnd end, Vector3 aircraft)
	{
		GameObject gameObject = end.Airport?.data?.airportPrefab;
		if (!end.IsRunway || !gameObject || gameObject.name != "Hospital")
		{
			return false;
		}
		AirportManager instance = Singleton<AirportManager>.Instance;
		foreach (ArrivalEnd runway in ApproachZones.Runways)
		{
			if (runway.Training)
			{
				Vector3 position = runway.Airport.position;
				if (((bool)instance && Horizontal(instance.LastAirport - position).sqrMagnitude < 4f) || Horizontal(aircraft - position).sqrMagnitude < 562500f)
				{
					return true;
				}
			}
		}
		return false;
	}

	internal static List<ArrivalGate> AddFirstLegMidpoint(List<ArrivalGate> route, Surface terrain)
	{
		if (route.Count < 2)
		{
			return route;
		}
		ArrivalGate first = route[0];
		ArrivalGate second = route[1];
		Vector3 vector = Horizontal(second.Point - first.Point);
		float magnitude = vector.magnitude;
		if (magnitude < 540f)
		{
			return route;
		}
		Vector3 axis = vector / magnitude;
		float num = Mathf.Max(Vector3.Angle(first.Normal, axis), Vector3.Angle(second.Normal, axis));
		if (num >= 45f || 1700f * Mathf.Tan(num * (MathF.PI / 180f)) > magnitude * 0.32f)
		{
			return route;
		}
		ArrivalGate item = Along(0.5f);
		float num2 = Mathf.Clamp(item.Height * 0.18f, 2f, 8f) / magnitude;
		if (!(Deficit(Along(0.5f - num2), Along(0.5f + num2), terrain, 2f, 2f) <= 0.01f))
		{
			return route;
		}
		List<ArrivalGate> list = new List<ArrivalGate>(route);
		list.Insert(1, item);
		return list;
		ArrivalGate Along(float fraction)
		{
			return new ArrivalGate(Vector3.Lerp(first.Point, second.Point, fraction), Mathf.Lerp(first.Width, second.Width, fraction), Mathf.Lerp(first.Height, second.Height, fraction))
			{
				Normal = axis
			};
		}
	}

	private static bool IsShortHop(ArrivalEnd end, Vector3 aircraft, float runwayGap)
	{
		if (end.IsRunway && runwayGap > 0f)
		{
			return Horizontal(end.Threshold - aircraft).magnitude <= runwayGap + 1050f;
		}
		return false;
	}

	internal static List<ArrivalGate> ShortHopEntry(ArrivalEnd end, List<ArrivalGate> route, Vector3 aircraft, float minimum, float preferred, Surface terrain)
	{
		if (!end.IsRunway || route.Count < 3)
		{
			return null;
		}
		float num = Horizontal(route[route.Count - 1].Point - end.Threshold).magnitude;
		Vector3 rhs = Horizontal(end.Threshold - aircraft);
		for (int num2 = route.Count - 2; num2 > 0; num2--)
		{
			ArrivalGate arrivalGate = route[num2];
			Vector3 vector = Horizontal(route[num2 + 1].Point - arrivalGate.Point);
			num += vector.magnitude;
			if (!(num < minimum) && !(num > preferred + 270f) && !(vector.sqrMagnitude < 1f))
			{
				Vector3 normalized = vector.normalized;
				Vector3 vector2 = Horizontal(arrivalGate.Point - aircraft);
				if (!(vector2.sqrMagnitude < 72900f) && !(Vector3.Dot(vector2, rhs) <= 0f) && !(Vector3.Angle(vector2, normalized) > 28f))
				{
					arrivalGate.Normal = normalized;
					if (!(EntryMix(arrivalGate, arrivalGate.Point.y, terrain) > 1f) && ReturnPath.CanJoin(aircraft, vector2, arrivalGate, terrain))
					{
						List<ArrivalGate> range = route.GetRange(num2, route.Count - num2);
						range[0] = arrivalGate;
						return range;
					}
				}
			}
		}
		return null;
	}

	internal static List<ArrivalGate> CompactApproach(ArrivalEnd end, Vector3 aircraft, float nearestRunways, float minimum, Surface terrain)
	{
		if (!IsShortHop(end, aircraft, nearestRunways))
		{
			return null;
		}
		Vector3 lhs = Horizontal(end.Threshold - aircraft);
		float magnitude = lhs.magnitude;
		float a = Vector3.Dot(lhs, end.Forward) - 270f;
		float num = Mathf.Min(magnitude * 0.5f, Mathf.Min(a, 1250f));
		if (num < Mathf.Max(650f, minimum))
		{
			return null;
		}
		float num2 = RunwayGlide.Aim(end.Size.y);
		float eye = RunwayGlide.Height(num2, 0f);
		ArrivalGate arrivalGate = Handoff(end, eye);
		arrivalGate.StartsShortFinal = true;
		ArrivalGate arrivalGate2 = Gate(end, 0f, 0f, 0f, 5f, eye);
		if (Deficit(arrivalGate, arrivalGate2, terrain, 1f, 0f) > 0.01f || Deficit(arrivalGate2, Gate(end, 0f - num2, 0f, 0f, 5f, eye), terrain, 0f, 0f) > 0.01f)
		{
			return null;
		}
		ArrivalGate item = Gate(end, num, 0f, 24f, 54f, eye);
		List<ArrivalGate> list = new List<ArrivalGate> { item, arrivalGate };
		Orient(list, end.Forward);
		float[] array = new float[2]
		{
			item.Point.y,
			arrivalGate.Point.y
		};
		if (!(EntryMix(list[0], array[0], terrain) <= 1f) || !(TerrainMix(list, array, terrain) <= 1f))
		{
			return null;
		}
		return list;
	}

	private static void ThinDetour(List<ArrivalGate> path, ArrivalEnd end, Surface terrain)
	{
		if (path == null || path.Count <= 5)
		{
			return;
		}
		int num = path.Count - 4;
		while (num >= 1 && path.Count > 5)
		{
			Vector3 point = path[num - 1].Point;
			Vector3 point2 = path[num + 1].Point;
			Vector3 vector = Horizontal(point2 - point);
			if (!(vector.magnitude > 2537.5f) && !(point.y - point2.y > vector.magnitude * (end.Training ? 0.087f : 0.15f)))
			{
				List<ArrivalGate> list = new List<ArrivalGate>(path);
				list.RemoveAt(num);
				if (TurnsFit(list, end.Training, 1f))
				{
					Orient(list, end.Forward);
					float[] array = new float[list.Count];
					for (int i = 0; i < list.Count; i++)
					{
						array[i] = list[i].Point.y;
					}
					if (!(EntryMix(list[0], array[0], terrain) > 1f) && !(TerrainMix(list, array, terrain) > 1f))
					{
						path.Clear();
						path.AddRange(list);
					}
				}
			}
			num--;
		}
	}

	private static void AddFinal(List<ArrivalGate> path, ArrivalEnd end, float join, float eye)
	{
		float along = (165f + join) * 0.5f;
		bool flag = path.Count == 0;
		path.Add(Gate(end, join, 0f, flag ? 56 : 39, flag ? 102 : 76, eye));
		path.Add(Gate(end, along, 0f, 18f, 50f, eye));
		path.Add(Handoff(end, eye));
	}

	private static List<ArrivalGate> CurvedEntry(ArrivalEnd end, int side, float join, float radius, float sweep, float eye)
	{
		List<ArrivalGate> list = new List<ArrivalGate>();
		int num = Mathf.CeilToInt(sweep / 18f);
		float num2 = sweep * (MathF.PI / 180f);
		float num3 = join + radius * Mathf.Sin(num2);
		float num4 = radius * (1f - Mathf.Cos(num2));
		float num5 = Mathf.Clamp((500f - num4) / Mathf.Sin(num2), 420f, 850f);
		list.Add(Gate(end, num3 + num5 * Mathf.Cos(num2), (float)side * (num4 + num5 * Mathf.Sin(num2)), 56f, 112f, eye));
		for (int num6 = num; num6 > 0; num6--)
		{
			float num7 = (float)num6 / (float)num;
			float f = num2 * num7;
			list.Add(Gate(end, join + radius * Mathf.Sin(f), (float)side * radius * (1f - Mathf.Cos(f)), Mathf.Lerp(39f, 50f, num7), Mathf.Lerp(76f, 99f, num7), eye));
		}
		AddFinal(list, end, join, eye);
		return list;
	}

	private static float Difficulty(ArrivalEnd end, int side, Surface terrain)
	{
		if (end.Training)
		{
			return 0f;
		}
		float num = 0f;
		for (int i = 600; i <= 1800; i += 400)
		{
			for (int j = -1; j <= 1; j++)
			{
				Vector3 p = end.Threshold - end.Forward * i + end.Right * (side * 155 + j * 310);
				if (terrain(p, out var h))
				{
					num = Mathf.Max(num, h - end.Threshold.y - (float)i * 0.05240778f);
				}
			}
		}
		return Mathf.Max(Mathf.InverseLerp(45f, 180f, num), 0.5f * Mathf.InverseLerp(700f, 380f, end.Size.y));
	}

	private static List<ArrivalGate> ValleyEntry(ArrivalEnd end, int side, float join, float spacing, float bend, float eye)
	{
		List<ArrivalGate> list = new List<ArrivalGate>();
		float[] array = new float[8]
		{
			500f,
			195f,
			(0f - bend) * 0.2f,
			(0f - bend) * 0.58f,
			(0f - bend) * 0.88f,
			0f - bend,
			(0f - bend) * 0.83f,
			(0f - bend) * 0.34f
		};
		for (int i = 0; i < array.Length; i++)
		{
			float t = (float)i / (float)array.Length;
			int num = array.Length - i;
			float along = join + (float)Mathf.Min(3, num) * spacing + (float)Mathf.Max(0, num - 3) * Mathf.Max(spacing, 760f);
			list.Add(Gate(end, along, (float)side * array[i], Mathf.Lerp(56f, 39f, t), Mathf.Lerp(112f, 76f, t), eye));
		}
		AddFinal(list, end, join, eye);
		return list;
	}

	private static IEnumerable<List<ArrivalGate>> FindValley(ArrivalEnd end, int side, float eye, Surface terrain, Surface cached, float scale, float grade)
	{
		ArrivalGate threshold = Gate(end, 0f, 0f, 0f, 5f, eye);
		float[] array = new float[4] { 250f, 150f, 85f, 55f };
		foreach (float station in array)
		{
			ArrivalGate arrivalGate = Handoff(end, eye, station);
			ArrivalGate a = arrivalGate;
			a.Width *= scale;
			a.Height *= scale;
			if (Deficit(a, threshold, terrain, 1f, 0f) > 0.01f)
			{
				continue;
			}
			List<Branch> branches = new List<Branch>
			{
				new Branch
				{
					Gates = new List<ArrivalGate> { arrivalGate, threshold }
				}
			};
			for (int level = 0; level < 4; level++)
			{
				if (branches.Count <= 0)
				{
					break;
				}
				List<Branch> next = new List<Branch>();
				List<ArrivalGate> chosen = null;
				float lowest = float.PositiveInfinity;
				foreach (Branch branch in branches)
				{
					ArrivalGate head = branch.Gates[0];
					Vector3 outward = Horizontal(head.Point - branch.Gates[1].Point).normalized;
					float[] array2 = ((level != 0) ? new float[2] { 1750f, 1300f } : new float[3] { 1750f, 1000f, 500f });
					foreach (float length in array2)
					{
						float[] array3 = ((level != 0) ? new float[9] { 0f, 6f, -6f, 12f, -12f, 18f, -18f, 22f, -22f } : new float[7] { 0f, 4f, -4f, 9f, -9f, 15f, -15f });
						foreach (float turn in array3)
						{
							Vector3 p = head.Point + Quaternion.AngleAxis(turn, Vector3.up) * outward * length;
							List<ArrivalGate> candidate = new List<ArrivalGate>(branch.Gates);
							candidate.Insert(0, new ArrivalGate(p, Mathf.Min(112, 66 + 16 * level), Mathf.Min(55, 23 + 11 * level)));
							if (LengthToRunway(candidate, end) > 4600f || !TurnsFit(candidate, end.Training, scale))
							{
								continue;
							}
							List<ArrivalGate> flown = Fit(new List<ArrivalGate>(candidate), end, terrain, cached, scale, 1f, grade);
							yield return null;
							if (flown != null)
							{
								float num = Vector3.Dot(p - end.Threshold, end.Right);
								float num2 = side * 500;
								float num3 = (flown[0].Point.y - flown[1].Point.y) / length;
								float num4 = branch.Cost + Mathf.Abs(turn) * 0.65f + Mathf.Abs(1750f - length) * 0.025f + Mathf.Max(0f, num3 - 0.05240778f) * 300f + Mathf.Abs(num - num2) * 0.006f;
								bool flag = ((side == 0) ? (Mathf.Abs(num) < 450f) : ((float)side * num >= 450f));
								if (((level >= 1) & flag) && num4 < lowest)
								{
									chosen = flown;
									lowest = num4;
								}
								next.Add(new Branch
								{
									Gates = candidate,
									Cost = num4
								});
							}
						}
					}
				}
				if (chosen != null)
				{
					chosen.RemoveAt(chosen.Count - 1);
					ArrivalGate value = chosen[chosen.Count - 1];
					value.StartsShortFinal = true;
					chosen[chosen.Count - 1] = value;
					yield return chosen;
					yield break;
				}
				next.Sort((Branch branch2, Branch b) => branch2.Cost.CompareTo(b.Cost));
				branches.Clear();
				foreach (Branch item in next)
				{
					Vector3 point = item.Gates[0].Point;
					if (!branches.Exists((Branch b) => (point - b.Gates[0].Point).sqrMagnitude < 40000f))
					{
						branches.Add(item);
						if (branches.Count == 6)
						{
							break;
						}
					}
				}
			}
		}
	}

	internal static List<ArrivalGate> Plan(ArrivalEnd end, int side, float aim, Surface terrain)
	{
		foreach (List<ArrivalGate> item in Search(end, side, aim, terrain))
		{
			if (item != null)
			{
				return item;
			}
		}
		return null;
	}

	internal static IEnumerable<List<ArrivalGate>> Search(ArrivalEnd end, int side, float aim, Surface terrain)
	{
		if (!end.IsRunway)
		{
			foreach (List<ArrivalGate> item in SiteArrival.Search(end, terrain))
			{
				yield return item;
			}
			yield break;
		}
		float eye = RunwayGlide.Height(aim, 0f);
		List<ArrivalGate> best = null;
		float bestCost = float.PositiveInfinity;
		bool training = end.Training;
		float difficulty = Difficulty(end, side, terrain);
		float gateScale = (training ? 1.28f : Mathf.Lerp(1.035f, 0.985f, difficulty));
		ArrivalGate threshold = Gate(end, 0f, 0f, 0f, 5f, eye);
		ArrivalGate b = Gate(end, 0f - aim, 0f, 0f, 5f, eye);
		if (Deficit(threshold, b, terrain, 0f, 0f) > 0.01f)
		{
			yield break;
		}
		bool standard = ClearThreshold(165f);
		float climbLimit = (training ? 0.087f : 0.15f);
		Dictionary<Vector2, float> samples = new Dictionary<Vector2, float>();
		if (standard && side != 0)
		{
			List<ArrivalGate> list = new List<ArrivalGate>
			{
				Gate(end, 3665f, side * 500, 56f, 112f, eye),
				Gate(end, 1915f, 0f, 39f, 76f, eye),
				Handoff(end, eye)
			};
			if (TurnsFit(list, training, gateScale) && Fit(list, end, terrain, Cached, gateScale, 0.06f, climbLimit) != null)
			{
				yield return list;
				yield break;
			}
		}
		float[] array = finalLengths;
		foreach (float nominal in array)
		{
			if (!standard || (nominal == 420f && best != null))
			{
				break;
			}
			float join = nominal;
			float penalty = (3665f - nominal) * 0.095f;
			if (penalty >= bestCost)
			{
				break;
			}
			List<ArrivalGate> list2 = new List<ArrivalGate>(5);
			if (side != 0)
			{
				float num = 1750f;
				float num2 = (training ? 500f : Mathf.Lerp(500f, 600f, difficulty));
				list2.Add(Gate(end, join + 2f * num, (float)side * num2, 56f, 112f, eye));
				list2.Add(Gate(end, join + num, (float)side * num2 / 3f, 48f, 96f, eye));
			}
			AddFinal(list2, end, join, eye);
			Consider(list2, penalty);
			yield return null;
			float[] array2;
			if (nominal <= 2550f && penalty < bestCost)
			{
				array2 = new float[4] { 1750f, 1650f, 1150f, 800f };
				foreach (float length in array2)
				{
					float[] array3 = ((side == 0) ? new float[1] : new float[5] { 0f, 140f, 310f, -160f, -320f });
					foreach (float num3 in array3)
					{
						List<ArrivalGate> path = new List<ArrivalGate>
						{
							Gate(end, join + 2f * length, side * 530, 56f, 112f, eye),
							Gate(end, join + length, (float)side * num3, 42f, 92f, eye),
							Gate(end, join, 0f, 18f, 50f, eye),
							Handoff(end, eye)
						};
						Consider(path, penalty + 4f + Mathf.Abs(num3) * 0.01f + (1750f - length) * 0.012f);
						yield return null;
					}
				}
			}
			if (best != null && bestCost < 2f)
			{
				break;
			}
			if (side == 0)
			{
				continue;
			}
			array2 = new float[5] { 1750f, 2400f, 1450f, 1000f, 800f };
			foreach (float length in array2)
			{
				float[] array3 = new float[3] { 110f, 235f, 350f };
				foreach (float num4 in array3)
				{
					List<ArrivalGate> path2 = new List<ArrivalGate>
					{
						Gate(end, join + length * 2f, side * 500, 56f, 112f, eye),
						Gate(end, join + length, (float)side * num4, 48f, 96f, eye)
					};
					AddFinal(path2, end, join, eye);
					Consider(path2, penalty + 5f + Mathf.Abs(num4 - 190f) * 0.04f + Mathf.Abs(length - 1750f) * 0.01f);
					yield return null;
				}
			}
			array2 = new float[3] { 120f, 230f, 360f };
			foreach (float length in array2)
			{
				float[] array3 = new float[5] { 1450f, 1100f, 660f, 940f, 1240f };
				foreach (float num5 in array3)
				{
					List<ArrivalGate> path3 = new List<ArrivalGate>
					{
						Gate(end, join + 3f * num5, side * 500, 56f, 112f, eye),
						Gate(end, join + 2f * num5, (float)side * (180f - length * 0.8f), 50f, 100f, eye),
						Gate(end, join + num5, (float)(-side) * length, 44f, 88f, eye)
					};
					AddFinal(path3, end, join, eye);
					Consider(path3, penalty + 10f + length * 0.018f + Mathf.Abs(num5 - 940f) * 0.015f);
					yield return null;
				}
			}
			if (training)
			{
				array2 = new float[3] { 790f, 1070f, 1400f };
				foreach (float length in array2)
				{
					float[] array3 = new float[3] { 90f, 155f, 220f };
					foreach (float num6 in array3)
					{
						List<ArrivalGate> list3 = new List<ArrivalGate>
						{
							Gate(end, join + 3f * length, side * 500, 56f, 112f, eye),
							Gate(end, join + 2f * length, side * 95, 50f, 101f, eye),
							Gate(end, join + length, (float)(-side) * num6, 44f, 89f, eye)
						};
						AddFinal(list3, end, join, eye);
						ArrivalGate value = list3[3];
						value.Point -= end.Right * ((float)side * num6 * 0.56f);
						list3[3] = value;
						Consider(list3, penalty + 8f + Mathf.Abs(length - 1070f) * 0.01f);
						yield return null;
					}
				}
			}
			array2 = new float[3] { 350f, 550f, 790f };
			foreach (float length in array2)
			{
				float cost = penalty + 22f + length * 0.017f;
				if (!(cost >= bestCost))
				{
					float[] array3 = new float[4] { 1100f, 830f, 620f, 440f };
					foreach (float num7 in array3)
					{
						List<ArrivalGate> path4 = ValleyEntry(end, side, join, num7, length, eye);
						Consider(path4, cost + Mathf.Abs(num7 - 620f) * 0.012f);
						yield return null;
					}
				}
			}
			array2 = turnRadii;
			foreach (float length in array2)
			{
				if (training && length < 900f)
				{
					continue;
				}
				float cost = penalty + 8f + (length - 750f) * 0.03f;
				if (cost >= bestCost)
				{
					continue;
				}
				float[] array3 = turnSweeps;
				foreach (float num8 in array3)
				{
					float num9 = cost + (num8 - 38f) * 0.26f;
					if (num9 < bestCost)
					{
						Consider(CurvedEntry(end, side, join, length, num8, eye), num9);
					}
					yield return null;
				}
			}
		}
		if (standard && side != 0 && (best == null || (training && best.Count > 6)))
		{
			int[] array4 = new int[2]
			{
				side,
				-side
			};
			foreach (int j in array4)
			{
				array = new float[5] { 650f, 540f, 465f, 400f, 350f };
				foreach (float nominal in array)
				{
					float[] array2 = new float[3] { 550f, 700f, 425f };
					foreach (float penalty in array2)
					{
						float[] array3 = new float[4] { 95f, 125f, 155f, 70f };
						foreach (float join in array3)
						{
							float[] array5 = new float[3] { 0.46f, 0.59f, 0.72f };
							foreach (float num10 in array5)
							{
								float num11 = join + penalty * num10;
								float num12 = num11 + penalty * num10;
								List<ArrivalGate> list4 = new List<ArrivalGate>();
								float num13 = nominal + 3f * penalty;
								if (j != side)
								{
									list4.Add(Gate(end, num13 + 1500f, side * 290, 56f, 112f, eye));
									list4.Add(Gate(end, num13 + 760f, (float)j * num12 * 0.48f, 50f, 102f, eye));
								}
								list4.Add(Gate(end, num13, (float)j * num12, 48f, 98f, eye));
								list4.Add(Gate(end, nominal + 2f * penalty, (float)j * num11, 38f, 88f, eye));
								list4.Add(Gate(end, nominal + penalty, (float)j * join, 28f, 76f, eye));
								list4.Add(Gate(end, nominal, 0f, 18f, 54f, eye));
								list4.Add(Handoff(end, eye));
								Consider(list4, (3665f - nominal) * 0.095f + 6f);
								yield return null;
							}
						}
					}
				}
			}
		}
		if (standard && best == null && side == 0)
		{
			for (float nominal = 1025f; nominal >= 400f; nominal -= 25f)
			{
				List<ArrivalGate> list5 = new List<ArrivalGate>(3);
				AddFinal(list5, end, nominal, eye);
				ArrivalGate value2 = list5[0];
				value2.Height = 42f;
				list5[0] = value2;
				Consider(list5, (3665f - nominal) * 0.095f);
				yield return null;
				if (best != null)
				{
					break;
				}
			}
		}
		if (best == null)
		{
			climbLimit = (training ? 0.155f : 0.19f);
			array = new float[4] { 165f, 125f, 90f, 65f };
			foreach (float nominal in array)
			{
				if (!ClearThreshold(nominal))
				{
					continue;
				}
				float[] array2 = new float[9] { 1750f, 1450f, 1000f, 700f, 475f, 320f, 210f, 140f, 95f };
				foreach (float penalty in array2)
				{
					float join = nominal + penalty;
					float[] array3 = new float[4] { 1750f, 1500f, 950f, 560f };
					foreach (float length in array3)
					{
						float[] array5 = ((side == 0) ? new float[1] : new float[5] { 0f, 150f, -150f, 320f, -320f });
						foreach (float num14 in array5)
						{
							List<ArrivalGate> path5 = new List<ArrivalGate>
							{
								Gate(end, join + 3f * length, side * 600, 52f, 110f, eye),
								Gate(end, join + 2f * length, (float)side * (285f + num14), 38f, 90f, eye),
								Gate(end, join + length, (float)side * num14, 25f, 70f, eye),
								Gate(end, join, 0f, 12f, 46f, eye),
								Handoff(end, eye, nominal)
							};
							Consider(path5, (1750f - penalty) * 0.07f + (1750f - length) * 0.03f);
							yield return null;
						}
					}
					if (best != null)
					{
						break;
					}
				}
				if (best != null)
				{
					break;
				}
			}
		}
		if (best == null)
		{
			array = new float[5] { 400f, 250f, 165f, 100f, 65f };
			foreach (float nominal in array)
			{
				if (!ClearThreshold(nominal))
				{
					continue;
				}
				float[] array2 = new float[4] { 1750f, 1400f, 900f, 550f };
				foreach (float penalty in array2)
				{
					float[] array3 = ((side == 0) ? new float[1] : new float[5] { 0f, 110f, -110f, 240f, -240f });
					foreach (float join in array3)
					{
						float[] array5 = ((side == 0) ? new float[1] : new float[4] { 450f, -450f, 900f, -900f });
						foreach (float num15 in array5)
						{
							List<ArrivalGate> path6 = new List<ArrivalGate>
							{
								Gate(end, nominal + 3f * penalty, side * 600, 52f, 110f, eye),
								Gate(end, nominal + 2f * penalty, (float)side * num15, 36f, 88f, eye),
								Gate(end, nominal + penalty, (float)side * join, 22f, 64f, eye),
								Handoff(end, eye, nominal),
								threshold
							};
							Consider(path6, (1750f - penalty) * 0.06f);
							yield return null;
						}
					}
				}
				if (best != null)
				{
					best.RemoveAt(best.Count - 1);
					ArrivalGate value3 = best[best.Count - 1];
					value3.StartsShortFinal = true;
					best[best.Count - 1] = value3;
					break;
				}
			}
		}
		if (best == null)
		{
			foreach (List<ArrivalGate> item2 in FindValley(end, side, eye, terrain, Cached, gateScale, climbLimit))
			{
				if (item2 != null)
				{
					best = item2;
					break;
				}
				yield return null;
			}
		}
		ThinDetour(best, end, terrain);
		if (best != null && best.Count >= 3 && !best[best.Count - 1].StartsShortFinal)
		{
			int num16 = best.Count - 1;
			ArrivalGate arrivalGate = best[num16 - 2];
			if ((arrivalGate.Point - best[num16].Point).magnitude < 2300f && Mathf.Abs(Vector3.Dot(arrivalGate.Point - end.Threshold, end.Right)) < 0.1f && Mathf.Abs(arrivalGate.Point.y - end.Threshold.y - RunwayGlide.Height(aim, Vector3.Dot(arrivalGate.Point - end.Threshold, end.Forward))) < 0.02f)
			{
				List<ArrivalGate> list6 = new List<ArrivalGate>(best);
				list6.RemoveAt(num16 - 1);
				float[] peak = list6.ConvertAll((ArrivalGate g) => g.Point.y).ToArray();
				if (TerrainMix(list6, peak, terrain) <= 1f)
				{
					best = list6;
				}
			}
		}
		if (best != null && best.Count >= 3 && !best[best.Count - 1].StartsShortFinal)
		{
			int count = best.Count;
			ArrivalGate arrivalGate2 = best[count - 2];
			ArrivalGate arrivalGate3 = best[count - 1];
			if (Horizontal(arrivalGate2.Point - arrivalGate3.Point).magnitude < 1250f)
			{
				arrivalGate2.Width = arrivalGate3.Width;
				arrivalGate2.Height = arrivalGate3.Height;
				arrivalGate2.StartsShortFinal = true;
				if (Deficit(arrivalGate2, threshold, terrain, 4f, 0f) <= 0.01f)
				{
					best[count - 2] = arrivalGate2;
					best.RemoveAt(count - 1);
				}
			}
		}
		if (best != null)
		{
			yield return best;
		}
		bool Cached(Vector3 p, out float h)
		{
			Vector2 key = new Vector2(p.x, p.z);
			if (samples.TryGetValue(key, out h))
			{
				return true;
			}
			if (!terrain(p, out h))
			{
				return false;
			}
			samples.Add(key, h);
			return true;
		}
		bool ClearThreshold(float station)
		{
			ArrivalGate a = Handoff(end, eye, station);
			a.Height *= gateScale;
			a.Width *= gateScale;
			return Deficit(a, threshold, terrain, 1f, 0f) <= 0.01f;
		}
		void Consider(List<ArrivalGate> list7, float num18)
		{
			float num17 = LengthToRunway(list7, end);
			if (!(num17 > 4600f) && TurnsFit(list7, training, gateScale))
			{
				num18 += Mathf.Max(0f, num17 - 3500f) * 0.07f;
				if (!(num18 >= bestCost))
				{
					float num19 = 0f;
					float num20 = float.PositiveInfinity;
					float num21 = 0f;
					Vector3 vector = Vector3.zero;
					for (int num22 = 1; num22 < list7.Count; num22++)
					{
						Vector3 vector2 = Horizontal(list7[num22].Point - list7[num22 - 1].Point);
						if (num22 > 1)
						{
							num19 = Mathf.Max(num19, Vector3.Angle(vector, vector2));
						}
						num21 += Mathf.Abs(vector2.magnitude - 1750f);
						num20 = Mathf.Min(num20, vector2.magnitude);
						vector = vector2;
					}
					num18 += num21 / (float)(list7.Count - 1) * 0.04f;
					if (training)
					{
						num18 += (float)(Mathf.Max(0, list7.Count - 5) * 26);
					}
					num18 += Mathf.Max(0f, num19 - (float)(training ? 7 : 13)) * (float)(training ? 4 : 3) + Mathf.Max(0f, (float)(training ? 950 : 800) - num20) * 0.07f;
					float mixLimit = Mathf.Min(1f, (bestCost - num18) / (2300f * (climbLimit - 0.05240778f)));
					if (!(num18 >= bestCost) && Fit(list7, end, terrain, Cached, gateScale, mixLimit, climbLimit) != null)
					{
						float num23 = 0.05240778f;
						for (int num24 = 1; num24 < list7.Count; num24++)
						{
							float magnitude = Horizontal(list7[num24].Point - list7[num24 - 1].Point).magnitude;
							num23 = Mathf.Max(num23, (list7[num24 - 1].Point.y - list7[num24].Point.y) / magnitude);
						}
						float num25 = num18 + (num23 - 0.05240778f) * 2300f;
						if (num25 < bestCost)
						{
							bestCost = num25;
							best = list7;
						}
					}
				}
			}
		}
	}

	internal static List<ArrivalGate> GoAround(ArrivalEnd end, List<ArrivalGate> arrival, Vector3 plane, Vector3 heading, Surface terrain)
	{
		foreach (List<ArrivalGate> item in ReturnPath.Search(end, ReturnPath.RecoveryLeg(end, arrival), plane, heading, terrain))
		{
			if (item != null)
			{
				return item;
			}
		}
		return null;
	}
}
