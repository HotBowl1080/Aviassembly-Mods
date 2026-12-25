using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class CloudTerrainEnvelope
{
	private static readonly AccessTools.FieldRef<ChunckManager, Dictionary<Vector3, Chunk>> Chunks = AccessTools.FieldRefAccess<ChunckManager, Dictionary<Vector3, Chunk>>("currentChunkMap");

	private static readonly AccessTools.FieldRef<Chunk, Terrain> ChunkTerrain = AccessTools.FieldRefAccess<Chunk, Terrain>("terrain");

	private static readonly AccessTools.FieldRef<Terrain, MeshRenderer> TerrainRenderer = AccessTools.FieldRefAccess<Terrain, MeshRenderer>("meshRenderer");

	private readonly List<Bounds> terrain = new List<Bounds>();

	public float LocalHeight { get; private set; }

	public bool Refresh(Vector3 aircraft, bool collectBounds)
	{
		this.terrain.Clear();
		if (!TerrainField.TryHeight(aircraft, out var height))
		{
			return false;
		}
		LocalHeight = Mathf.Max(-4f, height);
		if (!collectBounds)
		{
			return true;
		}
		ChunckManager instance = Singleton<ChunckManager>.Instance;
		if (!instance || Chunks(instance) == null)
		{
			return true;
		}
		foreach (Chunk value in Chunks(instance).Values)
		{
			if (!value)
			{
				continue;
			}
			Terrain terrain = ChunkTerrain(value);
			if ((bool)terrain)
			{
				MeshRenderer meshRenderer = TerrainRenderer(terrain);
				if ((bool)meshRenderer && meshRenderer.enabled && meshRenderer.gameObject.activeInHierarchy)
				{
					this.terrain.Add(meshRenderer.bounds);
				}
			}
		}
		return true;
	}

	public float UpperHeight(Vector3 position, float radius)
	{
		float num = LocalHeight;
		if (TerrainField.TryHeight(position, out var height))
		{
			num = Mathf.Max(num, height);
		}
		foreach (Bounds item in terrain)
		{
			Vector3 center = item.center;
			Vector3 extents = item.extents;
			if (Mathf.Abs(position.x - center.x) <= radius + extents.x && Mathf.Abs(position.z - center.z) <= radius + extents.z)
			{
				num = Mathf.Max(num, center.y + extents.y);
			}
		}
		return num;
	}

	public void Clear()
	{
		terrain.Clear();
	}
}
