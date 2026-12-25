using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class InlandClearance : IDisposable
{
	private static readonly Vector2[] SurveyedTrees = new Vector2[2]
	{
		new Vector2(-5.902956f, 324.1728f),
		new Vector2(-5.882867f, 371.46924f)
	};

	private const float MatchRadiusSquared = 0.25f;

	private static InlandClearance active;

	private readonly ManualLogSource logger;

	private readonly bool baseEnabled;

	private readonly bool valleyEnabled;

	private readonly bool windEnabled;

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.inlandclearance");

	private InlandClearance(ManualLogSource logger, bool baseEnabled, bool valleyEnabled, bool windEnabled)
	{
		this.logger = logger;
		this.baseEnabled = baseEnabled;
		this.valleyEnabled = valleyEnabled;
		this.windEnabled = windEnabled;
	}

	internal static InlandClearance Start(ConfigFile config, ManualLogSource logger, bool valleyEnabled, bool windEnabled)
	{
		bool value = config.Bind("InlandClearance", "Enabled", defaultValue: false, "Clear the two surveyed trees beyond the inland end of Base in the verified world. Restart to apply.").Value;
		if (!value && !valleyEnabled && !windEnabled)
		{
			return null;
		}
		InlandClearance inlandClearance = new InlandClearance(logger, value, valleyEnabled, windEnabled);
		try
		{
			MethodInfo methodInfo = AccessTools.DeclaredMethod(typeof(Chunk), "NewSurfaceDecor", Type.EmptyTypes);
			if (methodInfo == null)
			{
				throw new MissingMethodException(typeof(Chunk).FullName, "NewSurfaceDecor");
			}
			HarmonyMethod postfix = new HarmonyMethod(typeof(InlandClearance), "AfterDecorations")
			{
				priority = 800
			};
			inlandClearance.harmony.Patch(methodInfo, null, postfix);
			active = inlandClearance;
			logger.LogInfo($"Managed clearance enabled. Base: {value}. Valley Strip: {valleyEnabled}.");
			return inlandClearance;
		}
		catch (Exception arg)
		{
			inlandClearance.Dispose();
			logger.LogWarning($"Could not enable Base inland clearance: {arg}");
			return null;
		}
	}

	public void Dispose()
	{
		if (active == this)
		{
			active = null;
		}
		try
		{
			harmony.UnpatchSelf();
		}
		catch (Exception arg)
		{
			logger.LogWarning($"Could not detach Base inland clearance: {arg}");
		}
	}

	private static void AfterDecorations(Vector3 ___position, List<Tree> ___trees, ObjectPool ___surfaceDecorationPool, Terrain ___terrain)
	{
		active?.Clear(___position, ___trees, ___surfaceDecorationPool, ___terrain);
	}

	private void Clear(Vector3 origin, List<Tree> trees, ObjectPool pool, Terrain terrain)
	{
		bool num = baseEnabled && origin.sqrMagnitude <= 0.01f;
		bool flag = valleyEnabled && (origin - ValleyStrip.ChunkOrigin).sqrMagnitude <= 0.01f;
		bool flag2 = windEnabled && (origin - OpeningAirfields.WindPosition).sqrMagnitude <= 0.01f;
		if ((!num && !flag && !flag2) || trees == null || pool == null)
		{
			return;
		}
		ContinentManager continentManager = UnityEngine.Object.FindFirstObjectByType<ContinentManager>();
		WorldAsset worldAsset = ((continentManager != null) ? continentManager.worldAsset : null);
		if (worldAsset == null || worldAsset.name != "LocalizedVersion" || worldAsset.versionStartingFrom != 24)
		{
			return;
		}
		if (flag2)
		{
			RelocateWindTrees(origin, trees, terrain?.heightMap);
			return;
		}
		if (flag)
		{
			Physics.SyncTransforms();
			HashSet<Tree> hashSet = ValleyTreeClearance.ColliderOverlaps();
			int num2 = 0;
			for (int num3 = trees.Count - 1; num3 >= 0; num3--)
			{
				Tree tree = trees[num3];
				if (hashSet.Contains(tree) || ValleyTreeClearance.CanopyOverlaps(tree))
				{
					Release(trees, pool, num3);
					num2++;
				}
			}
			if (num2 > 0)
			{
				logger.LogInfo($"Valley Strip cleared {num2} trees from the runway clearance area.");
			}
			int num4 = FindDecoration(trees, ValleyStrip.Blocker, "Pebbles");
			if (num4 >= 0)
			{
				Release(trees, pool, num4);
				logger.LogInfo("Valley Strip cleared the surveyed edge rock.");
			}
			if ((bool)terrain)
			{
				if (!terrain.TryGetComponent<ValleyDecorationSurvey>(out var component))
				{
					component = terrain.gameObject.AddComponent<ValleyDecorationSurvey>();
				}
				component.Trees = trees;
			}
			return;
		}
		int num5 = 0;
		Vector2[] surveyedTrees = SurveyedTrees;
		foreach (Vector2 target in surveyedTrees)
		{
			int num6 = FindDecoration(trees, target, "Tree");
			if (num6 >= 0)
			{
				Release(trees, pool, num6);
				num5++;
			}
		}
		logger.LogInfo($"Base inland clearance released {num5} of {SurveyedTrees.Length} surveyed trees.");
	}

	internal static int RelocateWindTrees(Vector3 origin, List<Tree> trees, HeightMap heights)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		Airport airport = OpeningAirfields.Find(instance, OpeningAirfields.WindPosition);
		if (airport == null || heights == null || !airport.data || !airport.data.airportPrefab)
		{
			return 0;
		}
		Transform transform = airport.data.airportPrefab.transform;
		RunwayGenerator componentInChildren = transform.GetComponentInChildren<RunwayGenerator>(includeInactive: true);
		if (!componentInChildren)
		{
			return 0;
		}
		HashSet<Tree> hashSet = new HashSet<Tree>();
		Quaternion airportRotation = instance.GetAirportRotation(airport);
		for (int i = 0; i < 7; i++)
		{
			Vector3 position = new Vector3(-62f - 13f * Mathf.Sin((float)i * 2.35f), 0f, -147f + (float)i * 48f + 12f * Mathf.Sin((float)i * 5.3f));
			Vector3 vector = airport.position + airportRotation * transform.InverseTransformPoint(componentInChildren.transform.TransformPoint(position));
			Vector2 localPosition = new Vector2(vector.x - origin.x + 500f, vector.z - origin.z + 500f);
			vector.y = heights.GetHeight(1000, localPosition);
			if (vector.y < -2f || heights.GetCollision(1000f, localPosition) > 0.5f || heights.GetNormal(1000f, localPosition).y < 0.82f)
			{
				continue;
			}
			Tree tree = null;
			float num = 42025f;
			foreach (Tree tree2 in trees)
			{
				if ((bool)tree2 && (bool)tree2.surfaceDecorationType && !(tree2.surfaceDecorationType.name != "Tree") && !hashSet.Contains(tree2))
				{
					float sqrMagnitude = (tree2.transform.position - vector).sqrMagnitude;
					if (sqrMagnitude < 324f)
					{
						tree = null;
						break;
					}
					if (sqrMagnitude < num)
					{
						tree = tree2;
						num = sqrMagnitude;
					}
				}
			}
			if ((bool)tree)
			{
				tree.SetPosition(vector);
				hashSet.Add(tree);
			}
		}
		return hashSet.Count;
	}

	private static void Release(List<Tree> trees, ObjectPool pool, int index)
	{
		pool.ReleaseObject(trees[index]);
		trees.RemoveAt(index);
	}

	private static int FindDecoration(List<Tree> trees, Vector2 target, string type)
	{
		int result = -1;
		float num = 0.25f;
		for (int i = 0; i < trees.Count; i++)
		{
			Tree tree = trees[i];
			if (!(tree == null) && !(tree.surfaceDecorationType == null) && !(tree.surfaceDecorationType.name != type))
			{
				Vector3 position = tree.transform.position;
				float sqrMagnitude = (new Vector2(position.x, position.z) - target).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					result = i;
					num = sqrMagnitude;
				}
			}
		}
		return result;
	}
}
