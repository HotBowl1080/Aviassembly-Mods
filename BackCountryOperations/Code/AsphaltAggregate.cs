using System;
using System.Collections;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class AsphaltAggregate
{
	internal const float Tile = 2.7f;

	internal static IEnumerator BakeRunwayCourse(Vector2 dimensions, float bayZ, Action<Texture2D> ready)
	{
		Color32[] pixels = new Color32[154929];
		for (int row = 0; row < 1201; row++)
		{
			float num = (float)row / 1200f - 0.5f;
			float num2 = num * dimensions.y;
			float num3 = Mathf.Exp(0f - Mathf.Pow((Mathf.Abs(num) - 0.34f) / 0.077f, 2f));
			float num4 = Mathf.Exp(0f - Mathf.Pow((Mathf.Abs(num) - 0.22f) / 0.14f, 2f));
			float num5 = Mathf.Exp(0f - Mathf.Pow((num2 - bayZ) / 12f, 2f));
			float num6 = 0.53f * Mathf.Sin(num2 * 0.042f) + 0.23f * Mathf.Sin(num2 * 0.089f);
			for (int i = 0; i < 129; i++)
			{
				float num7 = ((float)i / 128f - 0.5f) * dimensions.x;
				float num8 = Mathf.Abs(num7 - num6) - 2.65f;
				float num9 = Mathf.Exp((0f - num8) * num8 / 1.9f) * (num3 + 0.42f * num4);
				float num10 = Mathf.PerlinNoise(num7 * 0.35f + 51f, num2 * 0.16f + 114f);
				float num11 = Mathf.PerlinNoise(num7 * 0.071f + 13f, num2 * 0.044f + 40f);
				float num12 = num9 * (0.09f + 0.085f * num10);
				float num13 = ((num7 > 3f) ? (num5 * Mathf.SmoothStep(0f, 1f, (num7 - 3f) / 9f)) : 0f);
				float num14 = 0.88f + 0.045f * (num11 - 0.5f) + 0.037f * (num10 - 0.5f) - num12 - num13 * 0.06f;
				pixels[row * 129 + i] = new Color(num14, num14 * 0.998f, num14 * 0.991f);
			}
			if ((row + 1) % 56 == 0)
			{
				yield return null;
			}
		}
		Texture2D texture2D = new Texture2D(129, 1201, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Weathered wearing course",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 8
		};
		texture2D.SetPixels32(pixels);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		ready(texture2D);
	}

	internal static void MakeMaps(out Texture2D albedo, out Texture2D normal, bool stripped = false)
	{
		int num = (stripped ? 192 : 128);
		float[] array = new float[num * num];
		Color[] array2 = new Color[num * num];
		Color[] array3 = new Color[num * num];
		System.Random random = new System.Random(stripped ? 193 : 731);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)random.NextDouble() * 0.16f;
			array2[i] = Color.white * (0.86f + array[i] * 0.48f);
			if (stripped)
			{
				array2[i] = new Color(0.69f, 0.68f, 0.66f) * (0.92f + array[i]);
			}
		}
		int num2 = (stripped ? 2900 : 1650);
		for (int j = 0; j < num2; j++)
		{
			float num3 = random.Next(num);
			float num4 = random.Next(num);
			float num5 = 0.55f + (float)random.NextDouble() * 2.15f;
			float num6 = num5 * (0.44f + (float)random.NextDouble() * 0.42f);
			float f = (float)random.NextDouble() * MathF.PI;
			float num7 = Mathf.Cos(f);
			float num8 = Mathf.Sin(f);
			float num9 = 0.75f + 0.25f * (float)random.NextDouble();
			if (stripped)
			{
				num9 = 0.71f + 0.29f * (float)random.NextDouble();
				float num10 = 1.15f + 0.67f * (float)random.NextDouble();
				num5 *= num10;
				num6 *= num10;
			}
			int num11 = (stripped ? Mathf.CeilToInt(num5 * 1.4f) : 3);
			for (int k = -num11; k <= num11; k++)
			{
				for (int l = -num11; l <= num11; l++)
				{
					float f2 = ((float)l * num7 + (float)k * num8) / num5;
					float f3 = ((float)k * num7 - (float)l * num8) / num6;
					float num12 = 1f - Mathf.Abs(f2) * 0.72f - Mathf.Abs(f3);
					if (!(num12 <= 0f))
					{
						int num13 = ((int)num4 + k + num) % num * num + ((int)num3 + l + num) % num;
						array[num13] = Mathf.Max(array[num13], num12 * (stripped ? 1.05f : 0.66f));
						array2[num13] = new Color(num9, num9 * 0.99f, num9 * 0.976f);
					}
				}
			}
		}
		for (int m = 0; m < num; m++)
		{
			for (int n = 0; n < num; n++)
			{
				float num14 = array[m * num + (n + num - 1) % num] - array[m * num + (n + 1) % num];
				float num15 = array[(m + num - 1) % num * num + n] - array[(m + 1) % num * num + n];
				Vector3 normalized = new Vector3(num14 * 0.72f, num15 * 0.72f, 1f).normalized;
				array3[m * num + n] = new Color(0.5f + normalized.x * 0.5f, 0.5f + normalized.y * 0.5f, 0.5f + normalized.z * 0.5f);
				array2[m * num + n].a = 1f;
			}
		}
		albedo = Map(stripped ? "Exposed broken aggregate" : "Asphalt mineral aggregate", num, array2, linear: false);
		normal = Map(stripped ? "Broken stone normals" : "Rolled aggregate normals", num, array3, linear: true);
	}

	internal static Texture2D RepairMix(int seed)
	{
		Color[] array = new Color[16384];
		System.Random random = new System.Random(seed);
		for (int i = 0; i < 128; i++)
		{
			for (int j = 0; j < 128; j++)
			{
				float num = (float)j / 128f * MathF.PI * 2f;
				float f = (float)i / 128f * MathF.PI * 2f;
				float num2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.69f, Mathf.Cos(num + 0.045f * Mathf.Sin(f))));
				float num3 = (float)random.NextDouble();
				float num4 = 0.865f + 0.048f * num2 + 0.098f * num3;
				if (num3 > 0.97f)
				{
					num4 += 0.035f;
				}
				array[i * 128 + j] = new Color(num4, num4 * 0.989f, num4 * 0.98f);
			}
		}
		return Map("Roller-compacted asphalt mix", 128, array, linear: false);
	}

	private static Texture2D Map(string name, int size, Color[] pixels, bool linear)
	{
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear);
		texture2D.name = name;
		texture2D.wrapMode = TextureWrapMode.Repeat;
		texture2D.filterMode = FilterMode.Trilinear;
		texture2D.anisoLevel = 8;
		texture2D.SetPixels(pixels);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		return texture2D;
	}

	internal static void SetFinish(Material material, Texture2D grain, Texture2D normal, float strength)
	{
		material.mainTexture = grain;
		if (material.HasProperty("_BaseMap"))
		{
			material.SetTexture("_BaseMap", grain);
		}
		if (material.HasProperty("_BumpMap"))
		{
			material.SetTexture("_BumpMap", normal);
			material.EnableKeyword("_NORMALMAP");
			if (material.HasProperty("_BumpScale"))
			{
				material.SetFloat("_BumpScale", strength);
			}
		}
		if (material.HasProperty("_Smoothness"))
		{
			material.SetFloat("_Smoothness", 0f);
		}
		if (material.HasProperty("_Glossiness"))
		{
			material.SetFloat("_Glossiness", 0f);
		}
		if (material.HasProperty("_SpecularHighlights"))
		{
			material.SetFloat("_SpecularHighlights", 0f);
		}
		if (material.HasProperty("_GlossyReflections"))
		{
			material.SetFloat("_GlossyReflections", 0f);
		}
		if (material.HasProperty("_EnvironmentReflections"))
		{
			material.SetFloat("_EnvironmentReflections", 0f);
		}
		material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
		material.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
		material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
	}
}
