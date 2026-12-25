using UnityEngine;

namespace Aviassembly.Atmosphere;

internal readonly struct RunwayInstrumentGuidance
{
	internal readonly float Along;

	internal readonly float Across;

	internal readonly float Height;

	internal readonly float Rate;

	internal readonly float AlongSpeed;

	internal readonly float TrackError;

	internal readonly float Aim;

	internal readonly float Length;

	internal readonly float Width;

	internal bool PastThreshold => Along >= 0f;

	internal bool OnStrip
	{
		get
		{
			if (PastThreshold && Along <= Length)
			{
				return Mathf.Abs(Across) <= Width * 0.5f;
			}
			return false;
		}
	}

	internal bool TrackValid => FlightTelemetry.Finite(TrackError);

	internal float DistanceToAim => Aim - Along;

	internal float Remaining => Mathf.Max(0f, Length - Along);

	internal bool Flare
	{
		get
		{
			if (OnStrip && DistanceToAim >= -20f && Mathf.Abs(Across) <= Width * 0.34f && TrackValid && Mathf.Abs(TrackError) <= 15f && AlongSpeed > 4f && Rate < -0.15f && Height > 0f)
			{
				return Height <= Mathf.Clamp(2f - Rate * 1.25f, 3f, 8f);
			}
			return false;
		}
	}

	private RunwayInstrumentGuidance(ArrivalEnd runway, Vector3 position, Vector3 velocity)
	{
		Vector3 lhs = position - runway.Threshold;
		Along = Vector3.Dot(lhs, runway.Forward);
		Across = Vector3.Dot(lhs, runway.Right);
		Height = lhs.y;
		Rate = velocity.y;
		AlongSpeed = Vector3.Dot(velocity, runway.Forward);
		float num = Vector3.Dot(velocity, runway.Right);
		TrackError = ((AlongSpeed * AlongSpeed + num * num < 1f) ? float.NaN : (Mathf.Atan2(num, AlongSpeed) * 57.29578f));
		Width = runway.Size.x;
		Length = runway.Size.y;
		Aim = RunwayGlide.Aim(Length);
	}

	internal static bool TryRead(ArrivalEnd runway, Vector3 position, Vector3 velocity, out RunwayInstrumentGuidance reading)
	{
		reading = default;
		if (runway == null || !runway.IsRunway || !FlightTelemetry.Finite(position) || !FlightTelemetry.Finite(velocity) || !FlightTelemetry.Finite(runway.Threshold) || !FlightTelemetry.Finite(runway.Forward) || runway.Forward.sqrMagnitude < 0.5f || !FlightTelemetry.Finite(runway.Size.x) || !FlightTelemetry.Finite(runway.Size.y) || runway.Size.x <= 0f || runway.Size.y <= 0f)
		{
			return false;
		}
		reading = new RunwayInstrumentGuidance(runway, position, velocity);
		return true;
	}

	internal bool CanCapture(ArrivalLeg leg)
	{
		if (TrackValid && Mathf.Abs(TrackError) <= 20f && leg.InsideCorridor)
		{
			return Mathf.Abs(leg.Vertical) <= Mathf.Max(7f, leg.Height * 0.75f);
		}
		return false;
	}

	internal ArrivalLeg Centerline()
	{
		return new ArrivalLeg
		{
			Lateral = Across,
			Width = Width,
			Fraction = Mathf.Clamp01(Along / Length)
		};
	}

	internal string CenterlineInstruction()
	{
		if (!(Mathf.Abs(Across) < 2f))
		{
			if (!(Across > 0f))
			{
				return "Steer right";
			}
			return "Steer left";
		}
		return "On centerline";
	}
}
