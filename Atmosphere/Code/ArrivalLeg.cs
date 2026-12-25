using UnityEngine;

namespace Aviassembly.Atmosphere;

internal struct ArrivalLeg
{
	internal float Course;

	internal float Fraction;

	internal float Lateral;

	internal float Vertical;

	internal float Width;

	internal float Height;

	internal bool BesideLeg
	{
		get
		{
			if (Fraction >= 0f)
			{
				return Fraction <= 1f;
			}
			return false;
		}
	}

	internal bool InsideCorridor
	{
		get
		{
			if (BesideLeg)
			{
				return Mathf.Abs(Lateral) <= Width * 0.5f;
			}
			return false;
		}
	}

	internal static bool Measure(ArrivalGate start, ArrivalGate finish, Vector3 position, out ArrivalLeg leg)
	{
		leg = default;
		Vector3 vector = finish.Point - start.Point;
		vector.y = 0f;
		float magnitude = vector.magnitude;
		if (magnitude < 1f)
		{
			return false;
		}
		vector /= magnitude;
		Vector3 lhs = position - start.Point;
		float num = Vector3.Dot(lhs, vector) / magnitude;
		leg.Course = HudProjection.Heading(vector);
		leg.Fraction = num;
		leg.Lateral = Vector3.Dot(lhs, Vector3.Cross(Vector3.up, vector));
		leg.Vertical = position.y - Mathf.Lerp(start.Point.y, finish.Point.y, num);
		leg.Width = Mathf.Lerp(start.Width, finish.Width, num);
		leg.Height = Mathf.Lerp(start.Height, finish.Height, num);
		return true;
	}

	internal static ArrivalGate LandingGate(ArrivalEnd end, ArrivalGate last)
	{
		ArrivalGate result;
		if (end.IsRunway)
		{
			Vector3 p = end.Threshold + end.Forward * RunwayGlide.Aim(end.Size.y);
			p.y += 0.77f;
			result = new ArrivalGate(p, Mathf.Min(last.Width, end.Size.x), last.Height);
			result.Normal = end.Forward;
			return result;
		}
		float b = Vector3.Dot(end.Threshold - last.Point, end.Forward);
		Vector3 threshold = end.Threshold;
		threshold.y = last.Point.y - Mathf.Max(0f, b) * 0.08f;
		result = new ArrivalGate(threshold, last.Width, last.Height);
		result.Normal = end.Forward;
		return result;
	}

	internal static bool CanJoinLanding(Vector3 aircraft, Vector3 heading, ArrivalGate aim, ArrivalPath.Surface terrain)
	{
		if (ReturnPath.JoinDirection(aircraft, heading, aim, out var _))
		{
			return ArrivalPath.ClearLandingLine(aircraft, aim, terrain);
		}
		return false;
	}

	internal static string TouchdownIssue(ArrivalEnd end, Vector3 point)
	{
		if (!end.IsRunway)
		{
			return "";
		}
		Vector3 lhs = point - end.Threshold;
		float num = Vector3.Dot(lhs, end.Forward);
		float num2 = Mathf.Abs(Vector3.Dot(lhs, end.Right));
		float num3 = end.Size.x * 0.5f;
		if (num >= 0f && num <= end.Size.y && num2 <= num3)
		{
			return "";
		}
		if (num >= -280f && num <= end.Size.y + 100f && num2 <= num3 + 100f)
		{
			if (!(num < 0f) || !(num2 <= num3))
			{
				return "Off runway";
			}
			return "Touchdown short";
		}
		return "";
	}
}
