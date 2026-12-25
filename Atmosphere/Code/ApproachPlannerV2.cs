using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachPlannerV2
{
	internal enum Availability
	{
		Checking,
		Ready,
		TerrainBlocked,
		TerrainUnavailable,
		NoUsableRoute
	}

	internal sealed class Request
	{
		internal Availability Status;

		internal List<List<ArrivalGate>> Routes;
	}

	private sealed class Candidate
	{
		internal List<ArrivalGate> Gates;

		internal float Score;
	}

	private sealed class Clearance
	{
		internal bool Unknown;

		internal float Height;
	}

	private readonly Dictionary<(ArrivalEnd, int, int), List<List<ArrivalGate>>> cached = new Dictionary<(ArrivalEnd, int, int), List<List<ArrivalGate>>>();

	private int revision = -1;

	private int coverage = -1;

	private const int WorkBatch = 6;

	private const float SampleSpacing = 8f;

	private const float AirframeMargin = 2f;

	private const float FarLimit = 4600f;

	private static readonly float[] standardFinals = new float[10] { 3000f, 2050f, 1450f, 1000f, 650f, 400f, 250f, 165f, 100f, 65f };

	private static readonly int[] sides = new int[3] { 0, -1, 1 };

	internal IEnumerable<List<ArrivalGate>> Search(ArrivalEnd end, int? side, float speed, Request request)
	{
		if (!NavigationSurface.Available)
		{
			request.Status = Availability.TerrainUnavailable;
			yield break;
		}
		int currentRevision = NavigationSurface.Revision;
		int currentCoverage = NavigationSurface.CoverageRevision;
		if (revision != currentRevision || coverage != currentCoverage || cached.Count >= 96)
		{
			cached.Clear();
			revision = currentRevision;
			coverage = currentCoverage;
		}
		int num = ((!(speed < 50f)) ? ((speed < 85f) ? 1 : 2) : 0);
		(ArrivalEnd end, int, int band) key = (end: end, side ?? 2, band: num);
		if (cached.TryGetValue(key, out var value))
		{
			request.Status = Availability.Ready;
			foreach (List<ArrivalGate> item in value)
			{
				yield return item;
			}
			yield break;
		}
		using (IEnumerator<List<ArrivalGate>> survey = Survey(end, side, num switch
		{
			1 => 85, 
			0 => 50, 
			_ => 115, 
		}, NavigationSurface.PreparedHeight, request).GetEnumerator())
		{
			while (currentRevision == NavigationSurface.Revision && NavigationSurface.Available && survey.MoveNext())
			{
				if (survey.Current != null && request.Routes != null && currentCoverage == NavigationSurface.CoverageRevision && revision == currentRevision && coverage == currentCoverage)
				{
					cached[key] = request.Routes;
				}
				yield return survey.Current;
			}
		}
		if (request.Status == Availability.Checking)
		{
			request.Status = Availability.TerrainUnavailable;
		}
	}

	internal static IEnumerable<List<ArrivalGate>> Survey(ArrivalEnd end, int? side, float speed, ArrivalPath.Surface surface, Request request)
	{
		request.Status = Availability.Checking;
		request.Routes = null;
		Vector3 aim = ArrivalLeg.LandingGate(end, new ArrivalGate(end.Threshold, end.Size.x, 9f)).Point;
		float runwayWidth = Mathf.Clamp(end.Size.x * 0.86f, 12f, 42f);
		List<Candidate> options = new List<Candidate>();
		Clearance final = new Clearance();
		Dictionary<Vector2, float> samples = new Dictionary<Vector2, float>();
		float validated = 0f;
		float previous = 0f - RunwayGlide.Aim(end.Size.y);
		for (float distance = previous + 8f; distance <= 3008f; distance += 8f)
		{
			Vector3 center = Point(end, distance, 0f);
			float t = Mathf.InverseLerp(previous, 140f, distance);
			float halfWidth = Mathf.Lerp(2.5f, runwayWidth * 0.5f, t);
			float padding = Mathf.Lerp(0.22f, 5.25f, t);
			float num = Floor(Height, center, end.Right, halfWidth, padding, final) - center.y;
			if (final.Unknown || num > 0.01f)
			{
				break;
			}
			validated = distance;
			if ((int)((distance - previous) / 8f) % 6 == 0)
			{
				yield return null;
			}
		}
		if (validated < 65f)
		{
			request.Status = (final.Unknown ? Availability.TerrainUnavailable : Availability.TerrainBlocked);
			yield break;
		}
		bool incomplete = final.Unknown;
		float radius = TurnRadius(speed);
		for (int tier = 0; tier < 2; tier++)
		{
			if (options.Count != 0)
			{
				break;
			}
			bool demanding = tier == 1;
			int inspected = 0;
			float[] array = standardFinals;
			for (int i = 0; i < array.Length; i++)
			{
				float distance = array[i];
				if (distance > validated)
				{
					continue;
				}
				if (inspected++ >= 3 && options.Count > 0)
				{
					break;
				}
				int[] array2 = sides;
				foreach (int entrySide in array2)
				{
					if (side.HasValue && side.Value != entrySide)
					{
						continue;
					}
					ArrivalGate arrivalGate = Gate(end, distance, 0f, runwayWidth, 9f);
					ArrivalGate inner = arrivalGate;
					float num2 = 4600f - distance;
					int entryCount = ((!(num2 > 2900f)) ? 1 : 2);
					float spacing = Mathf.Min(1750f, num2 / (float)entryCount);
					List<ArrivalGate> gates = new List<ArrivalGate>(4) { arrivalGate };
					Clearance check = new Clearance();
					float steepest = 0.05240778f;
					bool usable = true;
					for (int k = 1; k <= entryCount; k++)
					{
						float a = ((!demanding) ? ((k == 1) ? 210 : 515) : ((k == 1) ? 340 : 760));
						float offset = (float)entrySide * Mathf.Min(a, spacing * (demanding ? 0.34f : 0.22f) * (float)k);
						ArrivalGate outer = Gate(end, distance + (float)k * spacing, offset, (k == 1) ? 54 : 78, (k == 1) ? 26 : 42);
						foreach (List<ArrivalGate> item2 in SetMinimumHeight(inner, outer, Height, check))
						{
							yield return item2;
						}
						incomplete |= check.Unknown;
						if (check.Unknown || !FlightTelemetry.Finite(check.Height))
						{
							usable = false;
							break;
						}
						outer.Point.y = Mathf.Max(outer.Point.y, check.Height);
						float magnitude = Flat(outer.Point - inner.Point).magnitude;
						float num3 = (outer.Point.y - inner.Point.y) / magnitude;
						float num4;
						if (demanding)
						{
							num4 = (end.Training ? 0.115f : 0.175f);
						}
						else
						{
							num4 = (end.Training ? 0.106f : 0.151f);
						}
						if (num3 > num4)
						{
							usable = false;
							break;
						}
						steepest = Mathf.Max(steepest, num3);
						gates.Insert(0, outer);
						inner = outer;
					}
					if (usable)
					{
						if (distance > 1900f)
						{
							gates.Add(Gate(end, distance - 1750f, 0f, runwayWidth, 9f));
						}
						ArrivalGate value = gates[gates.Count - 1];
						value.StartsShortFinal = distance < 750f;
						gates[gates.Count - 1] = value;
						ArrivalPath.Orient(gates, end.Forward);
						float num5 = TurnDemand(gates, end.Forward, radius, demanding ? 32 : 24);
						if (!float.IsPositiveInfinity(num5))
						{
							float score = (3000f - distance) * 0.043f + (steepest - 0.05240778f) * 2450f + num5 * 2.9f + (float)(Mathf.Abs(entrySide) * 14) + Mathf.Abs(spacing - 1750f) * 0.036f;
							options.Add(new Candidate
							{
								Gates = gates,
								Score = score
							});
						}
					}
				}
				if (options.Exists((Candidate candidate) => candidate.Score < 60f))
				{
					break;
				}
			}
		}
		if (options.Count == 0)
		{
			request.Status = (incomplete ? Availability.TerrainUnavailable : Availability.NoUsableRoute);
			yield break;
		}
		options.Sort((Candidate candidate, Candidate b) => candidate.Score.CompareTo(b.Score));
		request.Status = Availability.Ready;
		request.Routes = new List<List<ArrivalGate>>(3);
		HashSet<int> hashSet = new HashSet<int>();
		foreach (Candidate item3 in options)
		{
			float num6 = Vector3.Dot(item3.Gates[0].Point - aim, end.Right);
			int item = ((!(Mathf.Abs(num6) < 1f)) ? Math.Sign(num6) : 0);
			if (hashSet.Add(item))
			{
				request.Routes.Add(item3.Gates);
			}
		}
		foreach (List<ArrivalGate> route in request.Routes)
		{
			yield return route;
		}
		bool Height(Vector3 position, out float height)
		{
			Vector2 key = new Vector2(position.x, position.z);
			if (samples.TryGetValue(key, out height))
			{
				return true;
			}
			if (!surface(position, out height))
			{
				return false;
			}
			samples.Add(key, height);
			return true;
		}
	}

	private static float Floor(ArrivalPath.Surface surface, Vector3 center, Vector3 right, float halfWidth, float padding, Clearance state)
	{
		float num = float.NegativeInfinity;
		for (int i = -2; i <= 2; i++)
		{
			if (!surface(center + right * (halfWidth * (float)i * 0.5f), out var h))
			{
				state.Unknown = true;
				return float.PositiveInfinity;
			}
			num = Mathf.Max(num, h + padding);
		}
		return num;
	}

	private static IEnumerable<List<ArrivalGate>> SetMinimumHeight(ArrivalGate inner, ArrivalGate outer, ArrivalPath.Surface surface, Clearance result)
	{
		Vector3 vector = Flat(outer.Point - inner.Point);
		Vector3 right = Vector3.Cross(Vector3.up, vector.normalized);
		int count = Mathf.Max(1, Mathf.CeilToInt(vector.magnitude / 8f));
		result.Height = inner.Point.y + vector.magnitude * 0.05240778f;
		for (int i = 0; i <= count; i++)
		{
			float num = (float)i / (float)count;
			Vector3 center = Vector3.Lerp(inner.Point, outer.Point, num);
			float padding = Mathf.Lerp(inner.Height, outer.Height, num) * 0.5f + ((inner.Height == 0f) ? Mathf.Lerp(0.35f, 2f, num) : 2f);
			float num2 = Floor(surface, center, right, Mathf.Lerp(inner.Width, outer.Width, num) * 0.5f, padding, result);
			if (result.Unknown)
			{
				break;
			}
			if (i == 0)
			{
				if (inner.Point.y + 0.01f < num2)
				{
					result.Height = float.PositiveInfinity;
					break;
				}
			}
			else
			{
				result.Height = Mathf.Max(result.Height, inner.Point.y + (num2 - inner.Point.y) / num);
			}
			if ((i + 1) % 6 == 0)
			{
				yield return null;
			}
		}
	}

	private static Vector3 Flat(Vector3 v)
	{
		return Vector3.ProjectOnPlane(v, Vector3.up);
	}

	private static float TurnRadius(float speed)
	{
		return Mathf.Clamp(speed * speed / 9f, 260f, 1700f);
	}

	private static Vector3 Point(ArrivalEnd end, float distance, float offset)
	{
		return end.Threshold - end.Forward * distance + end.Right * offset + Vector3.up * RunwayGlide.Height(RunwayGlide.Aim(end.Size.y), 0f - distance);
	}

	private static ArrivalGate Gate(ArrivalEnd end, float distance, float offset, float width, float height)
	{
		return new ArrivalGate(Point(end, distance, offset), width, height);
	}

	private static float TurnDemand(List<ArrivalGate> gates, Vector3 forward, float radius, float maximumTurn)
	{
		float num = 0f;
		for (int i = 1; i < gates.Count; i++)
		{
			Vector3 vector = Flat(gates[i].Point - gates[i - 1].Point);
			Vector3 to = ((i == gates.Count - 1) ? (forward * 220f) : Flat(gates[i + 1].Point - gates[i].Point));
			float num2 = Vector3.Angle(vector, to);
			float num3 = radius * Mathf.Tan(num2 * (MathF.PI / 180f) * 0.5f);
			if (num2 > maximumTurn || num3 > vector.magnitude * 0.64f || num3 > to.magnitude * 0.8f)
			{
				return float.PositiveInfinity;
			}
			num = Mathf.Max(num, num2);
		}
		return num;
	}

	internal static bool HasLead(ArrivalGate gate, Vector3 position, Vector3 velocity)
	{
		Vector3 to = Flat(gate.Point - position);
		Vector3 vector = Flat(velocity);
		if (vector.sqrMagnitude < 4f)
		{
			return false;
		}
		float num = Vector3.Angle(vector, to);
		if (!(num < 8f))
		{
			if (num <= 32f)
			{
				return to.magnitude > vector.magnitude * 1.35f + TurnRadius(vector.magnitude) * Mathf.Tan(num * (MathF.PI / 180f) * 0.5f);
			}
			return false;
		}
		return true;
	}

	internal static bool ClimbGateReached(ArrivalGate gate, Vector3 crossing)
	{
		Vector3 rhs = Vector3.Cross(Vector3.up, gate.Normal);
		if (crossing.y >= gate.Point.y - gate.Height * 0.5f)
		{
			return Mathf.Abs(Vector3.Dot(crossing - gate.Point, rhs)) <= gate.Width * 0.5f;
		}
		return false;
	}

	internal static IEnumerable<List<ArrivalGate>> Missed(Vector3 position, Vector3 heading, float speed, ArrivalPath.Surface surface, Request request)
	{
		request.Status = Availability.Checking;
		heading = Flat(heading).normalized;
		bool incomplete = false;
		float straight = Mathf.Clamp(speed * 4f, 170f, 460f);
		int[] array = new int[5] { 0, -12, 12, -22, 22 };
		for (int i = 0; i < array.Length; i++)
		{
			Vector3 vector = Quaternion.AngleAxis(array[i], Vector3.up) * heading;
			ArrivalGate first = new ArrivalGate(position + heading * straight + Vector3.up * (straight * 0.062f), 56f, 40f);
			ArrivalGate end = new ArrivalGate(first.Point + vector * 1050f + Vector3.up * 65.1f, 96f, 60f);
			List<ArrivalGate> path = new List<ArrivalGate> { first, end };
			ArrivalPath.Orient(path, vector);
			Clearance check = new Clearance();
			ArrivalGate inner = new ArrivalGate(position, 6f, 0f);
			foreach (List<ArrivalGate> item in SetMinimumHeight(inner, first, surface, check))
			{
				yield return item;
			}
			incomplete |= check.Unknown;
			if (check.Unknown || check.Height > first.Point.y + 0.01f)
			{
				continue;
			}
			foreach (List<ArrivalGate> item2 in SetMinimumHeight(first, end, surface, check))
			{
				yield return item2;
			}
			incomplete |= check.Unknown;
			if (!check.Unknown && !(check.Height > end.Point.y + 0.01f))
			{
				request.Status = Availability.Ready;
				yield return path;
				yield break;
			}
		}
		request.Status = (incomplete ? Availability.TerrainUnavailable : Availability.TerrainBlocked);
	}
}
