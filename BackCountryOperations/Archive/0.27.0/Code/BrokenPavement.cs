using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal struct BrokenPavement
{
	private readonly float width;

	private readonly float length;

	private readonly float centerX;

	private readonly float halfRunway;

	private readonly int site;

	private readonly float skew;

	internal BrokenPavement(float width, float length, float centerX, float halfRunway, int seed)
	{
		this.width = width;
		this.length = length;
		this.centerX = centerX;
		this.halfRunway = halfRunway;
		site = seed;
		skew = ((seed % 2 == 0) ? 1f : (-1f)) * (0.32f + 0.08f * (float)seed);
	}

	internal float Height(Vector3 p)
	{
		float value = Mathf.Min(Mathf.Abs(centerX + p.x) - 0.8f, halfRunway - Mathf.Abs(centerX + p.x) - 2f);
		float num = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 1.2f, value));
		float num2 = p.z - skew * p.x;
		float num3 = 0.13f * Lip((num2 + length * 0.16f) / 0.96f) + 0.085f * Lip((num2 - length * 0.2f) / 0.74f);
		if (site == 3)
		{
			float num4 = (p.z - length * 0.12f) / (length * 0.24f);
			float num5 = (p.x - width * 0.025f - p.z * 0.038f) / (width * 0.34f);
			float angle = Mathf.Atan2(num4, num5);
			float num6 = Mathf.Sqrt(num5 * num5 + num4 * num4) / BasinExtent(angle);
			num3 += 0.12f * Lip((num6 - 1f) / 0.4f) * BasinRim(angle);
		}
		return num * num3;
	}

	private static float BasinExtent(float angle)
	{
		return 0.94f + 0.1f * Mathf.Sin(2f * angle + 0.3f) + 0.09f * Mathf.Cos(3f * angle - 0.85f) + 0.065f * Mathf.Sin(5f * angle + 0.3f);
	}

	internal static float BasinRim(float angle)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.68f, 0.65f, Mathf.Cos(angle * 2f - 1.15f)));
	}

	internal Vector3 BasinPoint(float angle, float radius)
	{
		radius *= BasinExtent(angle);
		float num = length * (0.12f + 0.24f * radius * Mathf.Sin(angle));
		return new Vector3(width * (0.025f + 0.34f * radius * Mathf.Cos(angle)) + num * 0.038f, 0f, num);
	}

	internal float CourseZ(float x, bool primary)
	{
		return skew * x + length * (primary ? (-0.16f) : 0.2f);
	}

	private static float Lip(float offset)
	{
		float num = Mathf.Clamp01(1f - Mathf.Abs(offset));
		return num * num * (3f - 2f * num);
	}
}
