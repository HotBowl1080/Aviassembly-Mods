using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class ApproachZones
{
	private sealed class Survey
	{
		internal TerrainGenerationManager Terrain;

		internal float ClosestRunwayGap;

		internal float MinimumApproachLength;

		internal readonly List<ArrivalEnd> Runways = new List<ArrivalEnd>();

		internal readonly Dictionary<Vector2Int, List<ApproachZone>> Cells = new Dictionary<Vector2Int, List<ApproachZone>>();

		internal void Add(ApproachZone zone)
		{
			Vector3 lhs = zone.Threshold - zone.Inbound * 1100f;
			float num = zone.HalfWidth + 93.5f + 75f + 50f;
			Vector2Int vector2Int = Cell(Vector3.Min(lhs, zone.Threshold) - Vector3.one * num);
			Vector2Int vector2Int2 = Cell(Vector3.Max(lhs, zone.Threshold) + Vector3.one * num);
			for (int i = vector2Int.x; i <= vector2Int2.x; i++)
			{
				for (int j = vector2Int.y; j <= vector2Int2.y; j++)
				{
					Vector2Int key = new Vector2Int(i, j);
					if (!Cells.TryGetValue(key, out var value))
					{
						Cells.Add(key, value = new List<ApproachZone>());
					}
					value.Add(zone);
				}
			}
		}
	}

	private static volatile Survey survey = new Survey();

	private static Harmony patches;

	private static readonly HashSet<Tree> suppressed = new HashSet<Tree>();

	internal static IReadOnlyList<ArrivalEnd> Runways => survey.Runways;

	internal static float ClosestRunwayGap => survey.ClosestRunwayGap;

	internal static float MinimumApproachLength => survey.MinimumApproachLength;

	internal static float PreferredApproachLimit => ClosestRunwayGap + 5250f;

	private static Vector2Int Cell(Vector3 point)
	{
		return new Vector2Int(Mathf.FloorToInt(point.x / 500f), Mathf.FloorToInt(point.z / 500f));
	}

	internal static void Install()
	{
		patches = new Harmony("rylan.aviassembly.atmosphere.approachzones");
		Patch(typeof(AirportManager), "InitFlatObjects", "SurveyAirports");
		Patch(typeof(Terrain), "DataReceived", "LoadedSurface");
		Patch(typeof(Tree), "SetScale", "Placed");
		Patch(typeof(ObjectPool), "ReleaseObject", "Released");
	}

	private static void Patch(Type type, string method, string handler)
	{
		patches.Patch(AccessTools.Method(type, method), null, new HarmonyMethod(typeof(ApproachZones), handler));
	}

	private static void SurveyAirports(AirportManager __instance)
	{
		TerrainGenerationManager instance = Singleton<TerrainGenerationManager>.Instance;
		ChunckManager instance2 = Singleton<ChunckManager>.Instance;
		Chunk chunk = (((bool)instance2 && (bool)instance2.chunkPrefab) ? instance2.chunkPrefab.GetComponent<Chunk>() : null);
		NavigationSurface.Clear();
		ApproachZones.survey = new Survey();
		if (!instance || __instance.airports == null)
		{
			return;
		}
		Survey survey = new Survey
		{
			Terrain = instance
		};
		foreach (Airport airport in __instance.airports)
		{
			if (airport == null)
			{
				continue;
			}
			GameObject gameObject;
			if ((bool)airport.data && (bool)airport.data.airportPrefab)
			{
				gameObject = airport.data.airportPrefab;
			}
			else
			{
				gameObject = (chunk ? chunk.airportPrefab : null);
			}
			if (!gameObject)
			{
				continue;
			}
			Quaternion airportRotation = __instance.GetAirportRotation(airport);
			Vector3 position = airport.position;
			position.y = Mathf.Max(-8f, instance.GetTerrainHeight(position, instance.continentFalloff));
			int count = survey.Runways.Count;
			RunwayGenerator[] componentsInChildren = gameObject.GetComponentsInChildren<RunwayGenerator>(includeInactive: true);
			foreach (RunwayGenerator runwayGenerator in componentsInChildren)
			{
				if (!(runwayGenerator.runwaySize.x <= 0f) && !(runwayGenerator.runwaySize.y <= 0f))
				{
					Vector3 b = gameObject.transform.InverseTransformPoint(runwayGenerator.transform.position);
					Vector3 vector = position + airportRotation * Vector3.Scale(gameObject.transform.localScale, b);
					Vector3 normalized = Vector3.ProjectOnPlane(airportRotation * gameObject.transform.InverseTransformDirection(runwayGenerator.transform.forward), Vector3.up).normalized;
					Vector3 threshold = vector - normalized * runwayGenerator.runwaySize.y * 0.5f;
					Vector3 threshold2 = vector + normalized * runwayGenerator.runwaySize.y * 0.5f;
					string name = ((!string.IsNullOrWhiteSpace(airport.airportName)) ? airport.airportName : airport.data?.airportName);
					ArrivalEnd arrivalEnd = new ArrivalEnd(airport, name, threshold, normalized, runwayGenerator.runwaySize);
					ArrivalEnd arrivalEnd2 = new ArrivalEnd(airport, name, threshold2, -normalized, runwayGenerator.runwaySize);
					if (arrivalEnd.Training)
					{
						float num = TrainingTerrain(arrivalEnd, instance);
						float num2 = TrainingTerrain(arrivalEnd2, instance);
						arrivalEnd.BeginnerRunway = num <= num2;
						arrivalEnd2.BeginnerRunway = !arrivalEnd.BeginnerRunway;
					}
					survey.Runways.Add(arrivalEnd);
					survey.Runways.Add(arrivalEnd2);
					float num3 = SurveyCost(instance, threshold, normalized);
					float num4 = SurveyCost(instance, threshold2, -normalized);
					bool flag = runwayGenerator.runwaySize.y >= 850f && Mathf.Max(num3, num4) < 8f;
					survey.Add(new ApproachZone(threshold, normalized, runwayGenerator.runwaySize.x, flag || num3 <= num4));
					survey.Add(new ApproachZone(threshold2, -normalized, runwayGenerator.runwaySize.x, flag || num3 > num4));
				}
			}
			if (survey.Runways.Count == count)
			{
				AirportLandingGeometry.Add(airport, gameObject, position, airportRotation, survey.Runways);
			}
		}
		survey.ClosestRunwayGap = ClosestRunwayDistance(survey.Runways, out var airborneSpace);
		survey.MinimumApproachLength = airborneSpace * 0.5f;
		ApproachZones.survey = survey;
	}

	internal static float ClosestRunwayDistance(IReadOnlyList<ArrivalEnd> arrivals, out float airborneSpace)
	{
		List<(Vector2, float)> list = new List<(Vector2, float)>();
		float num = float.PositiveInfinity;
		float num2 = 0f;
		for (int i = 0; i < arrivals.Count; i++)
		{
			ArrivalEnd arrivalEnd = arrivals[i];
			if (!arrivalEnd.IsRunway)
			{
				continue;
			}
			Vector3 vector = arrivalEnd.Threshold + arrivalEnd.Forward * (arrivalEnd.Size.y * 0.5f);
			Vector2 vector2 = new Vector2(vector.x, vector.z);
			foreach (var item in list)
			{
				float sqrMagnitude = (item.Item1 - vector2).sqrMagnitude;
				if (!(sqrMagnitude >= num))
				{
					num = sqrMagnitude;
					num2 = (arrivalEnd.Size.y + item.Item2) * 0.5f;
				}
			}
			list.Add((vector2, arrivalEnd.Size.y));
			if (i + 1 < arrivals.Count)
			{
				ArrivalEnd arrivalEnd2 = arrivals[i + 1];
				Vector3 vector3 = arrivalEnd.Threshold + arrivalEnd.Forward * arrivalEnd.Size.y;
				if (arrivalEnd2.IsRunway && arrivalEnd2.Airport == arrivalEnd.Airport && (arrivalEnd2.Threshold - vector3).sqrMagnitude < 4f && Vector3.Dot(arrivalEnd.Forward, arrivalEnd2.Forward) < -0.99f)
				{
					i++;
				}
			}
		}
		float num3 = (float.IsPositiveInfinity(num) ? 0f : Mathf.Sqrt(num));
		airborneSpace = Mathf.Max(0f, num3 - num2);
		return num3;
	}

	internal static float PreferredApproachLength(ArrivalEnd end, Vector3 aircraft)
	{
		Vector3 vector = end.Threshold - aircraft;
		return Mathf.Clamp(new Vector2(vector.x, vector.z).magnitude * 0.55f, MinimumApproachLength, PreferredApproachLimit);
	}

	internal static string ChartLabel(Airport airport, IReadOnlyList<ArrivalEnd> arrivals, bool compact = false)
	{
		List<string> list = new List<string>();
		string result = null;
		foreach (ArrivalEnd arrival in arrivals)
		{
			if (arrival.Airport != airport)
			{
				continue;
			}
			if (!arrival.IsRunway)
			{
				if (arrival.Kind != LandingKind.Helipad)
				{
					result = (compact ? "SITE" : "Visual arrival");
				}
				else
				{
					result = (compact ? "PAD H1" : "Helipad H1");
				}
				continue;
			}
			string item = arrival.Runway.Substring(4);
			if (!list.Contains(item))
			{
				list.Add(item);
			}
		}
		list.Sort(StringComparer.Ordinal);
		if (list.Count <= 0)
		{
			return result;
		}
		return "RWY " + string.Join(" / ", list);
	}

	private static float TrainingTerrain(ArrivalEnd end, TerrainGenerationManager terrain)
	{
		float num = 0f;
		float num2 = 0f;
		for (int i = 150; i <= 1750; i += 50)
		{
			for (int j = -1; j <= 1; j++)
			{
				Vector3 worldPos = end.Threshold - end.Forward * i + end.Right * (j * 55);
				float num3 = Mathf.Max(0f, terrain.GetTerrainHeight(worldPos, terrain.continentFalloff) - worldPos.y - (float)i * 0.052408f + 25f);
				num = Mathf.Max(num, num3);
				num2 += num3;
			}
		}
		return num + num2 / 100f;
	}

	private static float SurveyCost(TerrainGenerationManager t, Vector3 threshold, Vector3 inbound)
	{
		float num = 0f;
		for (int i = 1; i <= 12; i++)
		{
			float terrainHeight = t.GetTerrainHeight(threshold - inbound * (60.96f * (float)i), t.continentFalloff);
			num += Mathf.Max(0f, terrainHeight - threshold.y) + 0.02f * Mathf.Max(0f, threshold.y - terrainHeight);
		}
		return num / 12f;
	}

	internal static bool Sequenced(Vector3 threshold, Vector3 inbound, int direction)
	{
		if (survey.Cells.TryGetValue(Cell(threshold), out var value))
		{
			foreach (ApproachZone item in value)
			{
				Vector3 vector = item.Threshold - threshold;
				if (vector.x * vector.x + vector.z * vector.z < 4f && Vector3.Dot(item.Inbound, inbound) > 0.99f)
				{
					return item.Sequenced;
				}
			}
		}
		return direction == 1;
	}

	private static void LoadedSurface(Terrain __instance)
	{
		NavigationSurface.Loaded(__instance);
	}

	internal static bool Cleared(Vector3 point, float radius)
	{
		if (survey.Cells.TryGetValue(Cell(point), out var value))
		{
			foreach (ApproachZone item in value)
			{
				if (item.Overlaps(point, radius))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static void Placed(Tree __instance)
	{
		MeshRenderer lOD0Renderer = __instance.LOD0Renderer;
		if ((bool)lOD0Renderer)
		{
			Bounds bounds = lOD0Renderer.bounds;
			if (Cleared(bounds.center, new Vector2(bounds.extents.x, bounds.extents.z).magnitude))
			{
				suppressed.Add(__instance);
				__instance.SetEnabled(enabled: false);
			}
		}
	}

	private static void Released(Tree __0)
	{
		suppressed.Remove(__0);
	}

	internal static void Uninstall()
	{
		patches?.UnpatchSelf();
		patches = null;
		foreach (Tree item in suppressed)
		{
			if ((bool)item)
			{
				item.SetEnabled(enabled: true);
			}
		}
		suppressed.Clear();
		NavigationSurface.Clear();
		survey = new Survey();
	}
}
