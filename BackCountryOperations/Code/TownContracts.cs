using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class TownContracts
{
	private sealed class TownDeliveryMarker : Quest
	{
		internal readonly int Index;

		private readonly Vector3 bay;

		internal TownDeliveryMarker(int index, Airport destination, Vector3 bay)
		{
			Index = index;
			this.bay = bay;
			questID = "BCOTownCargo" + index;
			questName = RoughStripScout.JobNames[index];
			questGiver = destination;
			initialized = true;
		}

		public override Vector3 GetCurrentMarkerPosition()
		{
			return bay;
		}

		public override Vector3[] GetRelatedAirportLocations()
		{
			return new Vector3[1] { bay };
		}

		public override QuestStage GetCurrentStageDescription()
		{
			return new QuestStage("Park in the marked delivery bay at " + questGiver.airportName + ".", 0);
		}

		protected override bool CheckCompletion()
		{
			return CampaignProgress.IsDone(Milestone(Index));
		}
	}

	internal const string FarmCheckName = "Gear Fit Check";

	internal const string DrainageName = "Clear the Maplewood drains";

	internal const string PumpName = "Bring the worn pump home";

	internal static readonly Vector3 MaplewoodPosition = new Vector3(0f, 0f, 7000f);

	internal static readonly Vector3 SpringHillsPosition = new Vector3(-2000f, 0f, 6000f);

	internal static readonly Vector3 MaplewoodBay = new Vector3(35f, 0f, 28f);

	internal static readonly Vector3 BaseBay = new Vector3(38f, 0f, -38f);

	internal static bool Ready
	{
		get
		{
			if (OpeningAirfields.CareerOpening && CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair))
			{
				return HospitalMilestone.FindFirstDelivery(Singleton<AirportManager>.Instance)?.completed ?? false;
			}
			return false;
		}
	}

	internal static bool IsTownJob(int index)
	{
		if (index != 8)
		{
			return index == 9;
		}
		return true;
	}

	internal static ValleyProgress Milestone(int index)
	{
		if (index != 8)
		{
			return ValleyProgress.PumpReturn;
		}
		return ValleyProgress.MaplewoodDrains;
	}

	internal static bool IsOffered(int index)
	{
		if (IsTownJob(index) && Ready && !CampaignProgress.IsDone(Milestone(index)))
		{
			if (index != 8)
			{
				return CampaignProgress.IsDone(ValleyProgress.MaplewoodDrains);
			}
			return true;
		}
		return false;
	}

	internal static Airport Pickup(AirportManager manager, int index)
	{
		if (!manager)
		{
			return null;
		}
		if (index != 8)
		{
			return OpeningAirfields.Find(manager, MaplewoodPosition);
		}
		return manager.GetHomeBase();
	}

	internal static Airport Destination(AirportManager manager, int index)
	{
		if (!manager)
		{
			return null;
		}
		if (index != 8)
		{
			return manager.GetHomeBase();
		}
		return OpeningAirfields.Find(manager, MaplewoodPosition);
	}

	internal static CargoType Cargo(AirportManager manager, int index)
	{
		if (!manager)
		{
			return null;
		}
		CargoType template = null;
		CargoType[] allCargoTypes = manager.allCargoTypes;
		foreach (CargoType cargoType in allCargoTypes)
		{
			if ((bool)cargoType && cargoType.name == "Tools")
			{
				template = cargoType;
				break;
			}
		}
		return CampaignProgress.TownCargo(template, index == 8);
	}

	internal static string Reward(int index)
	{
		if (index != 8)
		{
			return "High-Lift flaps";
		}
		return "Utility flaps";
	}

	internal static bool HasCargo(AirportManager manager, int index)
	{
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		CargoType cargoType = Cargo(manager, index);
		if ((bool)instance && (bool)cargoType)
		{
			return instance.GetCargoCount(cargoType) > 0;
		}
		return false;
	}

	internal static bool Deliver(PlaneContainer plane, AirportManager manager, int index)
	{
		if (!IsOffered(index) || !plane || !plane.FlightModeInitialized || Time.timeScale <= 0f)
		{
			return false;
		}
		Airport airport = Destination(manager, index);
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		if (airport == null || !instance || !OpeningAirfields.AtAirport(airport, plane.transform.position))
		{
			return false;
		}
		CargoType cargoType = Cargo(manager, index);
		if (!cargoType || instance.GetCargoCount(cargoType) != 1 || !OpeningAirfields.TryRunwayPoint(airport, (index == 8) ? MaplewoodBay : BaseBay, out var point))
		{
			return false;
		}
		Vector3 vector = plane.transform.position - point;
		if (vector.x * vector.x + vector.z * vector.z > 225f || Mathf.Abs(vector.y) > 8f || !plane.TryGetComponent<Rigidbody>(out var component) || component.linearVelocity.sqrMagnitude > 4f || !plane.IsGrounded())
		{
			return false;
		}
		instance.RemoveCargo(cargoType, 1);
		if (instance.GetCargoCount(cargoType) != 0)
		{
			return false;
		}
		CampaignProgress.Complete(Milestone(index));
		if (index == 8)
		{
			RunwayWorkFeedback.Play(airport, grading: true);
		}
		QuestFeedbackManager instance2 = Singleton<QuestFeedbackManager>.Instance;
		if ((bool)instance2 && instance2.currentQuest is TownDeliveryMarker townDeliveryMarker && townDeliveryMarker.Index == index)
		{
			townDeliveryMarker.completed = true;
		}
		return true;
	}

	internal static bool Track(AirportManager manager, int index)
	{
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if (!instance || !HasCargo(manager, index))
		{
			return false;
		}
		if (instance.currentQuest is TownDeliveryMarker townDeliveryMarker && townDeliveryMarker.Index == index)
		{
			return true;
		}
		Airport airport = Destination(manager, index);
		if (airport == null || !OpeningAirfields.TryRunwayPoint(airport, (index == 8) ? MaplewoodBay : BaseBay, out var point))
		{
			return false;
		}
		instance.SelectQuest(new TownDeliveryMarker(index, airport, point));
		return true;
	}

	internal static void CheckTracking(AirportManager manager)
	{
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if ((bool)instance && instance.currentQuest is TownDeliveryMarker { completed: false } townDeliveryMarker && !HasCargo(manager, townDeliveryMarker.Index))
		{
			instance.SelectQuest(null);
		}
	}

	internal static void ClearTracking()
	{
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if ((bool)instance && instance.currentQuest is TownDeliveryMarker)
		{
			instance.SelectQuest(null);
		}
	}
}
