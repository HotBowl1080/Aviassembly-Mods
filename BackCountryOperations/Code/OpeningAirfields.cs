using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class OpeningAirfields
{
	internal static readonly Vector3 HospitalPosition = new Vector3(0f, 0f, 3000f);

	internal static readonly Vector3 WindPosition = new Vector3(1000f, 0f, 5000f);

	internal static readonly Vector3 FarmPosition = new Vector3(1000f, 0f, 10000f);

	internal static readonly Vector3 ServiceOffset = new Vector3(40f, 0f, 35f);

	internal const float ServiceHalfDepth = 8.6f;

	internal const float ServiceHalfWidth = 9.2f;

	internal static bool CareerOpening
	{
		get
		{
			if (CampaignProgress.Available && IsSupported(Singleton<ContinentManager>.Instance?.worldAsset))
			{
				GameModeData gameModeData = Singleton<GameManager>.Instance?.gameModeData;
				if ((object)gameModeData != null && !gameModeData.creativeMode)
				{
					return !gameModeData.disableAirports;
				}
			}
			return false;
		}
	}

	internal static bool QuakeDamageActive
	{
		get
		{
			if (!CampaignProgress.IsDone(ValleyProgress.QuakeDamageObserved))
			{
				if ((bool)Singleton<StoryState>.Instance)
				{
					if (!Singleton<StoryState>.Instance.earthquakeStarted)
					{
						return Singleton<StoryState>.Instance.postEarthquake;
					}
					return true;
				}
				return false;
			}
			return true;
		}
	}

	internal static bool WindRepairOffered
	{
		get
		{
			if (CareerOpening && (bool)Singleton<StoryState>.Instance && Singleton<StoryState>.Instance.postEarthquake)
			{
				return !CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair);
			}
			return false;
		}
	}

	internal static bool PatchKitAvailable
	{
		get
		{
			if (!WindRepairOffered)
			{
				return HospitalRunwayRepair.Available;
			}
			return true;
		}
	}

	internal static int OpenRepairOrders => (WindRepairOffered ? 1 : 0) + (HospitalRunwayRepair.Available ? 1 : 0);

	internal static bool IsSupported(WorldAsset world)
	{
		if ((bool)world && world.name == "LocalizedVersion")
		{
			return world.versionStartingFrom == 24;
		}
		return false;
	}

	internal static bool Matches(Airport airport, Vector3 location)
	{
		if (airport != null)
		{
			return Vector2.Distance(new Vector2(airport.position.x, airport.position.z), new Vector2(location.x, location.z)) < 1f;
		}
		return false;
	}

	internal static bool IsWindFarm(Airport airport)
	{
		return Matches(airport, WindPosition);
	}

	internal static bool WindMedicineDelivered(Airport wind)
	{
		if (wind?.allQuests == null)
		{
			return false;
		}
		foreach (Quest allQuest in wind.allQuests)
		{
			if (allQuest is DeliveryQuest { randomGeneratedQuest: false, questID: "3" } deliveryQuest && deliveryQuest.deliveryAirport == wind)
			{
				return deliveryQuest.completed;
			}
		}
		return false;
	}

	internal static CargoType MedicineTemplate(Airport hospital)
	{
		if (hospital == null || !(hospital.cargoType?.Length > 0))
		{
			return null;
		}
		return hospital.cargoType[0];
	}

	internal static CargoType RepairCargo(AirportManager airports)
	{
		return CampaignProgress.RepairCargo(MedicineTemplate(Find(airports, HospitalPosition)));
	}

	internal static bool AtServiceBay(Airport wind, Vector3 position)
	{
		if (!TryRunwayPoint(wind, ServiceOffset, out var point) || !TryRunwayPoint(wind, ServiceOffset + Vector3.right, out var point2))
		{
			return false;
		}
		Vector3 lhs = position - point;
		Vector3 normalized = Vector3.ProjectOnPlane(point2 - point, Vector3.up).normalized;
		if (Mathf.Abs(lhs.y) <= 8f && Mathf.Abs(Vector3.Dot(lhs, normalized)) <= 8.6f)
		{
			return Mathf.Abs(Vector3.Dot(lhs, Vector3.Cross(normalized, Vector3.up))) <= 9.2f;
		}
		return false;
	}

	internal static Airport Find(AirportManager airports, Vector3 location)
	{
		if ((bool)airports)
		{
			foreach (Airport airport in airports.airports)
			{
				if (Matches(airport, location))
				{
					return airport;
				}
			}
		}
		return null;
	}

	internal static bool AtAirport(Airport airport, Vector3 position)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		if (!instance || instance.GetClosestAirport(position) != airport)
		{
			return false;
		}
		Vector3 vector = Quaternion.Inverse(instance.GetAirportRotation(airport)) * (position - airport.position);
		Vector2 vector2 = (airport.data ? airport.data.footprint : new Vector2(150f, 500f));
		if (Mathf.Abs(vector.x) <= Mathf.Max(75f, vector2.x * 0.5f))
		{
			return Mathf.Abs(vector.z) <= Mathf.Max(300f, vector2.y * 0.5f);
		}
		return false;
	}

	internal static Vector3 ServiceBay(Airport wind)
	{
		if (!TryRunwayPoint(wind, ServiceOffset, out var point))
		{
			return wind.position;
		}
		return point;
	}

	internal static bool TryRunwayPoint(Airport airport, Vector3 runwayLocal, out Vector3 point)
	{
		point = default;
		AirportManager instance = Singleton<AirportManager>.Instance;
		GameObject gameObject = airport?.data?.airportPrefab;
		RunwayGenerator runwayGenerator = (gameObject ? gameObject.GetComponentInChildren<RunwayGenerator>(includeInactive: true) : null);
		if (!instance || !runwayGenerator)
		{
			return false;
		}
		Vector3 vector = gameObject.transform.InverseTransformPoint(runwayGenerator.transform.TransformPoint(runwayLocal));
		TerrainGenerationManager instance2 = Singleton<TerrainGenerationManager>.Instance;
		Vector3 position = airport.position;
		if ((bool)instance2)
		{
			position.y = Mathf.Max(-8f, instance2.GetTerrainHeight(position, instance2.continentFalloff));
		}
		point = position + instance.GetAirportRotation(airport) * vector;
		return true;
	}
}
