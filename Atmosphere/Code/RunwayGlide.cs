using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class RunwayGlide
{
	internal const float Grade = 0.05240778f;

	internal const float SteepGrade = 0.079f;

	internal static bool Steep(Vector3 from, Vector3 to)
	{
		Vector3 vector = from - to;
		float y = vector.y;
		vector.y = 0f;
		return y > 0.079f * vector.magnitude;
	}

	internal static float Aim(float length)
	{
		return Mathf.Min(260f, length * 0.25f);
	}

	internal static float Height(float aim, float along)
	{
		return 0.77f + (aim - along) * 0.05240778f;
	}

	internal static bool ShortLandingRisk(ArrivalEnd end, ArrivalGate finalGate, Vector3 position, Vector3 velocity, out float targetRate)
	{
		targetRate = 0f;
		Vector3 lhs = position - end.Threshold;
		float num = 0f - Vector3.Dot(lhs, end.Forward);
		float num2 = Vector3.Dot(velocity, end.Forward);
		float num3 = 0f - velocity.y;
		if (num <= 0f || num2 <= 4f || num3 <= 0f || Mathf.Abs(Vector3.Dot(lhs, end.Right)) > end.Size.x * 0.5f || Mathf.Abs(Vector3.Dot(velocity, end.Right)) > num2 * 0.36f)
		{
			return false;
		}
		float num4 = num / num2;
		if (num4 > 4.5f)
		{
			return false;
		}
		float num5 = Vector3.Dot(finalGate.Point - position, end.Forward) / num2;
		float num6 = Mathf.Min(num4, Mathf.Max(1.2f, num5 + 0.4f));
		float num7 = num2 * 0.05240778f * (num4 - num6);
		float num8 = Height(Aim(end.Size.y), 0f);
		if (lhs.y - num3 * num6 - num7 >= num8 - 0.8f)
		{
			return false;
		}
		targetRate = Mathf.Min(2f, (num8 + num7 - lhs.y) / Mathf.Max(0.25f, num6));
		return true;
	}

	internal static int WhiteLights(float height, float distance)
	{
		if (distance <= 0f)
		{
			return -1;
		}
		float num = Mathf.Atan2(height - 0.77f, distance) * 57.29578f;
		int num2 = 0;
		for (int i = 0; i < 4; i++)
		{
			if (num >= 2.5f + (float)i / 3f)
			{
				num2++;
			}
		}
		return num2;
	}
}
