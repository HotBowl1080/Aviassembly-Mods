using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class RegionalRecovery
{
	internal sealed class Leg
	{
		internal readonly string Origin;

		internal readonly string Destination;

		internal readonly string Title;

		internal readonly string CargoName;

		internal readonly string Purpose;

		internal readonly string Receipt;

		internal readonly ValleyProgress Progress;

		internal Leg(string origin, string destination, ValleyProgress progress, string title, string cargo, string purpose, string receipt)
		{
			Origin = origin + "DefaultContinentType";
			Destination = destination + "DefaultContinentType";
			Progress = progress;
			Title = title;
			CargoName = cargo;
			Purpose = purpose;
			Receipt = receipt;
		}
	}

	private sealed class ReliefMarker : Quest
	{
		internal readonly int Index;

		internal readonly bool Aboard;

		private readonly bool surveying;

		internal ReliefMarker(int index, Airport target, bool aboard, bool surveying)
		{
			Index = index;
			Aboard = aboard;
			this.surveying = surveying;
			questGiver = target;
			questID = "BCOForestRelief" + index;
			questName = Legs[index].Title;
			initialized = true;
		}

		public override Vector3 GetCurrentMarkerPosition()
		{
			if (!surveying)
			{
				return questGiver.position;
			}
			return questGiver.position + Vector3.up * 100f;
		}

		public override Vector3[] GetRelatedAirportLocations()
		{
			return new Vector3[1] { questGiver.position };
		}

		public override QuestStage GetCurrentStageDescription()
		{
			string text;
			if (surveying)
			{
				text = "Fly over the Farm strip 35 to 250 m above ground to inspect the washout, then take the survey to Base.";
			}
			else
			{
				text = (Aboard ? ("Land and stop at " + questGiver.airportName + ".") : ("Pick up one " + Legs[Index].CargoName + " at " + questGiver.airportName + (questGiver.CargoUnlocked() ? " using Load Cargo." : " using Load shipment on its map card.")));
			}
			return new QuestStage(text, Aboard ? 1 : 0);
		}

		protected override bool CheckCompletion()
		{
			return CampaignProgress.IsDone(Legs[Index].Progress);
		}
	}

	internal const int SurveyLeg = 2;

	internal const string FarmId = "FarmDefaultContinentType";

	private const string SurveyFlightInstructions = "Fly over the Farm strip 35 to 250 m above ground to inspect the washout, then take the survey to Base.";

	internal static readonly Leg[] Legs = new Leg[6]
	{
		new Leg("Turbines", "RadioTower", ValleyProgress.WeatherReopened, "Bring the station back on air", "Field Power Unit", "The Weather Station lost its radio and runway lights in the quake.", "Weather Station back on air. Our runway is patched and lit. A Medical Flight Pack is ready here for the Hospital."),
		new Leg("RadioTower", "Hospital", ValleyProgress.HospitalReopened, "Restore the medical flight route", "Medical Flight Pack", "The Hospital is patching its runway for evacuation flights and needs medical supplies.", "Hospital receiving. Our patched runway is open to medical flights. Pick up our Pavement Survey and check the Farm strip from the air."),
		new Leg("Hospital", "DefaultBase", ValleyProgress.BaseReopened, "Survey the farm washout", "Pavement Survey", "Base needs an aerial report before it can send the right equipment.", "Base received the Farm survey. The crew has packed a Field Drain Kit for the washout. Load it here for the Farm."),
		new Leg("DefaultBase", "Farm", ValleyProgress.FarmReopened, "Drain the farm strip", "Field Drain Kit", "Water is collecting in the wheel tracks along the farm strip.", "Farm crew here. The drain is in and our strip is graded. Pick up our Grader Spares for the Lumbercamp."),
		new Leg("Farm", "Lumbercamp", ValleyProgress.LumberReopened, "Recover the timber route", "Grader Spares", "The timber crew needs its grader running to fill the ruts.", "Lumbercamp reporting. Our grader is running and the timber strip is open. Pick up Shoring Timbers here for Spring Hills."),
		new Leg("Lumbercamp", "Village2", ValleyProgress.SpringReopened, "Shore up Spring Hills", "Shoring Timbers", "The Spring Hills crew needs timber to retain its washed out shoulder.", "Spring Hills here. The timber is holding our shoulder. Weather Station just cleared the first supply flight from the coast.")
	};

	private static float nextCheck;

	private static bool restoreMarker;

	internal static int Pending
	{
		get
		{
			for (int i = 0; i < Legs.Length; i++)
			{
				if (!CampaignProgress.IsDone(Legs[i].Progress))
				{
					return i;
				}
			}
			return -1;
		}
	}

	internal static bool Available
	{
		get
		{
			if (TownContracts.Ready)
			{
				return Pending >= 0;
			}
			return false;
		}
	}

	internal static bool IsRepaired(Airport airport)
	{
		if (airport == null)
		{
			return false;
		}
		if (airport.id == "DefaultBaseDefaultContinentType")
		{
			return true;
		}
		if (airport.id == "Village3DefaultContinentType")
		{
			return CampaignProgress.IsDone(ValleyProgress.MaplewoodDrains);
		}
		Leg[] legs = Legs;
		foreach (Leg leg in legs)
		{
			if (leg.Destination == airport.id)
			{
				return CampaignProgress.IsDone(leg.Progress);
			}
		}
		return false;
	}

	internal static Airport Find(AirportManager manager, string id)
	{
		if ((bool)manager)
		{
			foreach (Airport airport in manager.airports)
			{
				if (airport?.id == id)
				{
					return airport;
				}
			}
		}
		return null;
	}

	internal static bool NeedsSurvey(int leg)
	{
		if (leg == 2)
		{
			return !CampaignProgress.IsDone(ValleyProgress.FarmSurveyRecorded);
		}
		return false;
	}

	internal static string Instructions(AirportManager manager, int index, bool aboard)
	{
		Leg leg = Legs[index];
		string text = Find(manager, leg.Destination)?.airportName;
		bool flag = NeedsSurvey(index);
		if (aboard)
		{
			return leg.CargoName + " aboard. " + (flag ? "Fly over the Farm strip 35 to 250 m above ground to inspect the washout, then take the survey to Base." : ("Land and stop at " + text + " to unload."));
		}
		Airport airport = Find(manager, leg.Origin);
		string text2 = ((airport != null && !airport.CargoUnlocked()) ? ("Park at " + airport.airportName + " and select Load shipment on its map card for one ") : ("At " + airport?.airportName + ", open Load Cargo for one "));
		return leg.Purpose + " " + text2 + leg.CargoName + ". " + (flag ? "Fly over the Farm strip 35 to 250 m above ground to inspect the washout, then take the survey to Base." : ("Land and stop at " + text + ".")) + " Uses 10 cargo space.";
	}

	internal static bool CanLoadShipment(Airport site, int index)
	{
		if (!Available || index != Pending || site == null || site.id != Legs[index].Origin || site.CargoUnlocked() || HasCargo(index))
		{
			return false;
		}
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		CargoInventory instance2 = Singleton<CargoInventory>.Instance;
		CargoType cargoType = CampaignProgress.RecoveryCargo(index);
		if ((bool)instance2 && (bool)cargoType && instance2.CurrentVolume + (float)cargoType.cargoSpace <= instance2.MaxVolume && (bool)instance && instance.FlightModeInitialized && instance.IsGrounded() && instance.IsAtAirport() && Singleton<AirportManager>.Instance.GetClosestAirport(instance.transform.position) == site && instance.TryGetComponent<Rigidbody>(out var component))
		{
			return component.linearVelocity.sqrMagnitude <= 1f;
		}
		return false;
	}

	internal static bool TryLoadShipment(Airport site, int index)
	{
		if (!CanLoadShipment(site, index))
		{
			return false;
		}
		Singleton<CargoInventory>.Instance.AddCargo(CampaignProgress.RecoveryCargo(index), playsound: false);
		return HasCargo(index);
	}

	internal static bool HasCargo(int index)
	{
		CargoType cargoType = CampaignProgress.RecoveryCargo(index);
		if ((bool)cargoType && (bool)Singleton<CargoInventory>.Instance)
		{
			return Singleton<CargoInventory>.Instance.GetCargoCount(cargoType) > 0;
		}
		return false;
	}

	internal static void Track(AirportManager manager, int index)
	{
		if (Available && index == Pending && (bool)Singleton<QuestFeedbackManager>.Instance)
		{
			bool flag = HasCargo(index);
			Leg leg = Legs[index];
			bool flag2 = flag && NeedsSurvey(index);
			string id;
			if (flag2)
			{
				id = "FarmDefaultContinentType";
			}
			else
			{
				id = (flag ? leg.Destination : leg.Origin);
			}
			Airport airport = Find(manager, id);
			if (airport != null)
			{
				Singleton<QuestFeedbackManager>.Instance.SelectQuest(new ReliefMarker(index, airport, flag, flag2));
			}
		}
	}

	internal static void Reset()
	{
		nextCheck = 0f;
		restoreMarker = true;
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if ((bool)instance && instance.currentQuest is ReliefMarker)
		{
			instance.SelectQuest(null);
		}
	}

	internal static void Update(PlaneContainer plane, AirportManager manager, bool mapOpen)
	{
		GameManager instance = Singleton<GameManager>.Instance;
		if (((!instance || instance.Loading || instance.inMenu || instance.modalsOpen) | mapOpen) || Time.timeScale <= 0f || !plane || !plane.FlightModeInitialized || !manager || Time.time < nextCheck)
		{
			return;
		}
		nextCheck = Time.time + 0.35f;
		int pending = Pending;
		if (pending < 0 || !TownContracts.Ready)
		{
			return;
		}
		QuestAdditionUI instance2 = Singleton<QuestAdditionUI>.Instance;
		Leg leg = Legs[pending];
		bool flag = HasCargo(pending);
		QuestFeedbackManager instance3 = Singleton<QuestFeedbackManager>.Instance;
		if ((bool)instance3 && instance3.currentQuest is ReliefMarker reliefMarker && (reliefMarker.Index != pending || reliefMarker.Aboard != flag))
		{
			instance3.SelectQuest(null);
		}
		if (restoreMarker && (bool)instance3 && (bool)Singleton<CargoInventory>.Instance)
		{
			if (flag && instance3.currentQuest == null)
			{
				Track(manager, pending);
			}
			restoreMarker = false;
		}
		if (!CampaignProgress.IsDone(ValleyProgress.RecoveryDispatch) && (bool)instance2 && instance2.isActiveAndEnabled && !instance2.IsOpen())
		{
			if (pending == 0)
			{
				instance2.DisplayText("Wind Farm calling. We can fly freight again, but the Weather Station is off the air. Pick up the Field Power Unit at The Wind Turbines and fly it to the station.", MessageType.Misc);
			}
			CampaignProgress.Complete(ValleyProgress.RecoveryDispatch);
		}
		if (flag && NeedsSurvey(pending))
		{
			if (InspectFarmFromAir(plane))
			{
				CampaignProgress.Complete(ValleyProgress.FarmSurveyRecorded);
				if ((bool)instance3 && instance3.currentQuest is ReliefMarker reliefMarker2 && reliefMarker2.Index == pending)
				{
					Track(manager, pending);
				}
				if ((bool)instance2)
				{
					instance2.DisplayText("Survey recorded. Water has cut through the Farm wheel tracks. Bring the report to Base for a drain kit.", MessageType.Misc);
				}
			}
		}
		else
		{
			if (!flag || !plane.IsAtAirport() || !plane.IsGrounded() || manager.GetClosestAirport(plane.transform.position)?.id != leg.Destination || !plane.TryGetComponent<Rigidbody>(out var component) || component.linearVelocity.sqrMagnitude > 1f)
			{
				return;
			}
			CargoType cargoType = CampaignProgress.RecoveryCargo(pending);
			Singleton<CargoInventory>.Instance.RemoveCargo(cargoType, 1);
			if (Singleton<CargoInventory>.Instance.GetCargoCount(cargoType) == 0)
			{
				CampaignProgress.Complete(leg.Progress);
				if ((bool)instance3 && instance3.currentQuest is ReliefMarker reliefMarker3 && reliefMarker3.Index == pending)
				{
					reliefMarker3.completed = true;
				}
				if ((bool)instance2)
				{
					instance2.DisplayText(leg.Receipt, MessageType.Misc);
				}
			}
		}
	}

	private static bool InspectFarmFromAir(PlaneContainer plane)
	{
		Vector3 vector = plane.transform.position - OpeningAirfields.FarmPosition;
		if (vector.x * vector.x + vector.z * vector.z > 90000f || !plane.TryGetComponent<Rigidbody>(out var component))
		{
			return false;
		}
		Vector3 linearVelocity = component.linearVelocity;
		if (linearVelocity.x * linearVelocity.x + linearVelocity.z * linearVelocity.z < 64f || plane.IsGrounded())
		{
			return false;
		}
		float num = plane.DistanceFromGround();
		if (num >= 35f)
		{
			return num <= 250f;
		}
		return false;
	}
}
