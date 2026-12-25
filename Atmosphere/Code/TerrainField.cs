using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class TerrainField
{
	private static TerrainGenerationManager owner;

	private static Vector4 configuration;

	private static int octaveCount;

	private static int flatCount;

	private static bool continents;

	private static readonly Dictionary<Vector2Int, float> grid = new Dictionary<Vector2Int, float>();

	private static readonly Dictionary<Vector2Int, float> averages = new Dictionary<Vector2Int, float>();

	private static bool CanSample(TerrainGenerationManager terrain)
	{
		if ((bool)terrain && terrain.chunkSize > 0f && terrain.flatTerrainObjects != null)
		{
			if (terrain.useContinents)
			{
				if ((bool)Singleton<ContinentManager>.Instance)
				{
					return Singleton<ContinentManager>.Instance.Initialized;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public static bool TryHeight(Vector3 p, out float height)
	{
		height = 0f;
		TerrainGenerationManager instance = Singleton<TerrainGenerationManager>.Instance;
		if (!CanSample(instance))
		{
			return false;
		}
		height = instance.GetTerrainHeight(p, instance.continentFalloff);
		if (!float.IsNaN(height))
		{
			return !float.IsInfinity(height);
		}
		return false;
	}

	private static bool TryKnot(int x, int z, out float height)
	{
		Vector2Int key = new Vector2Int(x, z);
		if (grid.TryGetValue(key, out height))
		{
			return true;
		}
		if (!TryHeight(new Vector3(x * 400, 0f, z * 400), out height))
		{
			return false;
		}
		if (grid.Count >= 2048)
		{
			ClearSamples();
		}
		grid[key] = height;
		return true;
	}

	public static float SmoothHeight(Vector3 p)
	{
		TerrainGenerationManager instance = Singleton<TerrainGenerationManager>.Instance;
		Vector4 vector = ((instance == null) ? Vector4.zero : new Vector4(instance.minHeight, instance.maxHeight, instance.chunkSize, instance.noiceScale));
		int num = ((!(instance == null)) ? instance.octaves : 0);
		int valueOrDefault = (instance?.flatTerrainObjects?.Count).GetValueOrDefault();
		bool flag = instance != null && instance.useContinents;
		if (owner != instance || configuration != vector || octaveCount != num || flatCount != valueOrDefault || continents != flag)
		{
			ClearSamples();
			owner = instance;
			configuration = vector;
			octaveCount = num;
			flatCount = valueOrDefault;
			continents = flag;
		}
		if (grid.Count == 0 && !CanSample(instance))
		{
			return 0f;
		}
		int num2 = Mathf.FloorToInt(p.x / 400f);
		int num3 = Mathf.FloorToInt(p.z / 400f);
		float a = Average(num2, num3);
		float b = Average(num2 + 1, num3);
		float a2 = Average(num2, num3 + 1);
		return Mathf.Lerp(b: Mathf.Lerp(a2, Average(num2 + 1, num3 + 1), p.x / 400f - (float)num2), a: Mathf.Lerp(a, b, p.x / 400f - (float)num2), t: p.z / 400f - (float)num3);
	}

	private static float Average(int x, int z)
	{
		Vector2Int key = new Vector2Int(x, z);
		if (averages.TryGetValue(key, out var value))
		{
			return value;
		}
		float num = 0f;
		bool flag = true;
		for (int i = -1; i <= 1; i++)
		{
			for (int j = -1; j <= 1; j++)
			{
				if (TryKnot(x + i, z + j, out var height))
				{
					num += height;
				}
				else
				{
					flag = false;
				}
			}
		}
		value = num / 9f;
		if (flag)
		{
			averages[key] = value;
		}
		return value;
	}

	private static void ClearSamples()
	{
		grid.Clear();
		averages.Clear();
	}

	public static float Clearance(Vector3 p)
	{
		if (!TryHeight(p, out var height))
		{
			return 100f;
		}
		return Mathf.Max(0f, p.y - Mathf.Max(-4f, height));
	}

	public static void Clear()
	{
		owner = null;
		ClearSamples();
		NavigationSurface.Clear();
	}
}
