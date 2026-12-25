using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class PavementWear
{
	private readonly List<Vector3> vertices = new List<Vector3>();

	private readonly List<int>[] faces = new List<int>[4]
	{
		new List<int>(),
		new List<int>(),
		new List<int>(),
		new List<int>()
	};

	private Func<Vector3, Vector2> soilUv;

	private void Triangle(Vector3 a, Vector3 b, Vector3 c, int tone)
	{
		if (Vector3.Cross(b - a, c - a).y < 0f)
		{
			Vector3 vector = b;
			b = c;
			c = vector;
		}
		int count = vertices.Count;
		vertices.Add(a);
		vertices.Add(b);
		vertices.Add(c);
		faces[tone].Add(count);
		faces[tone].Add(count + 1);
		faces[tone].Add(count + 2);
	}

	private void Band(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tone)
	{
		Triangle(a, b, c, tone);
		Triangle(a, c, d, tone);
	}

	internal void Failure(Vector3 center, float width, float length, int seed, bool distant = false)
	{
		int num = Mathf.Clamp(Mathf.CeilToInt(width / 0.32f), 6, 22);
		int num2 = Mathf.Clamp(Mathf.CeilToInt(length / 0.45f), 8, 36);
		Vector3[] array = new Vector3[(num + 1) * (num2 + 1)];
		float[] array2 = new float[array.Length];
		for (int i = 0; i <= num2; i++)
		{
			for (int j = 0; j <= num; j++)
			{
				float num3 = 0.38f * (Mathf.PerlinNoise((float)j * 1.71f + (float)seed + 2f, (float)i * 0.93f + 3f) - 0.5f);
				float num4 = 0.38f * (Mathf.PerlinNoise((float)j * 0.83f + 19f, (float)i * 1.41f + (float)seed) - 0.5f);
				float num5 = ((float)j + ((j == 0 || j == num) ? 0f : num3)) / (float)num - 0.5f;
				float num6 = ((float)i + ((i == 0 || i == num2) ? 0f : num4)) / (float)num2 - 0.5f;
				int num7 = i * (num + 1) + j;
				float num8 = 0.085f * Mathf.Sin(num6 * 8f + (float)seed * 1.68f) + num6 * 0.12f;
				float num9 = Mathf.Abs(num5 - num8);
				float num10 = 0.78f - 2.38f * num9 - 1.05f * Mathf.Pow(Mathf.Abs(num6) * 2f, 2.5f);
				float num11 = Mathf.PerlinNoise(num5 * 5.5f + (float)seed * 7f + 13f, num6 * 8f + 31f);
				float num12 = Mathf.PerlinNoise((float)j * 0.61f + (float)seed + 4f, (float)i * 0.67f + 11f);
				float magnitude = new Vector2((num5 - num8 - 0.055f) / 0.18f, (num6 - 0.045f) / 0.12f).magnitude;
				float num13 = Mathf.Clamp01(1f - magnitude) * 0.9f;
				array2[num7] = num10 + (num11 - 0.52f) * 1.65f + (num12 - 0.5f) * 0.45f - num13 - 0.25f;
				if (j == 0 || i == 0 || j == num || i == num2)
				{
					array2[num7] = Mathf.Min(-0.06f, array2[num7]);
				}
				array[num7] = center + new Vector3(num5 * width, 0.007f + num12 * 0.006f, num6 * length);
			}
		}
		Vector3[] clipped = new Vector3[4];
		for (int k = 1; k <= num2; k++)
		{
			for (int l = 1; l <= num; l++)
			{
				int num14 = k * (num + 1) + l;
				int a = num14 - num - 2;
				int b = num14 - 1;
				int c = num14 - num - 1;
				ClipRavel(array, array2, a, b, num14, seed, distant, clipped);
				ClipRavel(array, array2, a, num14, c, seed, distant, clipped);
			}
		}
	}

	private void ClipRavel(Vector3[] grid, float[] field, int a, int b, int c, int seed, bool distant, Vector3[] clipped)
	{
		int num = 0;
		int num2 = c;
		for (int i = 0; i < 3; i++)
		{
			int num3 = i switch
			{
				1 => b, 
				0 => a, 
				_ => c, 
			};
			if (field[num3] > 0f != field[num2] > 0f)
			{
				float t = field[num2] / (field[num2] - field[num3]);
				Vector3 vector = Vector3.Lerp(grid[num2], grid[num3], t);
				vector.y -= 0.0035f;
				clipped[num++] = vector;
			}
			if (field[num3] > 0f)
			{
				clipped[num++] = grid[num3];
			}
			num2 = num3;
		}
		if (num < 3)
		{
			return;
		}
		Vector3 zero = Vector3.zero;
		for (int j = 0; j < num; j++)
		{
			zero += clipped[j];
		}
		zero /= (float)num;
		float num4 = Mathf.PerlinNoise(zero.x * 2.1f + (float)seed + 7f, zero.z * 1.23f + 11f);
		int tone = ((!distant) ? ((!(num4 > 0.64f)) ? 2 : 0) : 0);
		Triangle(clipped[0], clipped[1], clipped[2], tone);
		if (num == 4)
		{
			Triangle(clipped[0], clipped[2], clipped[3], tone);
		}
		if (!distant && !(num4 < 0.42f))
		{
			int num5 = ((num4 > 0.61f) ? 5 : 2);
			for (int k = 0; k < num5; k++)
			{
				float num6 = Mathf.Repeat((float)(a * 31 + b * 13 + c * 11 + k * 37 + seed) * 0.618034f, 1f);
				Vector3 vector2 = Vector3.Lerp(zero, clipped[k % num], 0.12f + 0.55f * num6);
				Vector3 vector3 = Vector3.Lerp(clipped[(k + 1) % num], clipped[(k + 2) % num], num6) - vector2;
				Vector3 vector4 = Vector3.Cross(vector3, Vector3.up);
				float num7 = 0.17f + 0.16f * num6;
				Vector3 a2 = vector2 + vector3 * num7;
				Vector3 vector5 = vector2 + vector4 * num7 * 0.62f;
				Vector3 b2 = vector2 - vector3 * num7 * 0.7f;
				Vector3 c2 = vector2 + Vector3.up * (0.005f + num6 * 0.011f) - vector4 * num7 * 0.35f;
				Triangle(a2, vector5, c2, 0);
				Triangle(vector5, b2, c2, (num4 > 0.7f) ? 1 : 2);
			}
		}
	}

	internal void Fracture(Vector3 center, float width, params Vector2[] path)
	{
		List<Vector2> list = new List<Vector2> { path[0] };
		for (int i = 1; i < path.Length; i++)
		{
			Vector2 vector = path[i - 1];
			Vector2 vector2 = path[i];
			Vector2 vector3 = vector2 - vector;
			Vector2 normalized = new Vector2(0f - vector3.y, vector3.x).normalized;
			int num = Mathf.Max(1, Mathf.CeilToInt(vector3.magnitude / 0.54f));
			for (int j = 1; j <= num; j++)
			{
				float num2 = (float)j / (float)num;
				Vector2 vector4 = Vector2.Lerp(vector, vector2, num2);
				float num3 = Mathf.PerlinNoise(vector4.x * 1.18f + 7f, vector4.y * 1.72f + 19f) - 0.5f;
				list.Add(vector4 + normalized * (Mathf.Sin(num2 * MathF.PI) * num3 * width * 2.1f));
			}
		}
		Vector3[] array = new Vector3[4];
		Vector3[] array2 = new Vector3[4];
		for (int k = 0; k < list.Count; k++)
		{
			Vector2 normalized2 = (list[Mathf.Min(k + 1, list.Count - 1)] - list[Mathf.Max(0, k - 1)]).normalized;
			Vector3 vector5 = new Vector3(0f - normalized2.y, 0f, normalized2.x);
			Vector2 vector6 = list[k];
			Vector3 vector7 = center + new Vector3(vector6.x, 0f, vector6.y);
			float num4 = Mathf.PerlinNoise(vector6.x * 1.7f + 6f, vector6.y * 0.88f + 8f);
			float num5 = width * (0.42f + 0.79f * num4) * Mathf.Lerp(1f, 0.045f, (float)k / ((float)list.Count - 1f));
			array2[0] = vector7 - vector5 * num5 + Vector3.up * (0.008f + num4 * 0.015f);
			array2[1] = vector7 - vector5 * num5 * 0.29f + Vector3.up * 0.004f;
			array2[2] = vector7 + vector5 * num5 * 0.19f + Vector3.up * 0.004f;
			array2[3] = vector7 + vector5 * num5 * 0.83f + Vector3.up * (0.007f + (1f - num4) * 0.01f);
			if (k > 0)
			{
				for (int l = 0; l < 3; l++)
				{
					Band(array[l], array[l + 1], array2[l + 1], array2[l], (l == 1) ? 1 : ((!(num4 > 0.62f)) ? 2 : 0));
				}
			}
			Vector3[] array3 = array;
			array = array2;
			array2 = array3;
		}
	}

	internal void Rupture(Vector2[] path, float halfWidth, int seed, bool distant)
	{
		Vector3[] array = new Vector3[5];
		Vector3[] array2 = new Vector3[5];
		for (int i = 1; i < path.Length; i++)
		{
			Vector2 vector = path[i] - path[i - 1];
			int num = Mathf.Max(1, Mathf.CeilToInt(vector.magnitude / (distant ? 1.3f : 0.42f)));
			for (int j = ((i != 1) ? 1 : 0); j <= num; j++)
			{
				float num2 = (float)j / (float)num;
				Vector2 vector2 = Vector2.Lerp(path[i - 1], path[i], num2);
				Vector2 normalized = vector.normalized;
				if (j == num && i + 1 < path.Length)
				{
					normalized = (normalized + (path[i + 1] - path[i]).normalized).normalized;
				}
				Vector3 vector3 = new Vector3(0f - normalized.y, 0f, normalized.x);
				float num3 = Mathf.PerlinNoise(vector2.x * 1.8f + (float)seed + 11f, vector2.y * 1.35f + 24f);
				float num4 = ((float)(i - 1) + num2) / (float)(path.Length - 1);
				float num5 = Mathf.Clamp01((1f - num4) * 5f) * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(num4 * 5f));
				float num6 = halfWidth * (0.66f + 0.66f * num3) * (0.09f + 0.91f * num5);
				Vector3 vector4 = new Vector3(vector2.x, 0.014f, vector2.y) + vector3 * ((num3 - 0.5f) * num6 * 0.32f);
				float num7 = Mathf.PerlinNoise(vector2.y * 2.9f + 18f, vector2.x * 3.1f + (float)seed);
				array2[0] = vector4 - vector3 * num6 * (0.91f + 1.05f * num7) - Vector3.up * 0.008f;
				array2[1] = vector4 - vector3 * num6 * 0.52f + Vector3.up * (0.009f + 0.005f * num3);
				array2[2] = vector4 - vector3 * num6 * 0.19f;
				array2[3] = vector4 + vector3 * num6 * 0.22f;
				array2[4] = vector4 + vector3 * num6 * (0.47f + 0.16f * num3) + Vector3.up * 0.008f;
				if (i > 1 || j > 0)
				{
					for (int k = 0; k < 4; k++)
					{
						Band(array[k], array[k + 1], array2[k + 1], array2[k], (!distant) ? ((k == 2) ? 1 : ((k != 0 || !(num3 > 0.45f)) ? 2 : 0)) : 0);
					}
					if (!distant && num7 > 0.39f)
					{
						Vector3 vector5 = Vector3.Lerp(array[0], array2[0], num7);
						Vector3 vector6 = vector5 - vector3 * num6 * (0.12f + 0.46f * num7);
						vector6.y = 0.006f;
						Triangle(Vector3.Lerp(array[0], vector5, 0.28f), vector6, array2[0], 2);
						Vector3 vector7 = vector6 - vector3 * 0.085f;
						Triangle(vector7, vector7 + vector3 * 0.057f + Vector3.up * 0.005f, vector7 + new Vector3(normalized.x, 0f, normalized.y) * 0.095f, 0);
					}
				}
				Vector3[] array3 = array;
				array = array2;
				array2 = array3;
			}
		}
	}

	internal void SawCut(float width, float length, int site, float shoulder, bool sealedEdges = true)
	{
		float num = width * 0.5f;
		float num2 = length * 0.5f;
		float num3 = ((site % 2 == 0) ? 0.44f : 0.64f);
		List<Vector2> list = new List<Vector2>
		{
			new Vector2(0f - num, (0f - num2) * 0.91f),
			new Vector2(num * 0.68f, (0f - num2) * 0.91f),
			new Vector2(num * 0.68f, (0f - num2) * 0.27f),
			new Vector2(num, (0f - num2) * 0.27f),
			new Vector2(num, num2),
			new Vector2((0f - num) * num3, num2),
			new Vector2((0f - num) * num3, num2 * 0.51f),
			new Vector2(0f - num, num2 * 0.51f)
		};
		Panel(0f - num, num * 0.68f, (0f - num2) * 0.91f, (0f - num2) * 0.27f, 0);
		Panel(0f - num, num, (0f - num2) * 0.27f, num2 * 0.51f, 0);
		Panel((0f - num) * num3, num, num2 * 0.51f, num2, 0);
		if (shoulder < 0f - num)
		{
			list.Add(new Vector2(0f - num, num2 * 0.22f));
			list.Add(new Vector2(shoulder, num2 * 0.22f));
			list.Add(new Vector2(shoulder, (0f - num2) * 0.73f));
			list.Add(new Vector2(0f - num, (0f - num2) * 0.73f));
			Panel(shoulder, 0f - num, (0f - num2) * 0.73f, num2 * 0.22f, 0);
		}
		if (!sealedEdges)
		{
			return;
		}
		for (int i = 0; i < list.Count; i++)
		{
			Vector2 vector = list[i];
			Vector2 vector2 = list[(i + 1) % list.Count] - vector;
			Vector2 normalized = new Vector2(0f - vector2.y, vector2.x).normalized;
			int num4 = Mathf.Max(1, Mathf.CeilToInt(vector2.magnitude / 0.72f));
			for (int j = 0; j < num4; j++)
			{
				Vector2 vector3 = vector + vector2 * ((float)j / (float)num4);
				Vector2 vector4 = vector + vector2 * (((float)j + 1f) / (float)num4);
				float num5 = 0.041f + 0.065f * Mathf.PerlinNoise(vector3.x * 2.7f + (float)site, vector3.y * 1.9f);
				float num6 = 0.041f + 0.065f * Mathf.PerlinNoise(vector4.x * 2.7f + (float)site, vector4.y * 1.9f);
				Band(OnSurface(vector3 - normalized * num5, 0.01f), OnSurface(vector4 - normalized * num6, 0.01f), OnSurface(vector4 + normalized * num6 * 0.51f, 0.012f), OnSurface(vector3 + normalized * num5 * 0.51f, 0.012f), 1);
			}
		}
	}

	private static Vector3 OnSurface(Vector2 point, float height)
	{
		return new Vector3(point.x, height, point.y);
	}

	private void Panel(float left, float right, float start, float end, int tone)
	{
		Band(new Vector3(left, 0.008f, start), new Vector3(left, 0.008f, end), new Vector3(right, 0.008f, end), new Vector3(right, 0.008f, start), tone);
	}

	internal void BuckledSlabs(float width, float length, int site, bool distant)
	{
		for (int i = 0; i < 3; i++)
		{
			float num = i switch
			{
				1 => 0.045f, 
				0 => -0.14f, 
				_ => 0.07f, 
			};
			float num2 = i switch
			{
				1 => -0.086f, 
				0 => -0.22f, 
				_ => 0.16f, 
			};
			if (site == 2)
			{
				num += (float)(i - 1) * 0.065f;
			}
			float num3 = i switch
			{
				1 => -0.1f, 
				0 => 0.16f, 
				_ => 0.18f, 
			};
			float num4 = i switch
			{
				1 => 0.137f, 
				0 => 0.116f, 
				_ => 0.061f, 
			};
			if (site == 1)
			{
				num3 *= -0.57f;
			}
			if (site == 2 && i == 2)
			{
				num3 = -0.135f;
				num4 = 0.105f;
			}
			Vector3 normalized = new Vector3(num3 * width, 0f, num4 * length).normalized;
			Vector3 vector = new Vector3(0f - normalized.z, 0f, normalized.x) * ((i == 1) ? (-1f) : 1f);
			Vector3[] array = new Vector3[5];
			Vector3[] array2 = new Vector3[5];
			int num5 = (distant ? 7 : 15);
			for (int j = 0; j <= num5; j++)
			{
				float num6 = (float)j / (float)num5;
				float num7 = num6 * 2f - 1f;
				float num8 = Mathf.PerlinNoise(num6 * 8.4f + (float)i * 3.7f, (float)site * 9.1f + 2.3f);
				float num9 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.66f, num8 + 0.19f * Mathf.Sin(num6 * 6f + (float)i)));
				float num10 = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(num6 * MathF.PI)), (i == 2) ? 0.75f : 0.45f);
				float num11 = (Mathf.Abs(num7 - 0.24f) - 0.5f) * 0.95f + (num8 - 0.5f) * 0.71f;
				Vector3 vector2 = new Vector3((num + num3 * num7) * width, 0f, (num2 + num4 * num7) * length) + vector * num11;
				float num12 = width * i switch
				{
					1 => 0.2f, 
					0 => 0.33f, 
					_ => 0.25f, 
				} * num10;
				float num13 = width * (0.055f + 0.14f * num9) * num10;
				array2[0] = vector2 - vector * num12 + Vector3.up * 0.009f;
				array2[1] = vector2 - vector * num12 * 0.27f + Vector3.up * (0.025f + 0.025f * num10);
				array2[2] = vector2 + Vector3.up * (0.014f + num10 * (0.008f + 0.044f * num9));
				array2[3] = vector2 + vector * num13 * 0.3f + Vector3.up * 0.012f;
				array2[4] = vector2 + vector * num13 * (0.89f + 0.35f * num8) + Vector3.up * 0.009f;
				if (j > 0)
				{
					for (int k = 0; k < 4; k++)
					{
						int num14 = ((k < 2) ? 3 : ((k == 2 && num9 > 0.48f) ? 1 : ((!(num9 > 0.64f)) ? 2 : 0)));
						Band(array[k], array2[k], array2[k + 1], array[k + 1], (!distant) ? num14 : 0);
					}
					if (!distant && num9 > 0.56f)
					{
						Vector3 vector3 = Vector3.Lerp(array[3], array2[4], 0.58f);
						Vector3 vector4 = vector3 + vector * 0.09f + Vector3.up * 0.027f;
						Triangle(array[4], vector3, vector4, 0);
						Triangle(vector4, vector3, array2[4], 2);
					}
				}
				Vector3[] array3 = array;
				array = array2;
				array2 = array3;
			}
		}
	}

	internal void RuttedBasin(BrokenPavement course, bool distant)
	{
		int num = (distant ? 18 : 36);
		Vector3 a = course.BasinPoint(0f, 0f) + Vector3.up * 0.018f;
		Vector3[] array = new Vector3[4];
		Vector3[] array2 = new Vector3[4];
		for (int i = 0; i <= num; i++)
		{
			float num2 = (float)(i % num) * MathF.PI * 2f / (float)num;
			float num3 = Mathf.PerlinNoise(11f + Mathf.Cos(num2) * 2.7f, 6f + Mathf.Sin(num2) * 2.4f);
			float num4 = num3 - 0.5f;
			float num5 = BrokenPavement.BasinRim(num2);
			array2[0] = course.BasinPoint(num2, 0.56f + num4 * 0.27f) + Vector3.up * (0.015f + 0.011f * num3);
			array2[1] = course.BasinPoint(num2, 0.88f + num4 * 0.16f) + Vector3.up * 0.03f;
			array2[2] = course.BasinPoint(num2, 1.03f + num4 * 0.17f) + Vector3.up * 0.022f;
			array2[3] = course.BasinPoint(num2, 1.17f + num4 * 0.41f) + Vector3.up * 0.011f;
			if (i > 0)
			{
				Triangle(a, array[0], array2[0], (!distant) ? 2 : 0);
				Band(array[0], array2[0], array2[1], array[1], (!distant) ? ((!(num3 > 0.56f)) ? 2 : 0) : 0);
				Band(array[1], array2[1], array2[2], array[2], (!distant) ? ((num5 > 0.48f && num3 > 0.43f) ? 2 : 3) : 0);
				Band(array[2], array2[2], array2[3], array[3], (!distant) ? ((num5 > 0.57f && num3 < 0.49f) ? 2 : 3) : 0);
			}
			Vector3[] array3 = array;
			array = array2;
			array2 = array3;
		}
	}

	internal void BrokenPlate(BrokenPavement course, float width, bool primary, int seed, bool distant)
	{
		float a = width * (primary ? (-0.37f) : ((seed == 3) ? (-0.24f) : 0.02f));
		float b = width * (primary ? 0.28f : 0.36f);
		int num = (distant ? 6 : 12);
		Vector3[] array = new Vector3[5];
		Vector3[] array2 = new Vector3[5];
		for (int i = 0; i <= num; i++)
		{
			float num2 = (float)i / (float)num;
			float num3 = Mathf.Lerp(a, b, num2);
			float num4 = 0.05f + 0.95f * Mathf.Sqrt(Mathf.Sin(MathF.PI * Mathf.Clamp(num2, 0.001f, 0.999f)));
			float num5 = Mathf.PerlinNoise(num3 * 1.75f + 19f, (float)seed + (primary ? 8f : 5f));
			float num6 = course.CourseZ(num3, primary) + (num5 - 0.5f) * 0.45f;
			float num7 = (primary ? 1f : (-1f));
			array2[0] = new Vector3(num3, 0.026f, num6 + num7 * num4 * (0.85f + 0.5f * num5));
			array2[1] = new Vector3(num3, 0.044f, num6 + num7 * num4 * (0.18f + 0.1f * num5));
			array2[2] = new Vector3(num3, 0.04f, num6 - num7 * num4 * 0.04f);
			array2[3] = new Vector3(num3, 0.01f, num6 - num7 * num4 * (0.19f + 0.26f * num5));
			array2[4] = new Vector3(num3, 0.021f, num6 - num7 * num4 * (0.41f + 0.56f * num5));
			if (i > 0)
			{
				for (int j = 0; j < 4; j++)
				{
					Band(array[j], array[j + 1], array2[j + 1], array2[j], (!distant) ? (j switch
					{
						2 => 1, 
						1 => 2, 
						0 => 3, 
						_ => (!(num5 > 0.48f)) ? 2 : 0, 
					}) : 0);
				}
				if (!distant && num5 > 0.43f)
				{
					Vector3 a2 = Vector3.Lerp(array[3], array2[3], 0.18f);
					Vector3 vector = Vector3.Lerp(array[4], array2[4], 0.8f);
					Vector3 c = Vector3.Lerp(a2, vector, 0.54f) + new Vector3(0.06f, 0.025f, 0.07f);
					Triangle(a2, vector, c, 0);
					Triangle(vector, array[4], c, 2);
				}
			}
			Vector3[] array3 = array;
			array = array2;
			array2 = array3;
		}
	}

	internal void DisplaceCourses(BrokenPavement course)
	{
		for (int i = 0; i < vertices.Count; i++)
		{
			Vector3 vector = vertices[i];
			vector.y += course.Height(vector);
			vertices[i] = vector;
		}
	}

	internal void EarthSlip(float width, float length, int seed, bool filled, bool distant, float crossfall)
	{
		soilUv = (Vector3 p) =>
		{
			float num6 = Mathf.Clamp01(p.z / length + 0.5f);
			Bank(num6, out var bend2, out var span2, out var _);
			return new Vector2(0.5f + (p.x - bend2) / Mathf.Max(0.0001f, span2 * 1.14f), num6);
		};
		int num = (distant ? 12 : 42);
		Vector3[] array = new Vector3[5];
		Vector3[] array2 = new Vector3[5];
		for (int num2 = 0; num2 <= num; num2++)
		{
			float num3 = (float)num2 / (float)num;
			float z = (num3 - 0.5f) * length;
			Bank(num3, out var bend, out var span, out var grain);
			float num4 = span / width;
			if (filled)
			{
				array2[0] = new Vector3(bend - span * 0.57f, 0.009f, z);
				array2[1] = new Vector3(bend - span * 0.45f, 0.014f, z);
				array2[2] = new Vector3(bend - span * 0.05f, 0.018f, z);
				array2[3] = new Vector3(bend + span * 0.4f, 0.014f, z);
				array2[4] = new Vector3(bend + span * 0.54f, 0.009f, z);
			}
			else
			{
				array2[0] = new Vector3(bend - span * 0.46f, 0.008f, z);
				array2[1] = new Vector3(bend - span * 0.23f, 0.016f + num4 * (0.066f + grain * 0.13f), z);
				array2[2] = new Vector3(bend - span * 0.04f, 0.009f, z);
				array2[3] = new Vector3(bend + span * 0.21f, 0.011f, z);
				array2[4] = new Vector3(bend + span * 0.46f, 0.017f + num4 * 0.027f, z);
			}
			if (num2 > 0)
			{
				for (int num5 = 0; num5 < 4; num5++)
				{
					Band(array[num5], array2[num5], array2[num5 + 1], array[num5 + 1], 0);
				}
			}
			Vector3[] array3 = array;
			array = array2;
			array2 = array3;
		}
		void Bank(float t, out float reference2, out float reference3, out float reference)
		{
			reference = Mathf.PerlinNoise((t - 0.5f) * length * 0.49f + 18f, (float)seed * 0.71f + 3f);
			reference2 = width * (0.13f * Mathf.Sin(t * 4.7f + (float)seed) + 0.28f * (t - 0.5f)) + crossfall * (t - 0.5f);
			float num6 = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * MathF.PI)), 0.56f);
			float a = Mathf.Abs(t - (0.29f + 0.027f * (float)seed));
			float b = Mathf.Abs(t - (0.68f + 0.017f * (float)seed));
			float num7 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.018f, 0.107f, Mathf.Min(a, b)));
			reference3 = width * num6 * (0.56f + 0.44f * reference) * (filled ? (0.56f + 0.44f * num7) : (0.25f + 0.75f * num7));
		}
	}

	internal void FollowSurface(Vector2 center, Func<Vector2, float> height)
	{
		if (height != null)
		{
			for (int i = 0; i < vertices.Count; i++)
			{
				Vector3 value = vertices[i];
				value.y += height(center + new Vector2(value.x, value.z));
				vertices[i] = value;
			}
		}
	}

	internal GameObject Build(string name, Transform parent, Material[] palette, List<Mesh> owned)
	{
		Mesh mesh = new Mesh
		{
			name = name
		};
		mesh.SetVertices(vertices);
		List<Vector2> list = new List<Vector2>(vertices.Count);
		foreach (Vector3 vertex in vertices)
		{
			list.Add((soilUv != null) ? soilUv(vertex) : (new Vector2(vertex.x, vertex.z) / 2.7f));
		}
		mesh.SetUVs(0, list);
		mesh.subMeshCount = palette.Length;
		for (int i = 0; i < palette.Length; i++)
		{
			mesh.SetTriangles(faces[i], i);
		}
		mesh.RecalculateNormals();
		mesh.RecalculateTangents();
		owned.Add(mesh);
		GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
		component.sharedMaterials = palette;
		component.shadowCastingMode = ShadowCastingMode.Off;
		return gameObject;
	}
}
