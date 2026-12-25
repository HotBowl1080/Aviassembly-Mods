using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal readonly struct PavementFault
{
	internal const int Points = 10;

	private const float DrawClearance = 0.018f;

	private static readonly float[] Across = new float[10] { -1f, -0.74f, -0.46f, -0.24f, -0.1f, 0.025f, 0.16f, 0.37f, 0.7f, 1f };

	private static readonly float[] Course = new float[10] { 0f, 0.2f, 0.76f, 1f, 0.07f, 0f, 0.09f, 0.29f, 0.18f, 0f };

	private readonly float width;

	private readonly float length;

	private readonly float center;

	private readonly float halfRunway;

	private readonly float lean;

	private readonly float lift;

	private readonly int seed;

	internal int ContactSpans => Mathf.CeilToInt(length / 1.05f);

	internal PavementFault(float width, float length, float center, float halfRunway, float lean, float lift, int seed)
	{
		this.width = width;
		this.length = length;
		this.center = center;
		this.halfRunway = halfRunway;
		this.lean = lean;
		this.lift = lift;
		this.seed = seed;
	}

	internal int Spans(bool distant)
	{
		return Mathf.CeilToInt(length / (distant ? 2.4f : 0.59f));
	}

	internal float Section(float t, Vector3[] row, bool contact)
	{
		float z = (t - 0.5f) * length;
		float num = t * 7.1f + (float)seed * 0.77f;
		float num2 = Mathf.PerlinNoise(num, 17.4f + (float)seed);
		float num3 = Mathf.PerlinNoise(num * 4.19f, 40.8f + (float)seed * 0.7f);
		float num4 = Mathf.PerlinNoise(num * 1.7f, 31.9f + (float)seed);
		float value = Mathf.PerlinNoise(t * 5.9f + (float)seed * 0.91f, 63.1f);
		float num5 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.39f, 0.67f, value));
		float num6 = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) * 7f);
		float num7 = Mathf.Lerp(0.11f, 1f, num6);
		float num8 = width * (0.62f * (t - 0.5f) * lean + 0.21f * (num2 - 0.5f)) + (num3 - 0.5f) * 0.26f;
		float num9 = width * (0.205f + 0.11f * num2 + 0.13f * num5) * num7;
		float num10 = Mathf.Sign(lean);
		float num11 = halfRunway - 2.4f;
		for (int i = 0; i < 10; i++)
		{
			float num12 = Across[i] * num10;
			float num13 = ((i >= 5 && i <= 8) ? (0.04f + 0.22f * num5) : 0f);
			float num14 = (num3 - 0.5f) * Mathf.Sin((float)i * 1.9f + num) * 0.12f;
			float num15 = num8 + num9 * (num12 + num10 * (num13 + num14));
			num15 = ((center < 0f) ? (Mathf.Clamp(num15 + center, 0f - num11, -0.64f) - center) : (Mathf.Clamp(num15 + center, 0.64f, num11) - center));
			float num16 = Mathf.Abs(num15 + center);
			float value2 = Mathf.Min(num16 - 0.64f, num11 - num16);
			float num17 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.68f, value2));
			float num18 = lift * num6 * num17 * (0.66f + num4 * 0.52f) * Course[i];
			if (contact)
			{
				if (i == 4)
				{
					num18 += lift * num6 * num17 * 0.145f;
				}
				num18 -= 0.005f;
			}
			else
			{
				num18 += 0.018f;
			}
			row[i] = new Vector3(num15, num18, z);
		}
		return num6 * (0.45f * num2 + 0.14f * num3 + 0.41f * num5);
	}
}
