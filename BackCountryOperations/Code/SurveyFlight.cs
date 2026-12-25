using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MachWorks.BackCountryOperations;

internal sealed class SurveyFlight
{
	private enum Stage
	{
		Available,
		Pickup,
		Outbound,
		Return,
		Complete
	}

	private const float HoldSeconds = 3f;

	private const float SampleInterval = 0.2f;

	private readonly ManualLogSource logger;

	private PlaneContainer plane;

	private Vector3 previousPosition;

	private float nextSample;

	private float stoppedSince = -1f;

	private bool flewInbound;

	private Stage stage;

	private string jobName;

	private Vector3[] waypoints;

	private int waypointIndex;

	private float acceptedAt;

	private CargoType cargo;

	private int cargoUnits;

	private ValleyProgress freightMilestone;

	private Vector3 cargoBay;

	private Airport pickupAirport;

	private Airport arrivalAirport;

	private bool unloadRequested;

	private readonly HashSet<string> completedJobs = new HashSet<string>();

	private bool flewToFarm;

	private bool taxiedAtFarm;

	private float statusUntil;

	internal int TrackingStage
	{
		get
		{
			if (stage != Stage.Pickup)
			{
				if (!Returning)
				{
					return waypointIndex + 1;
				}
				return (waypoints?.Length ?? 0) + 2;
			}
			return 0;
		}
	}

	internal bool Returning => stage == Stage.Return;

	internal bool Active
	{
		get
		{
			if (stage != Stage.Pickup && stage != Stage.Outbound)
			{
				return stage == Stage.Return;
			}
			return true;
		}
	}

	internal Vector3 Target
	{
		get
		{
			if (!Returning)
			{
				if (stage != Stage.Pickup)
				{
					if (!IsFreight)
					{
						if (!HasWaypoints)
						{
							return ValleyStrip.Center;
						}
						return waypoints[waypointIndex];
					}
					return cargoBay;
				}
				return pickupAirport?.position ?? Vector3.zero;
			}
			return Vector3.zero;
		}
	}

	internal string TargetLabel
	{
		get
		{
			if (!Returning)
			{
				if (stage != Stage.Pickup)
				{
					if (!IsFreight)
					{
						if (!IsGearFitCheck)
						{
							if (!HasWaypoints)
							{
								return "Rough strip";
							}
							return $"Checkpoint {waypointIndex + 1}/{waypoints.Length}";
						}
						return "The Farm";
					}
					return ArrivalName;
				}
				return PickupName;
			}
			return "Base";
		}
	}

	internal bool IsFreight => cargo != null;

	internal bool IsGearFitCheck { get; private set; }

	internal bool HasMapTarget
	{
		get
		{
			if (!Returning && !HasWaypoints && !IsFreight)
			{
				return IsGearFitCheck;
			}
			return true;
		}
	}

	internal Airport MapAirport
	{
		get
		{
			if (stage != Stage.Pickup)
			{
				return arrivalAirport;
			}
			return pickupAirport;
		}
	}

	internal bool AwaitingPickup => stage == Stage.Pickup;

	private string PickupName => pickupAirport?.airportName ?? "Base";

	private string ArrivalName => arrivalAirport?.airportName ?? "Valley Strip";

	internal bool CanUnload { get; private set; }

	internal bool CanLoad { get; private set; }

	internal bool CargoActionQueued => unloadRequested;

	internal string JobName => jobName;

	internal bool ShowStatus
	{
		get
		{
			if (!Active)
			{
				return Time.unscaledTime < statusUntil;
			}
			return true;
		}
	}

	internal bool HasWaypoints
	{
		get
		{
			if (!IsGearFitCheck)
			{
				Vector3[] array = waypoints;
				if (array == null)
				{
					return false;
				}
				return array.Length != 0;
			}
			return false;
		}
	}

	internal string Status { get; private set; } = "Select a mission on the flight map.";

	internal SurveyFlight(ManualLogSource logger)
	{
		this.logger = logger;
	}

	internal bool IsCompleted(string name)
	{
		if (!completedJobs.Contains(name) && (!(name == RoughStripScout.JobNames[4]) || !CampaignProgress.IsDone(ValleyProgress.FirstSupply)))
		{
			if (name == RoughStripScout.JobNames[6])
			{
				return CampaignProgress.IsDone(ValleyProgress.LoadedSupply);
			}
			return false;
		}
		return true;
	}

	internal void Clear(bool discardCargo = false)
	{
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		if (discardCargo && (bool)cargo && (bool)instance)
		{
			int cargoCount = instance.GetCargoCount(cargo);
			if (cargoCount > 0)
			{
				instance.RemoveCargo(cargo, cargoCount);
			}
		}
		plane = null;
		stoppedSince = -1f;
		flewInbound = false;
		cargo = null;
		cargoUnits = 0;
		pickupAirport = (arrivalAirport = null);
		freightMilestone = ValleyProgress.None;
		unloadRequested = false;
		CanUnload = false;
		CanLoad = false;
		IsGearFitCheck = false;
		flewToFarm = false;
		taxiedAtFarm = false;
		statusUntil = 0f;
		stage = Stage.Available;
		Status = "Select a mission on the flight map.";
	}

	internal void ClearCareer()
	{
		Clear();
		completedJobs.Clear();
	}

	internal void Abandon()
	{
		if (Active)
		{
			logger.LogInfo(jobName + " abandoned.");
			if (IsFreight)
			{
				ValleyFreightState.End();
			}
			Clear(discardCargo: true);
			Status = "Job abandoned.";
			statusUntil = Time.unscaledTime + 7f;
		}
	}

	internal bool Accept(string name, Vector3[] route, CargoType freight = null, Vector3 bay = default(Vector3), bool gearFitCheck = false, int freightUnits = 1, ValleyProgress milestone = ValleyProgress.None, Airport pickup = null, Airport arrival = null, bool resume = false)
	{
		PlaneContainer planeContainer = Object.FindFirstObjectByType<PlaneContainer>();
		if (planeContainer == null || !planeContainer.FlightModeInitialized)
		{
			Status = "Enter flight mode before accepting a job.";
			return false;
		}
		if (gearFitCheck && planeContainer.GetComponentInChildren<Wheel>() == null)
		{
			Status = "Fit wheeled landing gear to accept Gear Fit Check.";
			statusUntil = Time.unscaledTime + 7f;
			return false;
		}
		Clear();
		plane = planeContainer;
		jobName = name;
		cargo = freight;
		cargoUnits = freightUnits;
		freightMilestone = milestone;
		cargoBay = bay;
		pickupAirport = pickup;
		arrivalAirport = arrival;
		IsGearFitCheck = gearFitCheck;
		waypoints = route;
		waypointIndex = 0;
		previousPosition = plane.transform.position;
		stage = (IsFreight ? Stage.Pickup : Stage.Outbound);
		if (IsFreight)
		{
			if (!resume)
			{
				ValleyFreightState.Begin((milestone == ValleyProgress.LoadedSupply) ? 6 : 4);
			}
			CargoInventory instance = Singleton<CargoInventory>.Instance;
			if ((bool)instance && instance.GetCargoCount(cargo) >= cargoUnits)
			{
				stage = Stage.Outbound;
			}
		}
		acceptedAt = Time.time;
		nextSample = Time.time + 0.2f;
		string status;
		if (IsFreight)
		{
			status = $"Park at {PickupName} and load {cargoUnits} × {cargo.GetCargoName()}.";
		}
		else if (IsGearFitCheck)
		{
			status = "Fly to The Farm, land, then taxi slowly and come to a stop.";
		}
		else
		{
			status = (HasWaypoints ? $"{jobName}. Fly through checkpoint 1 of {waypoints.Length}." : "Land at the marked strip and stop for three seconds.");
		}
		Status = status;
		if (IsFreight && stage == Stage.Pickup)
		{
			UpdateFreight(plane.transform.position, plane.GetComponent<Rigidbody>(), plane.IsGrounded(), null);
		}
		logger.LogInfo(jobName + " " + (resume ? "resumed" : "accepted") + ".");
		return true;
	}

	internal void Update(Vector3 start, Vector3 end, float halfLength, float halfWidth, ValleyStrip valley)
	{
		Keyboard current = Keyboard.current;
		if (current != null && current.f4Key.wasPressedThisFrame)
		{
			RequestCargoAction();
		}
		if (!Active || Time.time < nextSample || Time.timeScale <= 0f)
		{
			return;
		}
		nextSample = Time.time + 0.2f;
		if (!(plane == null) && plane.FlightModeInitialized && plane.isActiveAndEnabled)
		{
			PlaneController component = plane.GetComponent<PlaneController>();
			if ((object)component == null || !component.Exploded)
			{
				Vector3 position = plane.transform.position;
				if (!IsFreight && (position - previousPosition).sqrMagnitude > 40000f)
				{
					ResetFlight("aircraft position reset");
					return;
				}
				previousPosition = position;
				Rigidbody component2 = plane.GetComponent<Rigidbody>();
				bool flag = plane.IsGrounded();
				if (IsFreight)
				{
					UpdateFreight(position, component2, flag, valley);
					return;
				}
				if (IsGearFitCheck)
				{
					UpdateGearFit(position, component2, flag, Time.time);
					return;
				}
				if (stage == Stage.Return && !flag)
				{
					flewInbound = true;
				}
				if (stage == Stage.Outbound && HasWaypoints)
				{
					if (!flag && (position - Target).sqrMagnitude <= 14400f)
					{
						waypointIndex++;
						logger.LogInfo($"{jobName}: checkpoint {waypointIndex} of {waypoints.Length} verified.");
						if (waypointIndex == waypoints.Length)
						{
							flewInbound = true;
							stage = Stage.Return;
							Status = "Route recorded. Land on Base runway and stop.";
						}
						else
						{
							Status = $"{jobName}. Fly through checkpoint {waypointIndex + 1} of {waypoints.Length}.";
						}
					}
					return;
				}
				Vector3 vector = (start + end) * 0.5f;
				Vector3 vector2 = end - start;
				vector2.y = 0f;
				Vector3 normalized = vector2.normalized;
				Vector3 lhs = position - vector;
				bool flag2 = Mathf.Abs(Vector3.Dot(lhs, normalized)) <= halfLength && Mathf.Abs(Vector3.Dot(lhs, Vector3.Cross(Vector3.up, normalized))) <= halfWidth;
				bool flag3 = Mathf.Abs(position.x) <= 15f && Mathf.Abs(position.z) <= 225f;
				if (!((stage == Stage.Outbound) ? flag2 : (flewInbound & flag3)) || !flag || component2 == null || component2.linearVelocity.sqrMagnitude > 4f)
				{
					stoppedSince = -1f;
					return;
				}
				if (stoppedSince < 0f)
				{
					stoppedSince = Time.time;
				}
				if (!(Time.time - stoppedSince < 3f))
				{
					stoppedSince = -1f;
					if (stage == Stage.Outbound)
					{
						stage = Stage.Return;
						Status = "Survey recorded. Fly back, land on Base runway, and stop.";
						logger.LogInfo("Rough strip survey landing verified. Return to Base.");
					}
					else
					{
						Complete("Base");
					}
				}
				return;
			}
		}
		ResetFlight("aircraft changed or crashed");
	}

	private void UpdateGearFit(Vector3 position, Rigidbody body, bool grounded, float now)
	{
		if (!grounded)
		{
			flewToFarm = true;
		}
		Vector3 vector = position - Target;
		bool flag = vector.x * vector.x + vector.z * vector.z <= 14400f;
		if (!flewToFarm || !flag || !grounded || body == null)
		{
			stoppedSince = -1f;
			return;
		}
		if (body.linearVelocity.sqrMagnitude > 4f)
		{
			if (body.linearVelocity.sqrMagnitude <= 144f)
			{
				taxiedAtFarm = true;
			}
			stoppedSince = -1f;
			return;
		}
		if (!taxiedAtFarm)
		{
			Status = "At The Farm. Taxi slowly before stopping for the gear check.";
			return;
		}
		Status = "At The Farm. Hold a full stop for three seconds.";
		if (stoppedSince < 0f)
		{
			stoppedSince = now;
		}
		if (now - stoppedSince >= 3f)
		{
			Complete("The Farm");
		}
	}

	private void UpdateFreight(Vector3 position, Rigidbody body, bool grounded, ValleyStrip valley)
	{
		CanUnload = false;
		CanLoad = false;
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		if (!instance)
		{
			return;
		}
		int cargoCount = instance.GetCargoCount(cargo);
		bool flag = grounded && (bool)body && body.linearVelocity.sqrMagnitude <= 1f;
		if (stage == Stage.Pickup)
		{
			AirportManager instance2 = Singleton<AirportManager>.Instance;
			Airport airport = pickupAirport ?? (instance2 ? instance2.GetHomeBase() : null);
			if (!instance2 || airport == null || !((pickupAirport == null) ? AtBase(position, airport.position) : OpeningAirfields.AtAirport(pickupAirport, position)) || instance2.GetClosestAirport(position) != airport || !flag)
			{
				unloadRequested = false;
				Status = $"Park at {PickupName} to load {cargoUnits} × {cargo.GetCargoName()}.";
				return;
			}
			int num = cargoUnits - cargoCount;
			if (num > 0)
			{
				float num2 = Mathf.Max(0f, instance.CurrentVolume + (float)(cargo.cargoSpace * num) - instance.MaxVolume);
				CanLoad = num2 <= 0f && ValleyFreightState.CanLoadAtBase(instance);
				string status;
				if (!(num2 > 0f))
				{
					if (!CanLoad)
					{
						ValleyStrip receivingStrip = ValleyFreightState.ReceivingStrip;
						status = ((receivingStrip == null || !receivingStrip.CargoBay.HasValue) ? "Valley receiving is closed. Keep the order until the crew clears the bay." : "Park at Base and come to a full stop to load.");
					}
					else
					{
						status = $"Load {num} × {cargo.GetCargoName()} ({cargo.cargoSpace * num:0.#} space) from the map or press F4.";
					}
				}
				else
				{
					status = $"Free {num2:0.#} cargo space to load the shipment.";
				}
				Status = status;
				if (!CanLoad || !unloadRequested)
				{
					unloadRequested = false;
					return;
				}
				if (valley == null || !valley.FreightBayClear())
				{
					unloadRequested = false;
					CanLoad = false;
					Status = "Valley receiving is closed. Keep the order until the crew clears the bay.";
					return;
				}
				for (int i = 0; i < num; i++)
				{
					instance.AddCargo(cargo, i == 0);
				}
				if (instance.GetCargoCount(cargo) < cargoUnits)
				{
					unloadRequested = false;
					Status = "Cargo could not be loaded at " + PickupName + ".";
					return;
				}
			}
			CanLoad = false;
			unloadRequested = false;
			stage = Stage.Outbound;
			Status = "Fly to " + ArrivalName + " and park to unload.";
			logger.LogInfo($"{jobName}: verified {cargoUnits} × {cargo.GetCargoName()} onboard at {PickupName}.");
			return;
		}
		if (cargoCount < cargoUnits)
		{
			stage = Stage.Pickup;
			unloadRequested = false;
			Status = $"Cargo is missing. Return to {PickupName} for {cargoUnits - cargoCount} × {cargo.GetCargoName()}.";
			return;
		}
		Vector3? vector = valley?.CargoBay;
		if (!vector.HasValue)
		{
			unloadRequested = false;
			Status = (((position - ValleyStrip.Center).sqrMagnitude > 2250000f) ? "Fly toward Valley Strip. The crew will confirm the unloading bay on approach." : "Valley receiving is closed. Hold the freight until the strip and bay are clear.");
			return;
		}
		cargoBay = vector.Value;
		if (!AtArrival(position) || !flag)
		{
			unloadRequested = false;
			Status = "Fly to " + ArrivalName + " and park to unload.";
			return;
		}
		CanUnload = true;
		Status = "Parked at " + ArrivalName + ". Unload from the map or press F4.";
		if (!unloadRequested)
		{
			return;
		}
		unloadRequested = false;
		if (!Singleton<MoneyManager>.Instance || !valley.FreightBayClear() || CampaignProgress.IsDone(freightMilestone))
		{
			CanUnload = false;
			Status = "Hold the shipment. The crew cannot accept it here yet.";
			return;
		}
		instance.RemoveCargo(cargo, cargoUnits);
		if (instance.GetCargoCount(cargo) == cargoCount - cargoUnits)
		{
			CanUnload = false;
			Complete(ArrivalName);
		}
		else
		{
			Status = "Could not unload cargo. Try again while parked.";
		}
	}

	private bool AtArrival(Vector3 position)
	{
		if (arrivalAirport != null)
		{
			return OpeningAirfields.AtAirport(arrivalAirport, position);
		}
		if (Mathf.Abs(position.x - cargoBay.x) <= 6f && Mathf.Abs(position.z - cargoBay.z) <= 7f)
		{
			return Mathf.Abs(position.y - cargoBay.y) <= 5f;
		}
		return false;
	}

	private static bool AtBase(Vector3 position, Vector3 origin)
	{
		if (Mathf.Abs(position.x - origin.x) <= 100f)
		{
			return Mathf.Abs(position.z - origin.z) <= 250f;
		}
		return false;
	}

	internal bool RequestCargoAction()
	{
		if (!Active || (!CanUnload && !CanLoad) || unloadRequested)
		{
			return false;
		}
		unloadRequested = true;
		return true;
	}

	private void Complete(string location)
	{
		stage = Stage.Complete;
		completedJobs.Add(jobName);
		if (freightMilestone != ValleyProgress.None)
		{
			CampaignProgress.Complete(freightMilestone);
		}
		int num = Mathf.RoundToInt(Time.time - acceptedAt);
		string status;
		if (freightMilestone == ValleyProgress.FirstSupply)
		{
			status = "Valley supply delivered. Utility flaps unlocked.";
		}
		else
		{
			status = ((freightMilestone == ValleyProgress.LoadedSupply) ? "Loaded supply delivered. High-lift flaps unlocked." : $"{jobName} complete in {num / 60}:{num % 60:00}.");
		}
		Status = status;
		statusUntil = Time.unscaledTime + 10f;
		if (IsFreight)
		{
			int num2 = ValleyFreightState.Reward(ValleyFreightState.ActiveJob);
			ValleyFreightState.End();
			Singleton<MoneyManager>.Instance.ChangeMoneyAmount(num2);
			Status = ((freightMilestone == ValleyProgress.FirstSupply) ? $"Valley crew received the crate. {num2} coins paid. Utility flaps unlocked. The two-crate run is now on the map." : $"Valley crew received both crates. {num2} coins paid. High-Lift flaps unlocked.");
			Singleton<QuestAdditionUI>.Instance?.DisplayText(Status, MessageType.Misc);
			statusUntil = 0f;
		}
		if (freightMilestone == ValleyProgress.FarmGearCheck)
		{
			Status = "Gear check passed. Balloon tires and upgraded brakes unlocked.";
			statusUntil = 0f;
			Singleton<QuestAdditionUI>.Instance?.DisplayText("Farm ground crew. Gear check passed. Balloon tires and upgraded brakes are available in the workshop.", MessageType.Misc);
		}
		logger.LogInfo($"{jobName} completed at {location} in {num} seconds.");
	}

	private void ResetFlight(string reason)
	{
		Clear();
		Status = "Survey interrupted. Select the mission pin to try again.";
		statusUntil = Time.unscaledTime + 7f;
		logger.LogInfo("Rough strip survey flight reset: " + reason + ".");
	}
}
