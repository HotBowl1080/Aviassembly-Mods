using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class HospitalRunwayRepair
{
	private sealed class RepairMarker : Quest
	{
		internal readonly bool Aboard;

		internal RepairMarker(Airport site, bool aboard)
		{
			questGiver = site;
			questID = "BCOHospitalRunwayRepair";
			questName = "Repair the Hospital runway";
			Aboard = aboard;
			initialized = true;
		}

		public override Vector3 GetCurrentMarkerPosition()
		{
			return questGiver.position;
		}

		public override Vector3[] GetRelatedAirportLocations()
		{
			return new Vector3[1] { questGiver.position };
		}

		public override QuestStage GetCurrentStageDescription()
		{
			return new QuestStage(Aboard ? "Park at the Hospital to unload." : "At Base, open Load Cargo and take one Runway Patch Kit.", Aboard ? 1 : 0);
		}

		protected override bool CheckCompletion()
		{
			return Repaired;
		}
	}

	internal const string SiteId = "HospitalDefaultContinentType";

	internal const string Title = "Repair the Hospital runway";

	private const string Pickup = "At Base, open Load Cargo and take one Runway Patch Kit.";

	private const string Drop = "Park at the Hospital to unload.";

	private const int Reward = 45;

	private static float nextCheck;

	internal static bool Repaired => (CampaignProgress.HospitalWorks & HospitalWork.Patched) != 0;

	private static bool NeedsRepair
	{
		get
		{
			if (!Repaired && OpeningAirfields.CareerOpening && (bool)Singleton<StoryState>.Instance)
			{
				return Singleton<StoryState>.Instance.postEarthquake;
			}
			return false;
		}
	}

	internal static bool Available
	{
		get
		{
			if (NeedsRepair)
			{
				return HospitalMilestone.FindFirstDelivery(Singleton<AirportManager>.Instance)?.completed ?? false;
			}
			return false;
		}
	}

	internal static bool IsTracked
	{
		get
		{
			if ((bool)Singleton<QuestFeedbackManager>.Instance)
			{
				return Singleton<QuestFeedbackManager>.Instance.currentQuest is RepairMarker;
			}
			return false;
		}
	}

	internal static string Instructions
	{
		get
		{
			if (Available)
			{
				if (!CampaignProgress.HasPatchKit)
				{
					return "At Base, open Load Cargo and take one Runway Patch Kit. Park at the Hospital to unload." + ((OpeningAirfields.OpenRepairOrders == 2) ? " Both repairs are open. Two kits use 20 cargo space." : " One kit uses 10 cargo space.") + $" Pays {45} coins.";
				}
				return "Runway Patch Kit aboard. Park at the Hospital to unload.";
			}
			return "Deliver the Hospital's first two Small Batteries to restore power and open this repair contract.";
		}
	}

	internal static bool Offers(Airport site)
	{
		if (site?.id == "DefaultBaseDefaultContinentType")
		{
			return Available;
		}
		return false;
	}

	internal static bool ShowsCard(Airport site)
	{
		if (!(site?.id == "HospitalDefaultContinentType"))
		{
			return Offers(site);
		}
		return NeedsRepair;
	}

	internal static bool Parked(Airport site, PlaneContainer plane)
	{
		if (site?.flatnessObject != null && (bool)plane && plane.FlightModeInitialized && OpeningAirfields.AtAirport(site, plane.transform.position) && plane.IsAtAirport(site) && plane.IsGrounded() && plane.TryGetComponent<Rigidbody>(out var component))
		{
			return component.linearVelocity.sqrMagnitude <= 1f;
		}
		return false;
	}

	internal static void Reset()
	{
		nextCheck = 0f;
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if ((bool)instance && instance.currentQuest is RepairMarker)
		{
			instance.SelectQuest(null);
		}
	}

	internal static void Track(AirportManager manager)
	{
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if (!Available || !manager || !instance)
		{
			return;
		}
		bool hasPatchKit = CampaignProgress.HasPatchKit;
		if (!(instance.currentQuest is RepairMarker repairMarker) || repairMarker.Aboard != hasPatchKit)
		{
			Airport airport = (hasPatchKit ? RegionalRecovery.Find(manager, "HospitalDefaultContinentType") : manager.GetHomeBase());
			if (airport != null)
			{
				instance.SelectQuest(new RepairMarker(airport, hasPatchKit));
			}
		}
	}

	internal static void Update(PlaneContainer plane, AirportManager manager, bool mapOpen)
	{
		GameManager instance = Singleton<GameManager>.Instance;
		if (((!instance || instance.Loading || instance.inMenu || instance.modalsOpen) | mapOpen) || Time.timeScale <= 0f || GameManager.gameMode != GameMode.Flying || !plane || !plane.FlightModeInitialized || !manager || Time.time < nextCheck)
		{
			return;
		}
		nextCheck = Time.time + 0.35f;
		if (!Available)
		{
			return;
		}
		QuestFeedbackManager instance2 = Singleton<QuestFeedbackManager>.Instance;
		bool hasPatchKit = CampaignProgress.HasPatchKit;
		if ((bool)instance2 && instance2.currentQuest is RepairMarker repairMarker && repairMarker.Aboard != hasPatchKit)
		{
			Track(manager);
		}
		if (hasPatchKit && (bool)instance2 && instance2.currentQuest == null)
		{
			Track(manager);
		}
		QuestAdditionUI instance3 = Singleton<QuestAdditionUI>.Instance;
		if (!hasPatchKit)
		{
			if ((CampaignProgress.HospitalWorks & HospitalWork.DispatchHeard) == 0 && (bool)instance3 && instance3.isActiveAndEnabled && !instance3.IsOpen())
			{
				instance3.DisplayText("Hospital tower. We have power. Bring a Runway Patch Kit from Base so we can patch the runway.", MessageType.Misc);
				CampaignProgress.RecordHospitalWork(HospitalWork.DispatchHeard);
			}
			return;
		}
		Airport closestAirport = manager.GetClosestAirport(plane.transform.position);
		MoneyManager instance4 = Singleton<MoneyManager>.Instance;
		if (closestAirport?.id != "HospitalDefaultContinentType" || !instance4 || !Parked(closestAirport, plane))
		{
			return;
		}
		CargoInventory instance5 = Singleton<CargoInventory>.Instance;
		CargoType cargoType = OpeningAirfields.RepairCargo(manager);
		if (!instance5 || !cargoType)
		{
			return;
		}
		int cargoCount = instance5.GetCargoCount(cargoType);
		if (cargoCount == 0)
		{
			return;
		}
		instance5.RemoveCargo(cargoType, 1);
		if (instance5.GetCargoCount(cargoType) == cargoCount - 1)
		{
			CampaignProgress.RecordHospitalWork(HospitalWork.Patched);
			instance4.ChangeMoneyAmount(45f);
			RunwayWorkFeedback.Play(closestAirport);
			if ((bool)instance2 && instance2.currentQuest is RepairMarker repairMarker2)
			{
				repairMarker2.completed = true;
			}
			if (cargoCount > 1 && OpeningAirfields.WindRepairOffered && (bool)instance2 && (instance2.currentQuest == null || instance2.currentQuest is RepairMarker))
			{
				WindRepairGuidance.Track(manager, delivering: true);
			}
			if ((bool)instance3)
			{
				instance3.DisplayText("Hospital tower. The runway is patched. Thanks for getting the medical strip back in service.", MessageType.Misc);
			}
		}
	}
}
