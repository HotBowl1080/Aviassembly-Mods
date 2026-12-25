using System;
using System.Collections;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class RunwaySurfaceFinish : MonoBehaviour
{
	private Airport airport;

	private Renderer[] pavement;

	private TireSurface tire;

	private Material original;

	private Material finish;

	private Texture2D map;

	private Vector2 size;

	private bool town;

	private float nextCheck;

	private RunwayGrade? requested;

	private RunwayGrade? applied;

	internal static void Install(Airport airport, Renderer lane, Renderer distant, TireSurface tire, Vector2 dimensions, bool town)
	{
		if (airport != null && (bool)lane && (bool)tire)
		{
			RunwaySurfaceFinish runwaySurfaceFinish = lane.gameObject.AddComponent<RunwaySurfaceFinish>();
			runwaySurfaceFinish.airport = airport;
			runwaySurfaceFinish.pavement = ((!distant) ? new Renderer[1] { lane } : new Renderer[2] { lane, distant });
			runwaySurfaceFinish.original = lane.sharedMaterial;
			runwaySurfaceFinish.tire = tire;
			tire.SetRunwayLane(airport, town ? dimensions : Vector2.zero);
			runwaySurfaceFinish.size = dimensions;
			runwaySurfaceFinish.town = town;
			runwaySurfaceFinish.Refresh();
		}
	}

	private void Update()
	{
		if (!(Time.unscaledTime < nextCheck))
		{
			nextCheck = Time.unscaledTime + 0.35f;
			Refresh();
		}
	}

	private void Refresh()
	{
		if (airport == null || !tire)
		{
			return;
		}
		RunwayGrade runwayGrade = RunwayUpgrades.Stage(airport);
		if (requested != runwayGrade)
		{
			requested = runwayGrade;
			StopAllCoroutines();
			if (runwayGrade == RunwayGrade.Dirt)
			{
				Commit(original, null, runwayGrade);
			}
			else
			{
				StartCoroutine(Bake(runwayGrade));
			}
		}
	}

	private IEnumerator Bake(RunwayGrade grade)
	{
		Vector2 span = size + (town ? new Vector2(8f, 8f) : Vector2.zero);
		int width = Mathf.Clamp(Mathf.CeilToInt(span.x * 6f), 64, 256);
		int height = Mathf.Clamp(Mathf.CeilToInt(span.y * 5f), 128, 1536);
		Color32[] pixels = new Color32[width * height];
		for (int row = 0; row < height; row++)
		{
			float z = (((float)row + 0.5f) / (float)height - 0.5f) * span.y;
			for (int i = 0; i < width; i++)
			{
				float x = (((float)i + 0.5f) / (float)width - 0.5f) * span.x;
				pixels[row * width + i] = Appearance(grade, x, z);
			}
			if (row % 96 == 95)
			{
				yield return null;
			}
		}
		Texture2D texture2D = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true)
		{
			name = grade.ToString() + " runway course",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 8
		};
		texture2D.SetPixels32(pixels);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		Material material = new Material(original)
		{
			name = grade.ToString() + " runway",
			mainTexture = texture2D
		};
		if (!town && (grade == RunwayGrade.Concrete || grade == RunwayGrade.Asphalt))
		{
			material.renderQueue = original.renderQueue + 2;
		}
		Commit(material, texture2D, grade);
	}

	private Color Appearance(RunwayGrade grade, float x, float z)
	{
		float num = Mathf.Min(size.x * 0.5f - Mathf.Abs(x), size.y * 0.5f - Mathf.Abs(z));
		float num2 = Mathf.PerlinNoise(x * 0.19f + 17f, z * 0.101f);
		float num3 = Mathf.PerlinNoise(x * 2.17f, z * 2.29f) - 0.5f;
		float num4 = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(x - 0.25f * Mathf.Sin(z * 0.07f)) - 2.1f) / 1.05f);
		float num5 = 0.25f + num2 * 0.7f;
		Color b;
		switch (grade)
		{
		case RunwayGrade.Grass:
		{
			float num10 = 0.5f + 0.5f * Mathf.Cos(x * MathF.PI / 2.9f);
			b = Color.Lerp(new Color(0.412f, 0.457f, 0.293f), new Color(0.475f, 0.498f, 0.337f), 0.45f * num10 + 0.55f * num2);
			Color b2 = new Color(0.498f, 0.425f, 0.315f);
			b = Color.Lerp(b, b2, num4 * (0.23f + 0.3f * Mathf.PerlinNoise(z * 0.12f, 9f)));
			num5 += 0.45f * num2;
			break;
		}
		case RunwayGrade.Concrete:
		{
			float num7 = (x + size.x * 0.5f) / 5.1f;
			float num8 = (z + size.y * 0.5f) / 7.4f;
			b = Color.Lerp(t: Mathf.PerlinNoise(Mathf.Floor(num7) * 3.71f + 11f, Mathf.Floor(num8) * 3.39f), a: new Color(0.509f, 0.501f, 0.465f), b: new Color(0.593f, 0.581f, 0.533f));
			float num9 = Mathf.Min(Mathf.Abs(num7 - Mathf.Round(num7)) * 5.1f, Mathf.Abs(num8 - Mathf.Round(num8)) * 7.4f);
			b *= 0.82f + 0.18f * Mathf.SmoothStep(0f, 1f, num9 / 0.21f);
			b *= 1f - 0.035f * num4 * (0.55f + 0.45f * num2);
			break;
		}
		default:
		{
			float num6 = 0.5f + 0.5f * Mathf.Cos(x * MathF.PI / 3.8f);
			b = Color.Lerp(new Color(0.205f, 0.209f, 0.212f), new Color(0.246f, 0.248f, 0.244f), 0.34f * num6 + 0.66f * num2);
			b *= 1f - 0.035f * num4;
			break;
		}
		}
		b.r += num3 * 0.042f;
		b.g += num3 * 0.042f;
		b.b += num3 * 0.037f;
		b.a = 1f;
		float t = Mathf.SmoothStep(0f, 1f, (num + 0.12f) / num5);
		return Color.Lerp((town && num < num5) ? TownAirfieldWorks.DirtAppearance(x, z, size, airport.id == "Village3DefaultContinentType") : new Color(0.478f, 0.456f, 0.319f, Mathf.SmoothStep(0f, 1f, (num + 0.04f) / 0.9f)), b, t);
	}

	private void Commit(Material material, Texture2D texture, RunwayGrade grade)
	{
		applied = grade;
		Renderer[] array = pavement;
		foreach (Renderer renderer in array)
		{
			if ((bool)renderer)
			{
				renderer.sharedMaterial = material;
			}
		}
		tire.SetGrade(grade switch
		{
			RunwayGrade.Concrete => SurfaceKind.Concrete, 
			RunwayGrade.Grass => SurfaceKind.Grass, 
			RunwayGrade.Dirt => SurfaceKind.Dirt, 
			_ => SurfaceKind.Asphalt, 
		});
		if ((bool)finish)
		{
			UnityEngine.Object.Destroy(finish);
		}
		if ((bool)map)
		{
			UnityEngine.Object.Destroy(map);
		}
		finish = ((material == original) ? null : material);
		map = texture;
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		requested = applied;
	}

	private void OnDestroy()
	{
		if (pavement != null)
		{
			Renderer[] array = pavement;
			foreach (Renderer renderer in array)
			{
				if ((bool)renderer && (bool)finish && renderer.sharedMaterial == finish)
				{
					renderer.sharedMaterial = original;
				}
			}
		}
		if ((bool)finish)
		{
			UnityEngine.Object.Destroy(finish);
		}
		if ((bool)map)
		{
			UnityEngine.Object.Destroy(map);
		}
	}
}
