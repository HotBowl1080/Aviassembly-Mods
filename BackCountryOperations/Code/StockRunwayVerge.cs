using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class StockRunwayVerge : MonoBehaviour
{
	internal struct Entrance
	{
		internal int side;

		internal float begin;

		internal float end;

		internal Color apron;
	}

	private sealed class Layout
	{
		internal Vector2 half;

		internal Vector2 outer;

		internal List<Entrance> entrances;

		internal Color stone;

		internal Color fringe;

		internal float phase;

		internal float fringeStart;

		internal Vector2 Point(int edge, float along, float across)
		{
			Vector2 vector = Vector2.LerpUnclamped(half, outer, across);
			float num = 2f * along - 1f;
			return edge switch
			{
				0 => new Vector2(0f - vector.x, num * vector.y), 
				1 => new Vector2(vector.x, (0f - num) * vector.y), 
				2 => new Vector2(num * vector.x, vector.y), 
				_ => new Vector2((0f - num) * vector.x, 0f - vector.y), 
			};
		}

		internal Color Sample(Vector2 p, float across)
		{
			float num = Mathf.PerlinNoise(p.x * 0.086f + phase, p.y * 0.08f + 3.2f);
			float num2 = Mathf.PerlinNoise(p.x * 1.7f + phase, p.y * 1.63f);
			float a = fringeStart + 0.28f * num;
			float num3 = 0f;
			Color apron = stone;
			foreach (Entrance entrance in entrances)
			{
				if (!(p.x * (float)entrance.side <= 0f))
				{
					float value = Mathf.Max(entrance.begin - p.y, p.y - entrance.end);
					float num4 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, 1.7f, value));
					if (!(num4 <= num3))
					{
						num3 = num4;
						apron = entrance.apron;
					}
				}
			}
			float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.26f + 0.18f * num, 0.94f, across)) * (1f - 0.64f * num3);
			Color a2 = Color.Lerp(stone, fringe, t);
			float num5 = (num2 - 0.5f) * 0.13f + (num - 0.5f) * 0.08f;
			a2.r += num5;
			a2.g += num5;
			a2.b += num5 * 0.88f;
			a2 = Color.Lerp(a2, apron, num3 * (0.62f + 0.38f * across));
			a2.a = Mathf.Lerp(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, 0.99f, across)), 1f, num3);
			return a2;
		}
	}

	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> Outline = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("outline");

	private MeshRenderer stock;

	private GameObject container;

	private Mesh nearMesh;

	private Mesh farMesh;

	private Material material;

	private Texture2D atlas;

	private bool hidStock;

	private const int AcrossPixels = 25;

	private const int Gutter = 2;

	private const int Band = 29;

	internal static void Apply(RunwayGenerator rw, Airport airport, int seed, Color groundTint)
	{
		if (!rw || airport?.data == null || (airport.id != "DefaultBaseDefaultContinentType" && airport.id != "HospitalDefaultContinentType" && airport.id != "RadioTowerDefaultContinentType") || (bool)rw.GetComponent<StockRunwayVerge>())
		{
			return;
		}
		GameObject gameObject = Outline(rw);
		if (!gameObject || !gameObject.TryGetComponent<MeshRenderer>(out var component) || !component.enabled || !gameObject.TryGetComponent<MeshFilter>(out var component2) || !component2.sharedMesh)
		{
			return;
		}
		Bounds bounds = component2.sharedMesh.bounds;
		if (!(rw.runwaySize.x <= 0f) && !(rw.runwaySize.y <= 0f) && !(rw.outlineSize <= 0.05f) && !(bounds.size.x <= 0f) && !(bounds.size.z <= 0f))
		{
			Shader shader = ((UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) ? Shader.Find("Legacy Shaders/Transparent/Diffuse") : null);
			if (!shader || !shader.isSupported)
			{
				shader = Shader.Find("Sprites/Default");
			}
			if ((bool)shader)
			{
				rw.gameObject.AddComponent<StockRunwayVerge>().Build(rw, airport, seed, groundTint, component, bounds, shader);
			}
		}
	}

	internal static bool TryServicePoint(RunwayGenerator rw, Airport airport, out Vector2 local)
	{
		local = default;
		List<Entrance> list = FindEntrances(rw, airport);
		if (list.Count == 0)
		{
			return false;
		}
		Entrance entrance = list[0];
		foreach (Entrance item in list)
		{
			if (item.end - item.begin < entrance.end - entrance.begin)
			{
				entrance = item;
			}
		}
		local = new Vector2((float)entrance.side * (rw.runwaySize.x * 0.5f + rw.outlineSize * 0.5f), (entrance.begin + entrance.end) * 0.5f);
		return true;
	}

	internal static List<Entrance> FindEntrances(RunwayGenerator rw, Airport airport)
	{
		List<Entrance> list = new List<Entrance>();
		if (!rw || airport?.data == null)
		{
			return list;
		}
		Transform parent = rw.transform;
		while ((bool)parent.parent && !parent.parent.GetComponent<Chunk>())
		{
			parent = parent.parent;
		}
		if (!parent.parent)
		{
			return list;
		}
		Vector3[] array = new Vector3[4];
		float num = (rw.runwaySize.x + rw.outlineSize) * 0.5f + 0.65f;
		MeshFilter[] componentsInChildren = parent.GetComponentsInChildren<MeshFilter>();
		foreach (MeshFilter meshFilter in componentsInChildren)
		{
			Mesh sharedMesh = meshFilter.sharedMesh;
			if (!sharedMesh || !sharedMesh.name.StartsWith("Cube", StringComparison.OrdinalIgnoreCase) || !meshFilter.TryGetComponent<Renderer>(out var component) || !component.enabled || !component.sharedMaterial || !component.sharedMaterial.name.StartsWith("Gray", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			Bounds bounds = sharedMesh.bounds;
			Matrix4x4 matrix4x = rw.transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
			Vector3 vector = matrix4x.MultiplyPoint3x4(bounds.center);
			if (Mathf.Abs(vector.y) > 1f || Mathf.Abs(vector.x) < rw.runwaySize.x * 0.5f)
			{
				continue;
			}
			Vector3 vector2 = matrix4x.MultiplyVector(new Vector3(bounds.extents.x, 0f, 0f));
			Vector3 vector3 = matrix4x.MultiplyVector(new Vector3(0f, bounds.extents.y, 0f));
			Vector3 vector4 = matrix4x.MultiplyVector(new Vector3(0f, 0f, bounds.extents.z));
			if (2f * (Mathf.Abs(vector2.y) + Mathf.Abs(vector3.y) + Mathf.Abs(vector4.y)) > 1.25f)
			{
				continue;
			}
			Vector3 vector5 = vector2;
			Vector3 vector6 = vector4;
			if (Mathf.Abs(vector2.normalized.y) >= 0.9f)
			{
				vector5 = vector3;
			}
			else if (Mathf.Abs(vector4.normalized.y) >= 0.9f)
			{
				vector6 = vector3;
			}
			else if (Mathf.Abs(vector3.normalized.y) < 0.9f)
			{
				continue;
			}
			array[0] = vector - vector5 - vector6;
			array[1] = vector + vector5 - vector6;
			array[2] = vector + vector5 + vector6;
			array[3] = vector - vector5 + vector6;
			int num2 = ((!(vector.x < 0f)) ? 1 : (-1));
			float num3 = (float)num2 * num;
			float a = float.PositiveInfinity;
			float a2 = float.NegativeInfinity;
			for (int j = 0; j < 4; j++)
			{
				Vector3 vector7 = array[j];
				Vector3 vector8 = array[(j + 1) % 4];
				if (!(Mathf.Min(vector7.x, vector8.x) > num3) && !(Mathf.Max(vector7.x, vector8.x) < num3) && !(Mathf.Abs(vector8.x - vector7.x) < 0.0001f))
				{
					float b = Mathf.LerpUnclamped(vector7.z, vector8.z, (num3 - vector7.x) / (vector8.x - vector7.x));
					a = Mathf.Min(a, b);
					a2 = Mathf.Max(a2, b);
				}
			}
			a = Mathf.Max(a, (0f - rw.runwaySize.y) * 0.5f);
			a2 = Mathf.Min(a2, rw.runwaySize.y * 0.5f);
			if (!(a2 - a < 4f) && !(a2 - a > rw.runwaySize.y * 0.45f))
			{
				Color apron = (component.sharedMaterial.HasProperty("_Color") ? component.sharedMaterial.color : Color.gray);
				list.Add(new Entrance
				{
					side = num2,
					begin = a,
					end = a2,
					apron = apron
				});
			}
		}
		return list;
	}

	private void Build(RunwayGenerator rw, Airport airport, int seed, Color tint, MeshRenderer renderer, Bounds bounds, Shader shader)
	{
		stock = renderer;
		bool flag = airport.data.name == "Hospital";
		bool flag2 = airport.data.name == "RadioTower";
		Color a;
		if (flag)
		{
			a = new Color(0.49f, 0.48f, 0.43f);
		}
		else
		{
			a = (flag2 ? new Color(0.51f, 0.47f, 0.35f) : new Color(0.47f, 0.45f, 0.39f));
		}
		Color a2 = new Color(0.43f, 0.46f, 0.29f);
		Layout layout = new Layout
		{
			half = rw.runwaySize * 0.5f,
			outer = (rw.runwaySize + Vector2.one * rw.outlineSize) * 0.5f,
			stone = Color.Lerp(a, tint, 0.17f),
			fringe = Color.Lerp(a2, tint, 0.48f),
			phase = (float)(seed & 0x1FFF) * 0.113f,
			fringeStart = (flag2 ? 0.37f : (flag ? 0.6f : 0.5f)),
			entrances = FindEntrances(rw, airport)
		};
		int num = Mathf.Clamp(Mathf.CeilToInt(layout.outer.y * 2.5f), 257, 1025);
		atlas = new Texture2D(num, 116, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Airport shoulder aggregate",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 8
		};
		Color32[] array = new Color32[atlas.width * atlas.height];
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 29; j++)
			{
				float across = Mathf.Clamp01((float)(j - 2) / 24f);
				for (int k = 0; k < num; k++)
				{
					Vector2 p = layout.Point(i, (float)k / ((float)num - 1f), across);
					array[(i * 29 + j) * num + k] = layout.Sample(p, across);
				}
			}
		}
		atlas.SetPixels32(array);
		atlas.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		material = new Material(shader)
		{
			name = "Airport gravel verge",
			mainTexture = atlas,
			color = Color.white,
			renderQueue = 2999
		};
		nearMesh = BuildRing(layout, bounds, distant: false);
		farMesh = BuildRing(layout, bounds, distant: true);
		container = new GameObject("Stock runway shoulders");
		container.transform.SetParent(stock.transform, worldPositionStays: false);
		GameObject gameObject = Display("Stock runway verge", nearMesh);
		AirfieldGround.DistanceMeshes(far: Display("Stock runway verge approach", farMesh).GetComponent<MeshRenderer>(), group: gameObject, near: gameObject.GetComponent<MeshRenderer>());
		renderer.enabled = false;
		hidStock = true;
	}

	private Mesh BuildRing(Layout layout, Bounds bounds, bool distant)
	{
		int num = (distant ? 1 : 4);
		List<Vector3> list = new List<Vector3>();
		List<Vector2> list2 = new List<Vector2>();
		List<int> list3 = new List<int>();
		float num2 = Mathf.Max(0.001f, Mathf.Abs(stock.transform.lossyScale.y));
		for (int i = 0; i < 4; i++)
		{
			int num3 = (distant ? 1 : Mathf.Max(2, Mathf.CeilToInt(((i < 2) ? layout.outer.y : layout.outer.x) / 2f)));
			for (int j = 0; j <= num; j++)
			{
				float num4 = (float)j / (float)num;
				for (int k = 0; k <= num3; k++)
				{
					float num5 = (float)k / (float)num3;
					Vector2 vector = layout.Point(i, num5, num4);
					float num6 = (distant ? 0f : (0.031f * Mathf.Sin(MathF.PI * num4) * Mathf.PerlinNoise(vector.x * 0.47f + layout.phase, vector.y * 0.52f)));
					int count = list.Count;
					list.Add(new Vector3(bounds.center.x + vector.x / layout.outer.x * bounds.extents.x, bounds.max.y + num6 / num2, bounds.center.z + vector.y / layout.outer.y * bounds.extents.z));
					list2.Add(new Vector2((0.5f + num5 * (float)(atlas.width - 1)) / (float)atlas.width, ((float)(i * 29 + 2) + 0.5f + num4 * 24f) / (float)atlas.height));
					if (j != 0 && k != 0)
					{
						int item = count - num3 - 2;
						int item2 = count - 1;
						int item3 = count - num3 - 1;
						list3.Add(item);
						list3.Add(item2);
						list3.Add(count);
						list3.Add(item);
						list3.Add(count);
						list3.Add(item3);
					}
				}
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = (distant ? "Airport shoulder silhouette" : "Graded airport shoulder");
		mesh.SetVertices(list);
		mesh.SetUVs(0, list2);
		mesh.SetTriangles(list3, 0);
		mesh.RecalculateNormals();
		return mesh;
	}

	private GameObject Display(string name, Mesh mesh)
	{
		GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(container.transform, worldPositionStays: false);
		gameObject.layer = stock.gameObject.layer;
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
		component.sharedMaterial = material;
		component.receiveShadows = stock.receiveShadows;
		return gameObject;
	}

	private void OnDestroy()
	{
		if ((bool)stock && hidStock)
		{
			stock.enabled = true;
		}
		if ((bool)container)
		{
			UnityEngine.Object.Destroy(container);
		}
		if ((bool)nearMesh)
		{
			UnityEngine.Object.Destroy(nearMesh);
		}
		if ((bool)farMesh)
		{
			UnityEngine.Object.Destroy(farMesh);
		}
		if ((bool)material)
		{
			UnityEngine.Object.Destroy(material);
		}
		if ((bool)atlas)
		{
			UnityEngine.Object.Destroy(atlas);
		}
	}
}
