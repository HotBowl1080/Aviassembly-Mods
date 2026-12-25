using System.Collections.Generic;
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

		internal readonly int Payment;

		internal Leg(string origin, string destination, ValleyProgress progress, int payment, string title, string cargo, string purpose, string receipt)
		{
			Origin = origin + "DefaultContinentType";
			Destination = destination + "DefaultContinentType";
			Progress = progress;
			Payment = payment;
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
				text = SurveyStatus;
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

	private const int SurveySecondsRequired = 4;

	private const string SurveyFlightInstructions = "Fly within 300 m of the Farm, 35 to 250 m above ground. Record four seconds in flight, then return to Base.";

	internal static readonly Leg[] Legs = new Leg[6]
	{
		new Leg("Turbines", "RadioTower", ValleyProgress.WeatherReopened, 35, "Bring the station back on air", "Field Power Unit", "The Weather Station lost its radio and runway lights in the quake.", "Weather Station back on air. Our runway lights have power. A Medical Flight Pack is ready here for the Hospital."),
		new Leg("RadioTower", "Hospital", ValleyProgress.HospitalReopened, 45, "Restore the medical flight route", "Medical Flight Pack", "The Hospital needs medical supplies for the evacuation flights.", "Hospital receiving. Medical supplies are in. Pick up our Pavement Survey and check the Farm's drainage from the air."),
		new Leg("Hospital", "DefaultBase", ValleyProgress.BaseReopened, 75, "Survey the Farm drainage", "Pavement Survey", "Base needs an aerial report before it can send the right equipment.", "Base received the Farm survey. The crew has packed a Field Drain Kit for the Farm. Load it here."),
		new Leg("DefaultBase", "Farm", ValleyProgress.FarmReopened, 40, "Deliver the Farm drain kit", "Field Drain Kit", "The Farm needs a kit to clear the field drains.", "Farm crew here. The drains are clear. Pick up our Grader Spares for the Lumbercamp."),
		new Leg("Farm", "Lumbercamp", ValleyProgress.LumberReopened, 50, "Recover the timber route", "Grader Spares", "The timber crew needs parts for its logging road grader.", "Lumbercamp reporting. Our grader is running. Pick up Shoring Timbers here for Spring Hills."),
		new Leg("Lumbercamp", "Village2", ValleyProgress.SpringReopened, 55, "Shore up Spring Hills", "Shoring Timbers", "Spring Hills needs timber to stabilize a roadside embankment.", "Spring Hills here. The embankment is secure. Weather Station just cleared the first supply flight from the coast.")
	};

	private static float nextCheck;

	private static bool restoreMarker;

	private static readonly Queue<string> crewMessages = new Queue<string>();

	private static float surveySeconds;

	private static float lastSurveySample = -1f;

	private static string surveyHint = "Fly within 300 m of the Farm, 35 to 250 m above ground. Record four seconds in flight, then return to Base.";

	private static string SurveyStatus => $"Farm survey {Mathf.FloorToInt(surveySeconds)}/{4} s. " + surveyHint;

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
		string text2 = $" Pays {leg.Payment} coins.";
		if (aboard)
		{
			return leg.CargoName + " aboard. " + (flag ? SurveyStatus : ("Land and stop at " + text + " to unload.")) + text2;
		}
		Airport airport = Find(manager, leg.Origin);
		string text3 = ((airport != null && !airport.CargoUnlocked()) ? ("Park at " + airport.airportName + " and select Load shipment on its map card for one ") : ("At " + airport?.airportName + ", open Load Cargo for one "));
		CargoType cargoType = CampaignProgress.RecoveryCargo(index);
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		float num = (cargoType ? ((float)cargoType.cargoSpace) : 10f);
		string text4 = $" Uses {num:0.#} cargo space.";
		if ((bool)instance && (bool)Singleton<PlaneContainer>.Instance && Singleton<PlaneContainer>.Instance.FlightModeInitialized)
		{
			float num2 = instance.MaxVolume - instance.CurrentVolume;
			if (num2 < num)
			{
				text4 += $" Free up {Mathf.Ceil((num - num2) * 10f) / 10f:0.#} more to load.";
			}
		}
		return leg.Purpose + " " + text3 + leg.CargoName + ". " + (flag ? "Fly within 300 m of the Farm, 35 to 250 m above ground. Record four seconds in flight, then return to Base." : ("Land and stop at " + text + ".")) + text4 + text2;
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
		if ((bool)instance2 && (bool)cargoType && instance2.CurrentVolume + (float)cargoType.cargoSpace <= instance2.MaxVolume && (bool)instance && instance.FlightModeInitialized && site?.flatnessObject != null && (bool)Singleton<AirportManager>.Instance && Singleton<AirportManager>.Instance.GetClosestAirport(instance.transform.position) == site && instance.IsAtAirport(site) && instance.IsGrounded() && instance.TryGetComponent<Rigidbody>(out var component))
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
		crewMessages.Clear();
		surveySeconds = 0f;
		lastSurveySample = -1f;
		surveyHint = "Fly within 300 m of the Farm, 35 to 250 m above ground. Record four seconds in flight, then return to Base.";
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if ((bool)instance && instance.currentQuest is ReliefMarker)
		{
			instance.SelectQuest(null);
		}
	}

	internal static void Update(PlaneContainer plane, AirportManager manager, bool mapOpen)
	{
		GameManager instance = Singleton<GameManager>.Instance;
		if (((!instance || instance.Loading || instance.inMenu || instance.modalsOpen) | mapOpen) || Time.timeScale <= 0f || !plane || !plane.FlightModeInitialized || !manager)
		{
			if (lastSurveySample >= 0f)
			{
				surveyHint = "Survey paused. Resume the pass to continue.";
			}
			lastSurveySample = -1f;
		}
		else
		{
			if (Time.time < nextCheck)
			{
				return;
			}
			nextCheck = Time.time + 0.35f;
			QuestAdditionUI instance2 = Singleton<QuestAdditionUI>.Instance;
			if (crewMessages.Count > 0 && (bool)instance2 && instance2.isActiveAndEnabled && !instance2.IsOpen())
			{
				instance2.DisplayText(crewMessages.Dequeue(), MessageType.Misc);
			}
			int pending = Pending;
			if (pending < 0 || !TownContracts.Ready)
			{
				return;
			}
			Leg leg = Legs[pending];
			bool flag = HasCargo(pending);
			QuestFeedbackManager instance3 = Singleton<QuestFeedbackManager>.Instance;
			if ((bool)instance3 && instance3.currentQuest is ReliefMarker reliefMarker)
			{
				if (reliefMarker.Index != pending)
				{
					instance3.SelectQuest(null);
				}
				else if (reliefMarker.Aboard != flag)
				{
					Track(manager, pending);
				}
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
				if (InspectFarmFromAir(plane, out surveyHint))
				{
					if (lastSurveySample >= 0f)
					{
						surveySeconds += Mathf.Clamp(Time.time - lastSurveySample, 0f, 0.7f);
					}
					lastSurveySample = Time.time;
					if (surveySeconds >= 4f)
					{
						CampaignProgress.Complete(ValleyProgress.FarmSurveyRecorded);
						if ((bool)instance3 && instance3.currentQuest is ReliefMarker reliefMarker2 && reliefMarker2.Index == pending)
						{
							Track(manager, pending);
						}
						crewMessages.Enqueue("Survey recorded. Bring the Farm drainage report to Base for a drain kit.");
					}
				}
				else
				{
					lastSurveySample = -1f;
				}
				return;
			}
			surveySeconds = 0f;
			lastSurveySample = -1f;
			surveyHint = "Fly within 300 m of the Farm, 35 to 250 m above ground. Record four seconds in flight, then return to Base.";
			if (!flag)
			{
				return;
			}
			Airport closestAirport = manager.GetClosestAirport(plane.transform.position);
			if (closestAirport?.flatnessObject == null || closestAirport.id != leg.Destination || !plane.IsAtAirport(closestAirport) || !plane.IsGrounded() || !plane.TryGetComponent<Rigidbody>(out var component) || component.linearVelocity.sqrMagnitude > 1f)
			{
				return;
			}
			MoneyManager instance4 = Singleton<MoneyManager>.Instance;
			if (!instance4)
			{
				return;
			}
			CargoType cargoType = CampaignProgress.RecoveryCargo(pending);
			Singleton<CargoInventory>.Instance.RemoveCargo(cargoType, 1);
			if (Singleton<CargoInventory>.Instance.GetCargoCount(cargoType) == 0)
			{
				CampaignProgress.Complete(leg.Progress);
				instance4.ChangeMoneyAmount(leg.Payment);
				if ((bool)instance3 && instance3.currentQuest is ReliefMarker reliefMarker3 && reliefMarker3.Index == pending)
				{
					reliefMarker3.completed = true;
				}
				crewMessages.Enqueue($"{leg.Receipt} Freight payment received, {leg.Payment} coins.");
			}
		}
	}

	private static bool Finite(float value)
	{
		if (!float.IsNaN(value))
		{
			return !float.IsInfinity(value);
		}
		return false;
	}

	private static bool InspectFarmFromAir(PlaneContainer plane, out string hint)
	{
		hint = "Fly within 300 m of the Farm, 35 to 250 m above ground. Record four seconds in flight, then return to Base.";
		Vector3 vector = plane.transform.position - OpeningAirfields.FarmPosition;
		if (!Finite(vector.y) || !(vector.x * vector.x + vector.z * vector.z <= 90000f) || !plane.TryGetComponent<Rigidbody>(out var component))
		{
			return false;
		}
		if (plane.IsGrounded())
		{
			hint = "Take off for the survey pass, 35 to 250 m above the Farm.";
			return false;
		}
		float num = plane.DistanceFromGround();
		if (!Finite(num))
		{
			hint = "Waiting for a ground-height reading over the Farm.";
			return false;
		}
		if (num < 35f || num > 250f)
		{
			hint = ((num < 35f) ? "Too low to survey. Climb to at least 35 m above ground." : "Too high to survey. Descend to 250 m above ground or lower.");
			return false;
		}
		Vector3 linearVelocity = component.linearVelocity;
		if (!Finite(linearVelocity.sqrMagnitude))
		{
			hint = "Waiting for an aircraft speed reading.";
			return false;
		}
		if (linearVelocity.x * linearVelocity.x + linearVelocity.z * linearVelocity.z < 64f)
		{
			hint = "Build forward speed for the survey pass.";
			return false;
		}
		hint = "Recording. Hold this pass.";
		return true;
	}
}
