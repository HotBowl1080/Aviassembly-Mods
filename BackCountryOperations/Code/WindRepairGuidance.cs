using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class WindRepairGuidance
{
	private sealed class RepairMarker : Quest
	{
		internal readonly bool Delivering;

		private readonly Vector3 target;

		internal RepairMarker(Airport site, Vector3 target, bool delivering)
		{
			questGiver = site;
			questID = "BCOWindRepair";
			questName = RoughStripScout.JobNames[7];
			initialized = true;
			Delivering = delivering;
			this.target = target;
		}

		public override Vector3 GetCurrentMarkerPosition()
		{
			return target;
		}

		public override Vector3[] GetRelatedAirportLocations()
		{
			return new Vector3[1] { target };
		}

		public override QuestStage GetCurrentStageDescription()
		{
			return new QuestStage(Delivering ? "At The Wind Turbines, follow the arrows onto the gravel. Stop inside the yellow box at SERVICE." : "At Base, open Load Cargo and take one Runway Patch Kit.", Delivering ? 1 : 0);
		}

		protected override bool CheckCompletion()
		{
			return CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair);
		}
	}

	private const string Pickup = "At Base, open Load Cargo and take one Runway Patch Kit.";

	private const string Drop = "At The Wind Turbines, follow the arrows onto the gravel. Stop inside the yellow box at SERVICE.";

	private float nextGroundCheck;

	private bool restoredTracking;

	internal static bool HasKit => CampaignProgress.HasPatchKit;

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

	internal void Reset()
	{
		restoredTracking = false;
		nextGroundCheck = 0f;
	}

	internal void Update(Airport wind, bool mapOpen)
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		QuestFeedbackManager instance2 = Singleton<QuestFeedbackManager>.Instance;
		bool flag = CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair);
		bool hasKit = HasKit;
		bool windRepairOffered = OpeningAirfields.WindRepairOffered;
		if ((bool)instance2 && instance2.currentQuest is RepairMarker repairMarker)
		{
			if (!windRepairOffered)
			{
				instance2.SelectQuest(null);
			}
			else if (repairMarker.Delivering != hasKit)
			{
				Track(Singleton<AirportManager>.Instance, hasKit);
			}
		}
		GameManager instance3 = Singleton<GameManager>.Instance;
		if (((instance3.Loading || instance3.inMenu) | mapOpen) || Time.timeScale <= 0f || instance3.modalsOpen || !instance || !instance.FlightModeInitialized || GameManager.gameMode != GameMode.Flying)
		{
			return;
		}
		if ((bool)instance2 && (bool)Singleton<CargoInventory>.Instance)
		{
			AirportManager instance4 = Singleton<AirportManager>.Instance;
			if (!CampaignProgress.RestoreRepairTracking(instance4, instance2))
			{
				return;
			}
			if (!restoredTracking)
			{
				if ((hasKit & windRepairOffered) && instance2.currentQuest == null)
				{
					Track(instance4, delivering: true);
				}
				restoredTracking = !hasKit | windRepairOffered | flag;
			}
		}
		QuestAdditionUI instance5 = Singleton<QuestAdditionUI>.Instance;
		if (((!instance5 || !instance5.isActiveAndEnabled || instance5.IsOpen()) | flag) || Time.time < nextGroundCheck)
		{
			return;
		}
		nextGroundCheck = Time.time + 0.25f;
		AirportManager instance6 = Singleton<AirportManager>.Instance;
		if (windRepairOffered && !CampaignProgress.IsDone(ValleyProgress.RepairRadioHeard))
		{
			if (OpeningAirfields.WindMedicineDelivered(wind))
			{
				string text = (hasKit ? "Bring the Runway Patch Kit on board to our SERVICE stand." : "At Base, open Load Cargo and bring one Runway Patch Kit to our SERVICE stand.");
				instance5.DisplayText("Wind Farm ground crew here. The quake broke up our runway. " + text, MessageType.Misc);
				CampaignProgress.Complete(ValleyProgress.RepairRadioHeard);
			}
		}
		else
		{
			if (OpeningAirfields.QuakeDamageActive || CampaignProgress.IsDone(ValleyProgress.HospitalRadioHeard))
			{
				return;
			}
			Airport homeBase = instance6.GetHomeBase();
			if (homeBase != null && OpeningAirfields.AtAirport(homeBase, instance.transform.position))
			{
				DeliveryQuest deliveryQuest = HospitalMilestone.FindFirstDelivery(instance6);
				if (deliveryQuest != null && !deliveryQuest.completed)
				{
					instance5.DisplayText("Base, this is the Hospital requesting two Small Batteries from The Wind Turbines to restore power.", MessageType.Misc);
					CampaignProgress.Complete(ValleyProgress.HospitalRadioHeard);
				}
			}
		}
	}

	internal static void Track(AirportManager airports, bool delivering)
	{
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if (!airports || !instance || !OpeningAirfields.WindRepairOffered)
		{
			return;
		}
		Airport airport = (delivering ? OpeningAirfields.Find(airports, OpeningAirfields.WindPosition) : airports.GetHomeBase());
		if (airport != null)
		{
			Vector3 point = airport.position;
			if ((!delivering || OpeningAirfields.TryRunwayPoint(airport, OpeningAirfields.ServiceOffset, out point)) && (!(instance.currentQuest is RepairMarker repairMarker) || repairMarker.Delivering != delivering))
			{
				instance.SelectQuest(new RepairMarker(airport, point, delivering));
			}
		}
	}
}
