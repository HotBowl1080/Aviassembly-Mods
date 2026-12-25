using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class LandingResult
{
	internal int Score;

	internal float Impact;

	internal float Bank;

	internal float TrackError;

	internal float Offset;

	internal ArrivalEnd Runway;

	internal bool Water;

	internal bool IsRyanAir => Score <= 12;

	internal string Grade
	{
		get
		{
			if (Score < 92)
			{
				if (Score < 78)
				{
					if (Score < 60)
					{
						if (!IsRyanAir)
						{
							return "Hard";
						}
						return "RyanAir";
					}
					return "Firm";
				}
				return "Good";
			}
			return "Smooth";
		}
	}

	private static float Penalty(float value, float start, float end, float maximum)
	{
		if (!FlightTelemetry.Finite(value))
		{
			return 0f;
		}
		return maximum * Mathf.InverseLerp(start, end, value);
	}

	internal static int Calculate(float impact, float bank, float trackError, float offsetRatio)
	{
		return Mathf.RoundToInt(Mathf.Max(0f, 100f - Penalty(impact, 0.85f, 9f, 66f) - Penalty(Mathf.Abs(bank), 5f, 34f, 34f) - Penalty(trackError, 6f, 45f, 28f) - Penalty(offsetRatio, 0.3f, 1f, 16f)));
	}

	internal static ArrivalEnd IdentifyRunway(IReadOnlyList<ArrivalEnd> runways, Vector3 contact, Vector3 position, Vector3 velocity, out float trackError, out float offset)
	{
		trackError = (offset = float.NaN);
		Vector3 vector = Vector3.ProjectOnPlane(velocity, Vector3.up);
		if (vector.sqrMagnitude < 16f)
		{
			return null;
		}
		Vector3 normalized = vector.normalized;
		ArrivalEnd result = null;
		float num = float.PositiveInfinity;
		foreach (ArrivalEnd runway in runways)
		{
			if (!runway.IsRunway || runway.Forward.sqrMagnitude < 0.9f || runway.Size.x <= 0f)
			{
				continue;
			}
			Vector3 lhs = contact - runway.Threshold;
			float num2 = Vector3.Dot(normalized, runway.Forward);
			float num3 = Vector3.Dot(lhs, runway.Forward);
			float num4 = Mathf.Abs(Vector3.Dot(lhs, runway.Right));
			if (!(num2 < 0f) && !(num3 < 0f) && !(num3 > runway.Size.y) && !(num4 > runway.Size.x * 0.5f) && !(Mathf.Abs(lhs.y) > 3f))
			{
				float num5 = Mathf.Abs(lhs.y) + num4;
				if (!(num5 >= num))
				{
					num = num5;
					result = runway;
					trackError = Vector3.Angle(normalized, runway.Forward);
					offset = Mathf.Abs(Vector3.Dot(position - runway.Threshold, runway.Right));
				}
			}
		}
		return result;
	}
}
