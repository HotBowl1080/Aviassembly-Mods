using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class ValleyStrip : IDisposable
{
	internal static readonly Vector3 ChunkOrigin = new Vector3(0f, 0f, 1000f);

	internal static readonly Vector2 Blocker = new Vector2(123.13256f, 1350.5951f);

	internal static readonly Vector3 FirstEnd = new Vector3(110f, 50.404f, 1260f);

	internal static readonly Vector3 SecondEnd = new Vector3(110f, 48.921f, 1360f);

	internal static readonly Vector3 Center = (FirstEnd + SecondEnd) * 0.5f;

	internal const float HalfLength = 50f;

	internal const float HalfWidth = 12f;

	private readonly ManualLogSource logger;

	private GameObject markings;

	private Material material;

	private Material surfaceMaterial;

	private Texture2D surfaceMap;

	private ValleyTerrainSkin paintSkin;

	private ValleyTerrainSkin terrainSkin;

	private readonly List<Mesh> surfaceMeshes = new List<Mesh>();

	private bool warnedBlocked;

	private Terrain markedTile;

	private MeshCollider markedGround;

	private Vector3? bayPosition;

	internal bool Verified
	{
		get
		{
			if ((bool)markings && markings.activeInHierarchy && (bool)markedTile && markedTile.isActiveAndEnabled && (bool)markedGround && markedGround.enabled && (bool)markedGround.sharedMesh)
			{
				return CoversStrip(markedGround);
			}
			return false;
		}
	}

	internal Vector3? CargoBay
	{
		get
		{
			if (!Verified)
			{
				return null;
			}
			return bayPosition;
		}
	}

	internal bool FreightBayClear()
	{
		if (Verified && bayPosition.HasValue && !ValleyTreeClearance.Blocked(markedTile) && !IsObstructed(markedGround, Center, new Vector3(12f, 8f, 50f)))
		{
			return !IsObstructed(markedGround, bayPosition.Value, new Vector3(6f, 5f, 7f));
		}
		return false;
	}

	private static bool CoversStrip(MeshCollider ground)
	{
		Bounds bounds = ground.bounds;
		if (bounds.min.x <= Center.x && bounds.max.x >= Center.x && bounds.min.z <= FirstEnd.z)
		{
			return bounds.max.z >= SecondEnd.z;
		}
		return false;
	}

	internal ValleyStrip(ManualLogSource logger)
	{
		this.logger = logger;
	}

	internal void Update()
	{
		if (Verified && !ValleyTreeClearance.Blocked(markedTile) && !IsObstructed(markedGround, Center, new Vector3(12f, 8f, 50f)) && terrainSkin.Refresh() && paintSkin.Refresh() && (bayPosition.HasValue ? (!IsObstructed(markedGround, bayPosition.Value, new Vector3(6f, 5f, 7f))) : (!FindBay(markedGround).HasValue)))
		{
			return;
		}
		if ((bool)markings || paintSkin != null || terrainSkin != null)
		{
			Dispose();
		}
		Terrain[] array = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
		foreach (Terrain terrain in array)
		{
			MeshCollider component = terrain.GetComponent<MeshCollider>();
			if (component == null || !component.enabled || component.sharedMesh == null || !CoversStrip(component) || !TrySample(component, FirstEnd, out var surface) || !TrySample(component, SecondEnd, out var surface2))
			{
				continue;
			}
			if (Mathf.Abs(surface.y - FirstEnd.y) > 2f || Mathf.Abs(surface2.y - SecondEnd.y) > 2f)
			{
				break;
			}
			if (IsObstructed(component, (surface + surface2) * 0.5f, new Vector3(12f, 8f, 50f)) || ValleyTreeClearance.Blocked(terrain))
			{
				if (!warnedBlocked)
				{
					logger.LogWarning("Valley Strip footprint is obstructed. The site has not been verified.");
				}
				warnedBlocked = true;
				break;
			}
			warnedBlocked = false;
			Shader shader = ((UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) ? Shader.Find("Legacy Shaders/Diffuse") : Shader.Find("Universal Render Pipeline/Lit"));
			if (!shader || !shader.isSupported)
			{
				shader = Shader.Find("Standard");
			}
			if (shader == null)
			{
				break;
			}
			List<Rect> list = new List<Rect>();
			for (int j = 0; j <= 4; j++)
			{
				Vector3 vector = Vector3.Lerp(surface, surface2, Mathf.Lerp(0.025f, 0.975f, (float)j / 4f));
				float length = ((j == 0 || j == 4) ? 4.5f : 1.8f);
				AddMark(component, list, vector - Vector3.right * 11.35f, 0.8f, length);
				AddMark(component, list, vector + Vector3.right * 11.35f, 0.8f, length);
			}
			bayPosition = FindBay(component);
			if (bayPosition.HasValue && !IsObstructed(component, bayPosition.Value, new Vector3(6f, 5f, 7f)))
			{
				Vector3 value = bayPosition.Value;
				AddMark(component, list, value + Vector3.forward * 7f, 12f, 0.6f);
				AddMark(component, list, value - Vector3.forward * 7f, 12f, 0.6f);
				AddMark(component, list, value - Vector3.right * 6f, 0.6f, 14f);
				AddMark(component, list, value + Vector3.right * 6f, 0.6f, 14f);
			}
			else
			{
				bayPosition = null;
			}
			if (list.Count != 0)
			{
				if (!AddMarkings(terrain, shader, list) || !AddSurface(component, surface, surface2))
				{
					Dispose();
					break;
				}
				markedTile = terrain;
				markedGround = component;
				logger.LogInfo("Valley Strip marked at X 110, Z 1260–1360. Off-runway cargo bay: " + (CargoBay?.ToString() ?? "unavailable") + ".");
			}
			break;
		}
	}

	private static Vector3? FindBay(MeshCollider ground)
	{
		float[] array = new float[2] { -22f, 22f };
		foreach (float x in array)
		{
			for (int j = -30; j <= 30; j += 15)
			{
				Vector3 vector = Center + new Vector3(x, 0f, j);
				if (TrySample(ground, vector, out var surface) && !IsObstructed(ground, surface, new Vector3(6f, 5f, 7f)) && TrySample(ground, vector + new Vector3(-6f, 0f, -7f), out var surface2) && TrySample(ground, vector + new Vector3(6f, 0f, 7f), out var surface3) && TrySample(ground, vector + new Vector3(-6f, 0f, 7f), out var surface4) && TrySample(ground, vector + new Vector3(6f, 0f, -7f), out var surface5) && Mathf.Abs(surface2.y - surface.y) < 1.4f && Mathf.Abs(surface3.y - surface.y) < 1.4f && Mathf.Abs(surface4.y - surface.y) < 1.4f && Mathf.Abs(surface5.y - surface.y) < 1.4f)
				{
					return surface;
				}
			}
		}
		return null;
	}

	private static bool IsObstructed(MeshCollider ground, Vector3 center, Vector3 extents)
	{
		Collider[] array = Physics.OverlapBox(center + Vector3.up * 4f, extents, Quaternion.identity, -5, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if (collider != ground && collider.GetComponentInParent<PlaneContainer>() == null)
			{
				return true;
			}
		}
		return false;
	}

	private static bool TrySample(MeshCollider ground, Vector3 point, out Vector3 surface)
	{
		if (ground.Raycast(new Ray(point + Vector3.up * 40f, Vector3.down), out var hitInfo, 80f))
		{
			surface = hitInfo.point;
			return true;
		}
		surface = default;
		return false;
	}

	private static void AddMark(MeshCollider ground, List<Rect> strokes, Vector3 center, float width, float length)
	{
		Vector3 vector = Vector3.right * width / 2f;
		Vector3 vector2 = Vector3.forward * length / 2f;
		if (TrySample(ground, center - vector - vector2, out var surface) && TrySample(ground, center - vector + vector2, out surface) && TrySample(ground, center + vector + vector2, out surface) && TrySample(ground, center + vector - vector2, out surface))
		{
			strokes.Add(Rect.MinMaxRect(center.x - vector.x, center.z - vector2.z, center.x + vector.x, center.z + vector2.z));
		}
	}

	private bool AddMarkings(Terrain tile, Shader shader, List<Rect> strokes)
	{
		material = new Material(shader)
		{
			color = new Color(0.83f, 0.79f, 0.65f)
		};
		if (material.HasProperty("_Glossiness"))
		{
			material.SetFloat("_Glossiness", 0f);
		}
		markings = new GameObject("Valley Strip markings", typeof(MeshFilter), typeof(MeshRenderer));
		markings.transform.SetParent(tile.transform, worldPositionStays: false);
		MeshRenderer component = markings.GetComponent<MeshRenderer>();
		component.sharedMaterial = material;
		component.shadowCastingMode = ShadowCastingMode.Off;
		paintSkin = new ValleyTerrainSkin(tile.GetComponent<MeshFilter>(), markings.GetComponent<MeshFilter>(), strokes.ToArray(), 0.038f);
		return paintSkin.Refresh();
	}

	private bool AddSurface(MeshCollider ground, Vector3 first, Vector3 second)
	{
		float num = first.x - 12f - 5f;
		float num2 = first.x + 12f + 5f;
		if (bayPosition.HasValue)
		{
			num = Mathf.Min(num, bayPosition.Value.x - 6f - 5f);
			num2 = Mathf.Max(num2, bayPosition.Value.x + 6f + 5f);
		}
		float num3 = first.z - 5f;
		float num4 = second.z + 5f;
		int num5 = Mathf.CeilToInt((num2 - num) / 1f) + 1;
		int num6 = Mathf.CeilToInt((num4 - num3) / 1f) + 1;
		Vector3[] array = new Vector3[num5 * num6];
		Color[] array2 = new Color[array.Length];
		float[] array3 = new float[array.Length];
		float[] array4 = new float[array.Length];
		List<int> list = new List<int>((num5 - 1) * (num6 - 1) * 6);
		Transform transform = markings.transform;
		for (int i = 0; i < num6; i++)
		{
			float num7 = Mathf.Lerp(num3, num4, (float)i / ((float)num6 - 1f));
			for (int j = 0; j < num5; j++)
			{
				float num8 = Mathf.Lerp(num, num2, (float)j / ((float)num5 - 1f));
				if (!TrySample(ground, new Vector3(num8, first.y, num7), out var surface))
				{
					return false;
				}
				int num9 = i * num5 + j;
				array[num9] = transform.InverseTransformPoint(surface + Vector3.up * 0.034f);
				array2[num9] = GrassSurface(num8, num7, bayPosition, out array3[num9], out array4[num9]);
				if (i != 0 && j != 0)
				{
					int item = num9 - num5 - 1;
					int item2 = num9 - 1;
					int item3 = num9 - num5;
					list.Add(item);
					list.Add(item2);
					list.Add(num9);
					list.Add(item);
					list.Add(num9);
					list.Add(item3);
				}
			}
		}
		Mesh mesh = new Mesh
		{
			name = "Valley wheel footprint",
			vertices = array
		};
		mesh.SetTriangles(list, 0);
		surfaceMeshes.Add(mesh);
		GameObject gameObject = new GameObject(mesh.name, typeof(MeshFilter));
		gameObject.transform.SetParent(transform, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		GameObject gameObject2 = new GameObject("Valley Strip mown grass and cargo turnoff", typeof(MeshFilter), typeof(MeshRenderer));
		gameObject2.transform.SetParent(transform, worldPositionStays: false);
		surfaceMaterial = MakeTurfMaterial(gameObject2.name, array2, array4, num5, num6, num, num3);
		if (!surfaceMaterial)
		{
			return false;
		}
		MeshRenderer component = gameObject2.GetComponent<MeshRenderer>();
		component.sharedMaterial = surfaceMaterial;
		component.shadowCastingMode = ShadowCastingMode.Off;
		terrainSkin = new ValleyTerrainSkin(ground.GetComponent<MeshFilter>(), gameObject2.GetComponent<MeshFilter>(), new Rect[1] { Rect.MinMaxRect(num, num3, num2, num4) }, 0.018f, surfaceMap);
		if (!terrainSkin.Refresh())
		{
			return false;
		}
		markings.AddComponent<ValleyGroundLighting>().SetSurfaces(surfaceMaterial, material);
		SurfaceHandling.BushStrip(gameObject, num5, num6, array3, array4).SetValleyLane(ground);
		return true;
	}

	private Material MakeTurfMaterial(string name, Color[] colors, float[] dirt, int columns, int rows, float minX, float minZ)
	{
		int num = (columns - 1) * 7 + 1;
		int num2 = (rows - 1) * 7 + 1;
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			float num3 = (float)i / 7f;
			int num4 = Mathf.Min((int)num3, rows - 2);
			float t = num3 - (float)num4;
			float num5 = minZ + num3;
			float num6 = 0.2f * Mathf.Sin((num5 - Center.z) * 0.067f);
			float num7 = Mathf.Lerp(0.035f, 0.07f, SmoothCoverage(1f, 8f, 50f - Mathf.Abs(num5 - Center.z)));
			for (int j = 0; j < num; j++)
			{
				float num8 = (float)j / 7f;
				int num9 = Mathf.Min((int)num8, columns - 2);
				float t2 = num8 - (float)num9;
				int num10 = num4 * columns + num9;
				int num11 = num10 + columns;
				Color color = Color.LerpUnclamped(Color.LerpUnclamped(colors[num10], colors[num10 + 1], t2), Color.LerpUnclamped(colors[num11], colors[num11 + 1], t2), t);
				if (color.a > 0.005f)
				{
					float t3 = Mathf.Lerp(Mathf.Lerp(dirt[num10], dirt[num10 + 1], t2), Mathf.Lerp(dirt[num11], dirt[num11 + 1], t2), t);
					float num12 = minX + num8;
					float distance = Mathf.PingPong((num12 - Center.x + num6 + 40f) / 2.7f, 1f);
					float num13 = (SmoothCoverage(0.34f, 0.66f, distance) - 0.5f) * num7;
					float num14 = Mathf.PerlinNoise(num12 * 2.9f + num5 * 0.36f, num5 * 1.23f);
					float num15 = Mathf.PerlinNoise(num12 * 2.45f - num5 * 0.65f, num5 * 2.78f);
					float a = (num14 - 0.5f) * 0.115f + num13;
					float b = (num15 - 0.5f) * 0.13f + 0.026f;
					float num16 = Mathf.Lerp(a, b, t3);
					color.r += num16 * 0.87f;
					color.g += num16 * 0.88f;
					color.b += num16 * 0.65f;
				}
				array[i * num + j] = color;
			}
		}
		surfaceMap = new Texture2D(num, num2, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Mown turf and exposed soil",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 8
		};
		surfaceMap.SetPixels32(array);
		surfaceMap.Apply(updateMipmaps: true, makeNoLongerReadable: false);
		for (int k = 1; k < surfaceMap.mipmapCount; k++)
		{
			int num17 = Mathf.Max(1, num >> k);
			int num18 = Mathf.Max(1, num2 >> k);
			Color32[] pixels = surfaceMap.GetPixels32(k);
			for (int l = 0; l < num17; l++)
			{
				pixels[l].a = (pixels[(num18 - 1) * num17 + l].a = 0);
			}
			for (int m = 0; m < num18; m++)
			{
				pixels[m * num17].a = (pixels[m * num17 + num17 - 1].a = 0);
			}
			surfaceMap.SetPixels32(pixels, k);
		}
		surfaceMap.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		Shader shader = ((UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) ? Shader.Find("Legacy Shaders/Transparent/Diffuse") : null);
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Legacy Shaders/Transparent/VertexLit");
		}
		if (!shader || !shader.isSupported)
		{
			return null;
		}
		return new Material(shader)
		{
			name = name,
			mainTexture = surfaceMap,
			color = Color.white
		};
	}

	private static float SmoothCoverage(float outside, float inside, float distance)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(outside, inside, distance));
	}

	private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
	{
		Vector2 vector = b - a;
		float num = Mathf.Clamp01(Vector2.Dot(p - a, vector) / vector.sqrMagnitude);
		return (p - a - num * vector).magnitude;
	}

	private static Color GrassSurface(float worldX, float worldZ, Vector3? cargo, out float coverage, out float dirt)
	{
		float num = worldX - Center.x;
		float num2 = worldZ - Center.z;
		float num3 = Mathf.PerlinNoise(worldX * 0.16f, worldZ * 0.093f);
		float num4 = Mathf.PerlinNoise((num < 0f) ? 11f : 39f, worldZ * 0.13f) * 2.8f - 1.4f;
		float distance = Mathf.Min(12f + num4 - Mathf.Abs(num), 50f - Mathf.Abs(num2));
		float num5 = SmoothCoverage(-2.1f, 1.8f, distance);
		Color a = Color.Lerp(new Color(0.42f, 0.46f, 0.255f), new Color(0.49f, 0.51f, 0.305f), num3);
		float num6 = 1f - SmoothCoverage(0.3f, 1.85f, Mathf.Abs(Mathf.Abs(num + 0.24f * Mathf.Sin(num2 * 0.12f)) - 2.7f));
		Color b = Color.Lerp(new Color(0.52f, 0.42f, 0.29f), new Color(0.61f, 0.5f, 0.34f), num3);
		dirt = num6 * (0.18f + 0.18f * num3);
		float num7 = dirt;
		float num8 = 0f;
		coverage = num5;
		float a2 = num5 * 0.72f;
		if (cargo.HasValue)
		{
			Vector3 value = cargo.Value;
			float num9 = Mathf.Sign(value.x - Center.x);
			Vector2 vector = new Vector2(num * num9, worldZ - value.z);
			float num10 = Mathf.Abs(value.x - Center.x);
			Vector2 a3 = new Vector2(3.2f, 10f);
			Vector2 vector2 = new Vector2(5.5f, 4.7f);
			Vector2 vector3 = new Vector2(10.8f, 1f);
			Vector2 vector4 = new Vector2(num10 + 1.3f, -0.4f);
			float a4 = Mathf.Min(SegmentDistance(vector, a3, vector2), SegmentDistance(vector, vector2, vector3));
			float b2 = SegmentDistance(vector, vector3, vector4);
			float num11 = SmoothCoverage(4f, 13.5f, vector.x);
			float num12 = (1f - SmoothCoverage(1.6f, 4.6f, Mathf.Min(a4, b2))) * (0.25f + 0.75f * num11);
			Vector2 lhs = new Vector2(Mathf.Abs(vector.x - num10) - 4.4f, Mathf.Abs(vector.y) - 5.4f);
			float num13 = 1.6f - (Vector2.Max(lhs, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(lhs.x, lhs.y), 0f));
			float num14 = SmoothCoverage(-1.2f, 1.7f, num13 + (num3 - 0.5f) * 1.2f);
			float num15 = 1f - SmoothCoverage(1.4f, 5.4f, (vector - vector4).magnitude);
			dirt = Mathf.Lerp(t: Mathf.Max(num12, num14 * (0.67f + 0.29f * num15)), a: dirt, b: 1f);
			Vector2 vector5 = new Vector2(a3.x + 8.2f, vector3.y + 8.2f);
			float f;
			if (vector.y > vector5.y && vector.x <= vector5.x)
			{
				f = a3.x - vector.x;
			}
			else
			{
				f = ((!(vector.x >= vector5.x)) ? ((vector - vector5).magnitude - 8.2f) : (vector3.y - vector.y));
			}
			float num16 = 1f - SmoothCoverage(0.2f, 1.02f, Mathf.Abs(Mathf.Abs(f) - 1.75f));
			float num17 = SmoothCoverage(15f, 8f, vector.y) * SmoothCoverage(num10 + 4.5f, num10 + 0.2f, vector.x) * (1f - SmoothCoverage(2.85f, 4f, Mathf.Abs(f)));
			float a5 = num16 * num17 * Mathf.Lerp(0.38f, 0.84f, num11);
			Vector2 vector6 = vector - vector4;
			float num18 = 1f - SmoothCoverage(0.46f, 1.12f, new Vector2(vector6.x / 4.7f, vector6.y / 3.8f).magnitude);
			float b3 = num14 * (0.42f + 0.51f * num18 + 0.12f * num3);
			float a6 = num12 * Mathf.Lerp(0.44f, 0.69f, num11);
			num7 = Mathf.Lerp(num7, 1f, Mathf.Max(a5, Mathf.Max(a6, b3)));
			num8 = Mathf.Max(a5, num18 * num14 * 0.78f);
			coverage = Mathf.Max(coverage, Mathf.Max(num12, num14));
			a2 = Mathf.Max(a2, Mathf.Max(num12 * 0.91f, num14 * 0.89f));
		}
		Color a7 = Color.Lerp(a, b, num7);
		a7 = Color.Lerp(a7, new Color(0.405f, 0.337f, 0.241f), num8 * 0.56f);
		a7.a = a2;
		return a7;
	}

	private void ClearSurfaceMeshes()
	{
		foreach (Mesh surfaceMesh in surfaceMeshes)
		{
			if (surfaceMesh != null)
			{
				UnityEngine.Object.Destroy(surfaceMesh);
			}
		}
		surfaceMeshes.Clear();
	}

	public void Dispose()
	{
		if (markings != null)
		{
			UnityEngine.Object.Destroy(markings);
		}
		paintSkin?.Dispose();
		paintSkin = null;
		if (material != null)
		{
			UnityEngine.Object.Destroy(material);
		}
		ClearSurfaceMeshes();
		terrainSkin?.Dispose();
		terrainSkin = null;
		if (surfaceMaterial != null)
		{
			UnityEngine.Object.Destroy(surfaceMaterial);
		}
		if (surfaceMap != null)
		{
			UnityEngine.Object.Destroy(surfaceMap);
		}
		markings = null;
		markedTile = null;
		markedGround = null;
		material = null;
		surfaceMaterial = null;
		surfaceMap = null;
		bayPosition = null;
		warnedBlocked = false;
	}
}
