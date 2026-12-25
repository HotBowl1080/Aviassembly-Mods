using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class StockRunwaySurface : MonoBehaviour
{
	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> Pavement = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("runway");

	private static Texture2D aggregateNormal;

	private static int normalUsers;

	private static int budgetFrame;

	private static int remainingTexels;

	private MeshFilter filter;

	private MeshRenderer pavement;

	private Mesh originalMesh;

	private Mesh visualMesh;

	private Material originalMaterial;

	private Material wearingCourse;

	private Texture2D trafficMap;

	private bool ownsNormal;

	internal static void Apply(RunwayGenerator rw, Airport airport, int seed, Color groundTint)
	{
		if (!rw || !rw.isActiveAndEnabled)
		{
			return;
		}
		GameObject gameObject = Pavement(rw);
		if ((bool)gameObject && gameObject.TryGetComponent<MeshRenderer>(out var component) && component.enabled && gameObject.TryGetComponent<MeshFilter>(out var component2) && (bool)component2.sharedMesh && (bool)component.sharedMaterial)
		{
			if (!rw.TryGetComponent<StockRunwaySurface>(out var component3))
			{
				component3 = rw.gameObject.AddComponent<StockRunwaySurface>();
			}
			if (!(component3.pavement == component) || (!(component3.originalMesh == component2.sharedMesh) && !(component3.visualMesh == component2.sharedMesh)) || (!(component3.originalMaterial == component.sharedMaterial) && !(component3.wearingCourse == component.sharedMaterial)))
			{
				component3.StopAllCoroutines();
				component3.Release();
				component3.filter = component2;
				component3.pavement = component;
				component3.originalMesh = component2.sharedMesh;
				component3.originalMaterial = component.sharedMaterial;
				bool hasService = StockRunwayVerge.TryServicePoint(rw, airport, out var local);
				component3.StartCoroutine(component3.Bake(rw.runwaySize, airport, seed, groundTint, hasService, local));
			}
		}
	}

	private IEnumerator Bake(Vector2 size, Airport airport, int seed, Color tint, bool hasService, Vector2 service)
	{
		if (size.x < 3f || size.y < 10f)
		{
			yield break;
		}
		System.Random random = new System.Random(seed);
		float phase = 31f + (float)random.NextDouble() * 83f;
		float favoredEnd = ((random.Next(2) == 0) ? (-1f) : 1f);
		float use = 0.56f;
		float truckedAggregate = 0.45f;
		float num = 1f;
		if (airport?.data != null)
		{
			if (airport.data.baseAirport || airport.data.initialSpawnAirport)
			{
				use = 1f;
			}
			else if (airport.data.refuelAvailable)
			{
				use = 0.81f;
			}
			else if (airport.cargoType != null && airport.cargoType.Length != 0)
			{
				use = 0.71f;
			}
			string text = airport.data.name;
			if (!(text == "Hospital"))
			{
				if (text == "RadioTower")
				{
					use = 0.49f;
					num = 0.86f;
				}
			}
			else
			{
				use = 0.76f;
				truckedAggregate = 0.16f;
			}
		}
		float touchZ = Mathf.Lerp(0.32f, 0.37f, (float)random.NextDouble());
		float gear = Mathf.Clamp(size.x * (0.077f + 0.022f * use) * num, 0.74f, 3.75f);
		float patchX = ((random.Next(2) == 0) ? (-1f) : 1f) * size.x * (0.14f + 0.14f * (float)random.NextDouble());
		float patchZ = favoredEnd * size.y * (0.19f + 0.11f * (float)random.NextDouble());
		float patchWidth = Mathf.Clamp(size.x * 0.12f, 1.2f, 5f);
		float patchLength = Mathf.Clamp(size.y * 0.032f, 3.2f, 14f);
		float apronZ = Mathf.Clamp(service.y, (0f - size.y) * 0.46f, size.y * 0.46f);
		float turnRadius = Mathf.Clamp(size.x * 0.31f, 2f, 12f);
		float serviceSide = Mathf.Sign(service.x);
		Color dust = new Color(Mathf.Clamp(tint.r - tint.g, -0.15f, 0.15f), Mathf.Clamp(tint.g - tint.b, -0.15f, 0.15f), Mathf.Clamp(tint.b - tint.r, -0.15f, 0.15f));
		int columns = Mathf.Clamp(Mathf.CeilToInt(size.x * 3f), 36, 144);
		int rows = Mathf.Clamp(Mathf.CeilToInt(size.y * 1.55f), 96, 960);
		Color32[] pixels = new Color32[columns * rows];
		for (int r = 0; r < rows; r++)
		{
			if (budgetFrame != Time.frameCount)
			{
				budgetFrame = Time.frameCount;
				remainingTexels = 7200;
			}
			if (remainingTexels < columns)
			{
				yield return null;
				r--;
				continue;
			}
			remainingTexels -= columns;
			float num2 = (float)r / ((float)rows - 1f) - 0.5f;
			float num3 = num2 * size.y;
			float num4 = Bell((Mathf.Abs(num2) - touchZ) / 0.067f);
			float num5 = Bell((Mathf.Abs(num2) - 0.225f) / 0.116f);
			float num6 = (num4 + 0.37f * num5) * use * ((Mathf.Sign(num2) == favoredEnd) ? 1f : 0.72f);
			float num7 = 0.34f * Mathf.Sin(phase + num3 * 0.045f) + 0.2f * Mathf.Sin(num3 * 0.087f + phase * 0.3f);
			for (int i = 0; i < columns; i++)
			{
				float num8 = ((float)i / ((float)columns - 1f) - 0.5f) * size.x;
				float num9 = Mathf.PerlinNoise(num8 * 0.35f + phase, num3 * 0.19f + phase);
				float num10 = Mathf.PerlinNoise(num8 * 0.095f + phase * 0.37f, num3 * 0.047f + phase);
				float num11 = Mathf.Abs(num8 - num7) - gear;
				float num12 = 0.98f + (num10 - 0.5f) * 0.091f + (num9 - 0.5f) * 0.069f;
				num12 -= num6 * Bell(num11 / (0.52f + gear * 0.21f)) * (0.145f + num9 * 0.105f);
				if (hasService)
				{
					float num13 = num8 * serviceSide;
					float num14 = (num3 - apronZ) * favoredEnd;
					if (num13 > 0f && num14 > 0f - turnRadius - 1.7f && num14 < 4.5f)
					{
						float num15 = ((num13 > turnRadius) ? Mathf.Abs(num14) : Mathf.Abs(new Vector2(num13 - turnRadius, Mathf.Max(0f, num14 + turnRadius)).magnitude - turnRadius));
						num12 -= use * 0.085f * Bell(num15 / 1.7f);
					}
				}
				float num16 = num3 - patchZ;
				float num17 = (num8 - patchX) * Mathf.Sign(patchX);
				float value = Mathf.Max(Mathf.Abs(num16) - patchLength * 0.5f, Mathf.Max(0f - num17 - patchWidth * 0.5f, num17 - patchWidth * ((num16 > patchLength * 0.14f) ? 0.23f : 0.5f)));
				float num18 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.18f, 0.12f, value));
				num12 -= num18 * (0.085f + 0.035f * use);
				float num19 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.5f, Mathf.Abs(num8) / size.x)) * (0.025f + num9 * 0.061f) * (0.6f + truckedAggregate);
				pixels[r * columns + i] = new Color(num12 + num19 * (1f + dust.r), num12 + num19 * (0.87f + dust.g), num12 + num19 * (0.65f + dust.b), 1f);
			}
		}
		if ((bool)pavement && (bool)filter && !(filter.sharedMesh != originalMesh) && !(pavement.sharedMaterial != originalMaterial))
		{
			Install(size, columns, rows, pixels);
		}
	}

	private static float Bell(float x)
	{
		return 1f / (1f + x * x * (1f + 0.42f * x * x));
	}

	private void Install(Vector2 size, int columns, int rows, Color32[] pixels)
	{
		Shader shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit");
		if (!shader || !shader.isSupported || !originalMesh.isReadable)
		{
			return;
		}
		visualMesh = UnityEngine.Object.Instantiate(originalMesh);
		visualMesh.name = "Stock runway wearing course";
		Vector3[] vertices = visualMesh.vertices;
		Vector2[] array = new Vector2[vertices.Length];
		for (int i = 0; i < vertices.Length; i++)
		{
			Vector3 vector = transform.InverseTransformPoint(filter.transform.TransformPoint(vertices[i]));
			array[i] = new Vector2(vector.x / size.x + 0.5f, vector.z / size.y + 0.5f);
		}
		trafficMap = new Texture2D(columns, rows, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Runway wheel paths and resurfacing",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 6
		};
		Texture mainTexture = originalMaterial.mainTexture;
		bool flag = (bool)mainTexture && mainTexture != Texture2D.whiteTexture && originalMaterial.HasProperty("_MainTex");
		Color color;
		if (originalMaterial.HasProperty("_BaseColor"))
		{
			color = originalMaterial.GetColor("_BaseColor");
		}
		else
		{
			color = (originalMaterial.HasProperty("_Color") ? originalMaterial.color : Color.gray);
		}
		wearingCourse = new Material(shader)
		{
			name = "Weathered " + originalMaterial.name,
			color = color
		};
		if (flag && wearingCourse.HasProperty("_DetailAlbedoMap"))
		{
			for (int j = 0; j < pixels.Length; j++)
			{
				Color32 color2 = pixels[j];
				pixels[j] = new Color32((byte)(color2.r / 2), (byte)(color2.g / 2), (byte)(color2.b / 2), byte.MaxValue);
			}
			visualMesh.uv2 = array;
			wearingCourse.mainTexture = mainTexture;
			wearingCourse.mainTextureScale = originalMaterial.mainTextureScale;
			wearingCourse.mainTextureOffset = originalMaterial.mainTextureOffset;
			wearingCourse.SetFloat("_UVSec", 1f);
			wearingCourse.SetTexture("_DetailAlbedoMap", trafficMap);
			wearingCourse.EnableKeyword("_DETAIL_MULX2");
		}
		else
		{
			if (flag)
			{
				Release();
				return;
			}
			visualMesh.uv = array;
			visualMesh.RecalculateTangents();
			if (!aggregateNormal)
			{
				AsphaltAggregate.MakeMaps(out var albedo, out aggregateNormal);
				UnityEngine.Object.Destroy(albedo);
			}
			normalUsers++;
			ownsNormal = true;
			AsphaltAggregate.SetFinish(wearingCourse, trafficMap, aggregateNormal, 0.22f);
			if (wearingCourse.HasProperty("_DetailNormalMap"))
			{
				wearingCourse.SetTexture("_BumpMap", null);
				wearingCourse.SetTexture("_DetailNormalMap", aggregateNormal);
				wearingCourse.SetTextureScale("_DetailAlbedoMap", size / 2.7f);
				wearingCourse.SetFloat("_DetailNormalMapScale", 0.22f);
				wearingCourse.EnableKeyword("_DETAIL_MULX2");
			}
		}
		trafficMap.SetPixels32(pixels);
		trafficMap.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		if (wearingCourse.HasProperty("_Glossiness"))
		{
			wearingCourse.SetFloat("_Glossiness", 0.06f);
		}
		filter.sharedMesh = visualMesh;
		pavement.sharedMaterial = wearingCourse;
	}

	private void Release()
	{
		if ((bool)filter && (bool)visualMesh && filter.sharedMesh == visualMesh)
		{
			filter.sharedMesh = originalMesh;
		}
		if ((bool)pavement && (bool)wearingCourse && pavement.sharedMaterial == wearingCourse)
		{
			pavement.sharedMaterial = originalMaterial;
		}
		if ((bool)wearingCourse)
		{
			UnityEngine.Object.Destroy(wearingCourse);
		}
		if ((bool)visualMesh)
		{
			UnityEngine.Object.Destroy(visualMesh);
		}
		if ((bool)trafficMap)
		{
			UnityEngine.Object.Destroy(trafficMap);
		}
		if (ownsNormal && --normalUsers == 0)
		{
			UnityEngine.Object.Destroy(aggregateNormal);
			aggregateNormal = null;
		}
		ownsNormal = false;
		wearingCourse = null;
		visualMesh = null;
		trafficMap = null;
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		Release();
		pavement = null;
		filter = null;
	}

	private void OnDestroy()
	{
		Release();
	}
}
