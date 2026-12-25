using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class ApproachLength
{
	private const float MinimumLeg = 550f;

	private const float SampleSpacing = 8f;

	private const float Clearance = 2f;

	private const int WorkBatch = 6;

	internal static IEnumerable<List<ArrivalGate>> Extend(ArrivalEnd end, List<ArrivalGate> route, float minimum, float desired, ArrivalPath.Surface terrain)
	{
		if (route == null || route.Count == 0 || !FlightTelemetry.Finite(minimum))
		{
			yield break;
		}
		desired = (FlightTelemetry.Finite(desired) ? Mathf.Max(minimum, desired) : minimum);
		float length = ArrivalPath.LengthToRunway(route, end);
		if (length >= desired)
		{
			yield return route;
			yield break;
		}
		ArrivalGate inner = route[0];
		Vector3 inbound = Vector3.ProjectOnPlane(inner.Normal, Vector3.up).normalized;
		if (inbound.sqrMagnitude < 0.5f)
		{
			if (length >= minimum)
			{
				yield return route;
			}
			yield break;
		}
		List<ArrivalGate> extension = new List<ArrivalGate>();
		int count = Mathf.CeilToInt((desired - length) / 1750f);
		float spacing = Mathf.Max(550f, (desired - length + 1f) / (float)count);
		for (int i = 0; i < count; i++)
		{
			ArrivalGate? accepted = null;
			foreach (ArrivalGate? item in SurveyLeg(end, inner, inbound, spacing, terrain))
			{
				if (item.HasValue)
				{
					accepted = item;
				}
				else
				{
					yield return null;
				}
			}
			float num = Mathf.Max(550f, minimum - length + 1f);
			if (!accepted.HasValue && length < minimum && num < spacing)
			{
				foreach (ArrivalGate? item2 in SurveyLeg(end, inner, inbound, num, terrain))
				{
					if (item2.HasValue)
					{
						accepted = item2;
					}
					else
					{
						yield return null;
					}
				}
			}
			if (!accepted.HasValue)
			{
				break;
			}
			ArrivalGate value = accepted.Value;
			length += Vector3.ProjectOnPlane(value.Point - inner.Point, Vector3.up).magnitude;
			extension.Add(value);
			inner = value;
		}
		if (!(length < minimum))
		{
			if (extension.Count == 0)
			{
				yield return route;
				yield break;
			}
			extension.Reverse();
			extension.AddRange(route);
			yield return extension;
		}
	}

	private static IEnumerable<ArrivalGate?> SurveyLeg(ArrivalEnd end, ArrivalGate inner, Vector3 inbound, float spacing, ArrivalPath.Surface terrain)
	{
		float grade = (end.IsRunway ? 0.05240778f : 0.08f);
		float maxGrade;
		if (end.Training)
		{
			maxGrade = 0.106f;
		}
		else
		{
			maxGrade = (end.IsRunway ? 0.15f : 0.12f);
		}
		float rise = grade * spacing;
		Vector3 right = Vector3.Cross(Vector3.up, inbound);
		int steps = Mathf.CeilToInt(spacing / 8f);
		int leadSteps = Mathf.CeilToInt(33.75f);
		for (int i = 0; i <= steps + leadSteps; i++)
		{
			float num = Mathf.Min(1f, (float)i / (float)steps);
			float num2 = 270f * (float)Mathf.Max(0, i - steps) / (float)leadSteps;
			Vector3 vector = inner.Point - inbound * (spacing * num + num2);
			for (int j = -3; j <= 3; j++)
			{
				if (!terrain(vector + right * (inner.Width * (float)j / 6f), out var h) || !FlightTelemetry.Finite(h))
				{
					yield break;
				}
				float num3 = Mathf.Max(-8f, h) + inner.Height * 0.5f + 2f - inner.Point.y - num2 * grade;
				if (i == 0)
				{
					if (num3 > 0.01f)
					{
						yield break;
					}
				}
				else
				{
					rise = Mathf.Max(rise, num3 / num);
				}
			}
			if (rise > maxGrade * spacing)
			{
				yield break;
			}
			if ((i + 1) % 6 == 0)
			{
				yield return null;
			}
		}
		Vector3 p = inner.Point - inbound * spacing + Vector3.up * rise;
		yield return new ArrivalGate(p, inner.Width, inner.Height)
		{
			Normal = inbound
		};
	}
}
