using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class NavigationSurface
{
	private sealed class Tile
	{
		internal Terrain Loaded;

		internal List<FlatTerrainObject> Flats;

		internal readonly Dictionary<int, float> Vertices = new Dictionary<int, float>();
	}

	private static readonly Dictionary<Vector2Int, Tile> tiles = new Dictionary<Vector2Int, Tile>();

	private static TerrainGenerationManager world;

	private static Vector2Int resolution;

	private static float size;

	private static int flatCount;

	private static Vector4 generation;

	private static bool continents;

	private static int revision;

	private static int coverageRevision;

	internal static int Revision
	{
		get
		{
			Ready();
			return revision;
		}
	}

	internal static int CoverageRevision => coverageRevision;

	internal static bool Available => Ready();

	internal static void Clear()
	{
		tiles.Clear();
		world = null;
		revision++;
		coverageRevision++;
	}

	private static bool Ready()
	{
		TerrainGenerationManager instance = Singleton<TerrainGenerationManager>.Instance;
		if (!instance || instance.chunkSize <= 0f || instance.resolutionX < 2 || instance.resolutionY < 2 || instance.flatTerrainObjects == null || (instance.useContinents && (!Singleton<ContinentManager>.Instance || !Singleton<ContinentManager>.Instance.Initialized)))
		{
			return false;
		}
		Vector2Int vector2Int = new Vector2Int(instance.resolutionX, instance.resolutionY);
		Vector4 vector = new Vector4(instance.noiceScale, instance.octaves, instance.minHeight, instance.maxHeight);
		if (generation != vector || continents != instance.useContinents || world != instance || size != instance.chunkSize || resolution != vector2Int || flatCount != instance.flatTerrainObjects.Count)
		{
			generation = vector;
			continents = instance.useContinents;
			tiles.Clear();
			world = instance;
			size = instance.chunkSize;
			resolution = vector2Int;
			flatCount = instance.flatTerrainObjects.Count;
			revision++;
			coverageRevision++;
		}
		return true;
	}

	private static Tile Get(Vector2Int key)
	{
		if (!tiles.TryGetValue(key, out var value))
		{
			tiles.Add(key, value = new Tile());
		}
		return value;
	}

	internal static void Loaded(Terrain terrain)
	{
		if ((bool)terrain && terrain.heightMap != null && Ready())
		{
			Vector3 position = terrain.transform.position;
			Tile tile = Get(new Vector2Int(Mathf.RoundToInt(position.x / size), Mathf.RoundToInt(position.z / size)));
			if (tile.Loaded != terrain)
			{
				tile.Loaded = terrain;
				coverageRevision++;
			}
		}
	}

	private static float Vertex(Tile tile, Vector2Int key, int x, int z)
	{
		int num = x * resolution.y + z;
		if ((bool)tile.Loaded && tile.Loaded.heightMap != null)
		{
			return tile.Loaded.heightMap.GetHeight(num);
		}
		if (tile.Vertices.TryGetValue(num, out var value))
		{
			return value;
		}
		if (tile.Flats == null)
		{
			tile.Flats = world.GetRelevantFlatTerrainObjects(new Vector3((float)key.x * size, 0f, (float)key.y * size));
		}
		Vector3 worldPos = new Vector3(((float)key.x + ((float)x / (float)(resolution.x - 1) - 0.5f)) * size, 0f, ((float)key.y + ((float)z / (float)(resolution.y - 1) - 0.5f)) * size);
		value = world.GetTerrainHeightFast(worldPos, world.continentFalloff, tile.Flats);
		if (FlightTelemetry.Finite(value))
		{
			tile.Vertices.Add(num, value);
		}
		return value;
	}

	internal static float Triangle(float lo, float hi, float side, float x, float z)
	{
		return lo * (1f - Mathf.Max(x, z)) + hi * Mathf.Min(x, z) + side * Mathf.Abs(x - z);
	}

	internal static bool Height(Vector3 p, out float h)
	{
		h = 0f;
		if (Ready())
		{
			return MeshHeight(p, out h);
		}
		return false;
	}

	internal static bool PreparedHeight(Vector3 p, out float height)
	{
		height = 0f;
		if ((bool)world)
		{
			return MeshHeight(p, out height);
		}
		return false;
	}

	private static bool MeshHeight(Vector3 p, out float h)
	{
		float num = p.x / size + 0.5f;
		float num2 = p.z / size + 0.5f;
		Vector2Int key = new Vector2Int(Mathf.FloorToInt(num), Mathf.FloorToInt(num2));
		float num3 = (num - (float)key.x) * (float)(resolution.x - 1);
		float num4 = (num2 - (float)key.y) * (float)(resolution.y - 1);
		int num5 = Mathf.Min(resolution.x - 2, Mathf.FloorToInt(num3));
		int num6 = Mathf.Min(resolution.y - 2, Mathf.FloorToInt(num4));
		num3 -= (float)num5;
		num4 -= (float)num6;
		Tile tile = Get(key);
		h = Triangle(Vertex(tile, key, num5, num6), Vertex(tile, key, num5 + 1, num6 + 1), (num3 > num4) ? Vertex(tile, key, num5 + 1, num6) : Vertex(tile, key, num5, num6 + 1), num3, num4);
		return FlightTelemetry.Finite(h);
	}

	internal static bool ClearSight(Vector3 from, Vector3 to)
	{
		bool incomplete;
		return SurveySight(from, to, out incomplete);
	}

	internal static bool SurveySight(Vector3 from, Vector3 to, out bool incomplete)
	{
		incomplete = !Ready();
		if (incomplete)
		{
			return false;
		}
		float num = (from.x / size + 0.5f) * (float)(resolution.x - 1);
		float num2 = (from.z / size + 0.5f) * (float)(resolution.y - 1);
		float num3 = (to.x - from.x) / size * (float)(resolution.x - 1);
		float num4 = (to.z - from.z) / size * (float)(resolution.y - 1);
		float num5 = Next(num, num3);
		float num6 = Next(num2, num4);
		float num7 = Next(num - num2, num3 - num4);
		float num8 = 0f;
		while (true)
		{
			Vector3 p = Vector3.Lerp(from, to, num8);
			if (!MeshHeight(p, out var h))
			{
				incomplete = true;
				return false;
			}
			if (p.y < h + 0.35f)
			{
				return false;
			}
			if (num8 >= 1f)
			{
				break;
			}
			num8 = Mathf.Min(1f, Mathf.Min(num5, Mathf.Min(num6, num7)));
			if (num5 <= num8)
			{
				num5 += 1f / Mathf.Abs(num3);
			}
			if (num6 <= num8)
			{
				num6 += 1f / Mathf.Abs(num4);
			}
			if (num7 <= num8)
			{
				num7 += 1f / Mathf.Abs(num3 - num4);
			}
		}
		return true;
		static float Next(float start, float delta)
		{
			if (!(Mathf.Abs(delta) < 1E-05f))
			{
				return ((delta > 0f) ? (Mathf.Floor(start) + 1f - start) : (start - Mathf.Ceil(start) + 1f)) / Mathf.Abs(delta);
			}
			return float.PositiveInfinity;
		}
	}
}
