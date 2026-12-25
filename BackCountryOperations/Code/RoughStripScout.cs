using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MachWorks.BackCountryOperations;

internal sealed class RoughStripScout : MonoBehaviour
{
	private const float HalfWidth = 12f;

	private const int Columns = 17;

	private const int Rows = 18;

	private const float SearchInterval = 2f;

	private const int CentersPerFrame = 3;

	private static readonly Vector3[] Headings = new Vector3[4]
	{
		Vector3.forward,
		Vector3.right,
		new Vector3(1f, 0f, 1f).normalized,
		new Vector3(-1f, 0f, 1f).normalized
	};

	private static readonly float[] HalfLengths = new float[2] { 65f, 50f };

	internal const int StripJob = 3;

	internal const int FreightJob = 4;

	internal const int GearFitJob = 5;

	internal const int LoadedFreightJob = 6;

	internal const int RepairJob = 7;

	internal const int MaplewoodDrainsJob = 8;

	internal const int PumpReturnJob = 9;

	internal static readonly string[] JobNames = new string[10] { "Inland Flyover", "Valley Recon", "Coastal Patrol", "Rough-Strip Survey", "Valley Supply Trial", "Gear Fit Check", "Loaded Short-Field Run", "Repair the Wind Farm Runway", "Clear the Maplewood drains", "Bring the worn pump home" };

	internal static readonly Vector3[][] Routes = new Vector3[8][]
	{
		new Vector3[1]
		{
			new Vector3(0f, 350f, 1000f)
		},
		new Vector3[3]
		{
			new Vector3(0f, 350f, 1000f),
			new Vector3(620f, 540f, 1650f),
			new Vector3(-550f, 540f, 1500f)
		},
		new Vector3[3]
		{
			new Vector3(0f, 180f, -850f),
			new Vector3(1050f, 260f, -1000f),
			new Vector3(1150f, 350f, -250f)
		},
		Array.Empty<Vector3>(),
		Array.Empty<Vector3>(),
		new Vector3[1]
		{
			new Vector3(1000f, 0f, 10000f)
		},
		Array.Empty<Vector3>(),
		Array.Empty<Vector3>()
	};

	private readonly List<MeshCollider> terrain = new List<MeshCollider>();

	private ManualLogSource logger;

	private WorldAsset surveyedWorld;

	private Vector3 lastSearchPosition;

	private float nextSearchTime;

	private int candidateIndex;

	private bool searched;

	private bool searching;

	private bool found;

	private Vector3 start;

	private Vector3 end;

	private Vector3 stripOffset;

	private float stripHalfLength;

	private int measuredFootprints;

	private int blockedFootprints;

	private SurveyFlight surveyFlight;

	private MapJobPanel mapJobs;

	private string saveFile;

	private int valleyCareerRevision;

	private GameManager game;

	private bool firstDeliveryComplete;

	private bool career;

	private ValleySiteReport bestSite;

	private int exportedBlockerCount = int.MaxValue;

	private ValleyStrip valleyScenery;

	private bool allowValley;

	private CargoType supplyCargo;

	private Airport hospital;

	private Airport wind;

	private bool restoreTownTracking;

	private bool scoutingLumbercamp;

	private bool lumbercampSurveyed;

	private Vector3 lumbercampOrigin;

	private Vector3 lastLumbercampPosition;

	private GUIStyle flightLabel;

	private readonly WindRepairGuidance windGuidance = new WindRepairGuidance();

	private ValleyStrip valley
	{
		get
		{
			if (!allowValley)
			{
				return null;
			}
			return valleyScenery;
		}
	}

	private bool SupportedWorld
	{
		get
		{
			if (surveyedWorld != null && surveyedWorld.name == "LocalizedVersion" && surveyedWorld.versionStartingFrom == 24 && game != null)
			{
				return !game.inMenu;
			}
			return false;
		}
	}

	private bool LaterJobsReady
	{
		get
		{
			if (firstDeliveryComplete)
			{
				if (!CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair))
				{
					return !CampaignProgress.Available;
				}
				return true;
			}
			return false;
		}
	}

	private bool CanFlyStrip
	{
		get
		{
			ValleyStrip valleyStrip = valley;
			if (valleyStrip != null && valleyStrip.Verified)
			{
				if (career)
				{
					return LaterJobsReady;
				}
				return true;
			}
			return false;
		}
	}

	private bool CanFlyFreight
	{
		get
		{
			if (career && LaterJobsReady)
			{
				ValleyStrip valleyStrip = valley;
				if (valleyStrip != null && valleyStrip.CargoBay.HasValue && supplyCargo != null && supplyCargo.cargoSpace > 0 && !supplyCargo.fragile)
				{
					return !supplyCargo.expires;
				}
			}
			return false;
		}
	}

	internal void Initialize(ManualLogSource source, bool valleyEnabled)
	{
		logger = source;
		allowValley = valleyEnabled;
		surveyFlight = new SurveyFlight(source);
		mapJobs = new MapJobPanel(surveyFlight, TryAcceptJob);
		valleyScenery = new ValleyStrip(source);
		if (valleyEnabled)
		{
			ValleyFreightState.ReceivingStrip = valleyScenery;
		}
	}

	private void Update()
	{
		Camera main = Camera.main;
		if (main == null)
		{
			return;
		}
		if (Time.unscaledTime >= nextSearchTime)
		{
			nextSearchTime = Time.unscaledTime + 2f;
			ContinentManager continentManager = UnityEngine.Object.FindFirstObjectByType<ContinentManager>();
			WorldAsset worldAsset = ((continentManager != null) ? continentManager.worldAsset : null);
			GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>();
			string text = ((gameManager != null) ? gameManager.currentSaveFile : null);
			if (worldAsset != surveyedWorld || gameManager != game || text != saveFile || valleyCareerRevision != ValleyFreightState.CareerRevision)
			{
				surveyedWorld = worldAsset;
				game = gameManager;
				saveFile = text;
				valleyCareerRevision = ValleyFreightState.CareerRevision;
				searched = false;
				found = false;
				searching = false;
				scoutingLumbercamp = false;
				lumbercampSurveyed = false;
				lastLumbercampPosition = Vector3.zero;
				terrain.Clear();
				firstDeliveryComplete = false;
				bestSite = null;
				supplyCargo = null;
				hospital = (wind = null);
				valleyScenery?.Dispose();
				exportedBlockerCount = int.MaxValue;
				surveyFlight.ClearCareer();
				windGuidance.Reset();
				HospitalRunwayRepair.Reset();
				RegionalRecovery.Reset();
				mapJobs.Reset();
				TownContracts.ClearTracking();
				restoreTownTracking = true;
			}
			career = game != null && game.gameModeData != null && !game.gameModeData.creativeMode && !game.gameModeData.disableAirports;
			if (SupportedWorld && career)
			{
				AirportManager airportManager = UnityEngine.Object.FindFirstObjectByType<AirportManager>();
				hospital = OpeningAirfields.Find(airportManager, OpeningAirfields.HospitalPosition);
				wind = OpeningAirfields.Find(airportManager, OpeningAirfields.WindPosition);
				WindFarmWorks.Prepare(wind);
				TownAirfieldWorks.Prepare(airportManager);
				DeliveryQuest deliveryQuest = HospitalMilestone.FindFirstDelivery(airportManager);
				if (deliveryQuest != null && deliveryQuest.completed && !firstDeliveryComplete)
				{
					logger.LogInfo("Battery delivery recognized from native Hospital quest " + deliveryQuest.questID + ".");
				}
				if (deliveryQuest != null)
				{
					firstDeliveryComplete = deliveryQuest.completed;
				}
				supplyCargo = ((allowValley && firstDeliveryComplete) ? CampaignProgress.ValleyCargo(deliveryQuest?.cargoType) : null);
			}
			Vector3 vector = main.transform.position - ValleyStrip.Center;
			PlaneContainer instance = Singleton<PlaneContainer>.Instance;
			bool flag = (bool)instance && (instance.transform.position - ValleyStrip.Center).sqrMagnitude < 2250000f;
			if (SupportedWorld && ((valleyScenery.Verified | flag) || vector.sqrMagnitude < 2250000f))
			{
				valleyScenery.Update();
				ValleyStrip valleyStrip = valley;
				if (valleyStrip != null && valleyStrip.Verified)
				{
					start = ValleyStrip.FirstEnd;
					end = ValleyStrip.SecondEnd;
					stripHalfLength = 50f;
					stripOffset = Vector3.right * 12f;
					found = true;
				}
			}
			Vector3 position = main.transform.position;
			position.y = 0f;
			if (allowValley && SupportedWorld && valley == null && !searching && !found && position.sqrMagnitude <= 12250000f && (!searched || (position - lastSearchPosition).sqrMagnitude >= 62500f))
			{
				lastSearchPosition = position;
				BeginSearch();
			}
		}
		if (!SupportedWorld)
		{
			return;
		}
		if (surveyFlight.Active && !mapJobs.Visible)
		{
			Keyboard current = Keyboard.current;
			if (current != null && current.backspaceKey.wasPressedThisFrame && (bool)Singleton<InputManager>.Instance && !Singleton<InputManager>.Instance.currentInputBlocker)
			{
				surveyFlight.Abandon();
			}
		}
		int activeJob = ValleyFreightState.ActiveJob;
		PlaneContainer instance2 = Singleton<PlaneContainer>.Instance;
		if (!surveyFlight.Active && IsFreightJob(activeJob) && (bool)supplyCargo && LaterJobsReady && (bool)instance2 && instance2.FlightModeInitialized && instance2.isActiveAndEnabled)
		{
			PlaneController component = instance2.GetComponent<PlaneController>();
			if ((object)component == null || !component.Exploded)
			{
				StartValleyFreight(activeJob, resume: true);
			}
		}
		surveyFlight.Update(start, end, stripHalfLength, 12f, valley);
		if (career && wind != null)
		{
			windGuidance.Update(wind, mapJobs.Visible);
		}
		if (career && wind != null && TryDeliverWindRepair(Singleton<PlaneContainer>.Instance, wind))
		{
			Singleton<QuestAdditionUI>.Instance?.DisplayText("Patch kit received. We'll start the runway repairs now.", MessageType.Misc);
			logger.LogInfo("Wind Farm runway repair crate delivered from Base.");
		}
		if (career)
		{
			HospitalRunwayRepair.Update(Singleton<PlaneContainer>.Instance, Singleton<AirportManager>.Instance, mapJobs.Visible);
		}
		if (career && LaterJobsReady)
		{
			UpdateTownDeliveries();
			RegionalRecovery.Update(Singleton<PlaneContainer>.Instance, Singleton<AirportManager>.Instance, mapJobs.Visible);
		}
		if (searching)
		{
			SearchBatch();
		}
	}

	internal static bool IsFreightJob(int index)
	{
		if (index != 4)
		{
			return index == 6;
		}
		return true;
	}

	private static ValleyProgress FreightMilestone(int index)
	{
		if (index != 6)
		{
			return ValleyProgress.FirstSupply;
		}
		return ValleyProgress.LoadedSupply;
	}

	internal static int FreightAmount(int index)
	{
		if (index != 6)
		{
			return 1;
		}
		return 2;
	}

	internal static bool ShowJob(int index, bool career, bool firstDeliveryComplete)
	{
		if (index != 7)
		{
			if (!IsFreightJob(index))
			{
				if (!TownContracts.IsTownJob(index))
				{
					if ((index == 5) & career & firstDeliveryComplete)
					{
						return !CampaignProgress.IsDone(ValleyProgress.FarmGearCheck);
					}
					return false;
				}
				if (career & firstDeliveryComplete)
				{
					return TownContracts.IsOffered(index);
				}
				return false;
			}
			if (career & firstDeliveryComplete)
			{
				return ValleyFreightState.IsNext(index);
			}
			return false;
		}
		if (career)
		{
			return OpeningAirfields.WindRepairOffered;
		}
		return false;
	}

	private void LateUpdate()
	{
		if (SupportedWorld)
		{
			MapJobPanel mapJobPanel = mapJobs;
			bool canFlyStrip = CanFlyStrip;
			Vector3? stripCenter;
			if (found)
			{
				stripCenter = (start + end) * 0.5f;
			}
			else
			{
				stripCenter = ((valley != null) ? new Vector3?(ValleyStrip.Center) : ((Vector3?)null));
			}
			mapJobPanel.Update(canFlyStrip, stripCenter, career, LaterJobsReady, CanFlyFreight ? supplyCargo : null, hospital, wind);
		}
	}

	private void OnDestroy()
	{
		if (ValleyFreightState.ReceivingStrip == valleyScenery)
		{
			ValleyFreightState.ReceivingStrip = null;
		}
		surveyFlight?.Clear();
		mapJobs?.Dispose();
		valleyScenery?.Dispose();
	}

	private bool TryAcceptJob(int selection)
	{
		if (selection == 7 || TownContracts.IsTownJob(selection) || !ShowJob(selection, career, LaterJobsReady) || surveyFlight.Active || (selection == 3 && !CanFlyStrip) || (IsFreightJob(selection) && (!CanFlyFreight || CampaignProgress.IsDone(FreightMilestone(selection)))) || (selection == 5 && (!career || !LaterJobsReady)))
		{
			return false;
		}
		if (IsFreightJob(selection))
		{
			return StartValleyFreight(selection, resume: false);
		}
		if (selection == 5)
		{
			return surveyFlight.Accept(JobNames[selection], Routes[selection], null, default, gearFitCheck: true, 1, ValleyProgress.FarmGearCheck);
		}
		return surveyFlight.Accept(JobNames[selection], Routes[selection]);
	}

	private bool StartValleyFreight(int job, bool resume)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		Airport airport = (instance ? instance.GetHomeBase() : null);
		if (airport != null)
		{
			return surveyFlight.Accept(JobNames[job], Routes[job], supplyCargo, valley?.CargoBay ?? ValleyStrip.Center, gearFitCheck: false, FreightAmount(job), FreightMilestone(job), airport, null, resume);
		}
		return false;
	}

	private void UpdateTownDeliveries()
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		AirportManager instance2 = Singleton<AirportManager>.Instance;
		if (restoreTownTracking && (bool)instance && instance.FlightModeInitialized && (bool)Singleton<QuestFeedbackManager>.Instance)
		{
			restoreTownTracking = false;
			if (Singleton<QuestFeedbackManager>.Instance.currentQuest == null && !TownContracts.Track(instance2, 8))
			{
				TownContracts.Track(instance2, 9);
			}
		}
		if (TownContracts.Deliver(instance, instance2, 8))
		{
			Singleton<QuestAdditionUI>.Instance?.DisplayText("Maplewood: The drain kit is here. We'll clear the ditch and grade the parking bay. Utility flaps are available in the workshop.", MessageType.Misc);
			logger.LogInfo("Maplewood drainage kit delivered. Utility flaps unlocked.");
		}
		if (TownContracts.Deliver(instance, instance2, 9))
		{
			Singleton<QuestAdditionUI>.Instance?.DisplayText("Base: The old pump is back in the shop. The high-lift flap drawings are ready in your workshop.", MessageType.Misc);
			logger.LogInfo("Worn pump returned to Base. High-Lift flaps unlocked.");
		}
		TownContracts.CheckTracking(instance2);
	}

	private static bool TryDeliverWindRepair(PlaneContainer plane, Airport wind)
	{
		if (!plane || !plane.FlightModeInitialized || Time.timeScale <= 0f || !OpeningAirfields.WindRepairOffered || (plane.transform.position - wind.position).sqrMagnitude > 22500f)
		{
			return false;
		}
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		CargoType cargoType = OpeningAirfields.RepairCargo(Singleton<AirportManager>.Instance);
		if (!instance || !cargoType || !OpeningAirfields.AtServiceBay(wind, plane.transform.position) || !plane.TryGetComponent<Rigidbody>(out var component) || component.linearVelocity.sqrMagnitude > 4f || !plane.IsGrounded())
		{
			return false;
		}
		int cargoCount = instance.GetCargoCount(cargoType);
		if (cargoCount == 0)
		{
			return false;
		}
		instance.RemoveCargo(cargoType, 1);
		if (instance.GetCargoCount(cargoType) != cargoCount - 1)
		{
			return false;
		}
		CampaignProgress.Complete(ValleyProgress.WindRunwayRepair);
		WindFarmWorks.RepairDelivered(wind);
		return true;
	}

	private void TryScoutLumbercamp(AirportManager airports)
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (!airports || !instance || !instance.FlightModeInitialized || searching || lumbercampSurveyed)
		{
			return;
		}
		Vector3 position = instance.transform.position;
		position.y = 0f;
		if ((position - lastLumbercampPosition).sqrMagnitude < 122500f)
		{
			return;
		}
		foreach (Airport airport in airports.airports)
		{
			if (airport?.data?.airportName != "The Lumbercamp")
			{
				continue;
			}
			lumbercampOrigin = airport.position;
			lumbercampOrigin.y = 0f;
			if (!((position - lumbercampOrigin).sqrMagnitude > 3422500f))
			{
				BeginSearch();
				scoutingLumbercamp = searching;
				if (searching)
				{
					lastLumbercampPosition = position;
				}
			}
			break;
		}
	}

	private void BeginSearch()
	{
		terrain.Clear();
		Terrain[] array = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
		for (int i = 0; i < array.Length; i++)
		{
			MeshCollider component = array[i].GetComponent<MeshCollider>();
			if (component != null && component.enabled && component.sharedMesh != null)
			{
				terrain.Add(component);
			}
		}
		candidateIndex = 0;
		measuredFootprints = 0;
		blockedFootprints = 0;
		bestSite = null;
		scoutingLumbercamp = false;
		searching = terrain.Count > 0;
		searched = searching;
	}

	private void SearchBatch()
	{
		for (int i = 0; i < 3 && candidateIndex < 306; i++, candidateIndex++)
		{
			int num = candidateIndex % 17;
			float x = (float)((num + 1) / 2) * ((num % 2 == 0) ? (-110f) : 110f);
			float z = 650f + (float)(candidateIndex / 17) * 110f;
			Vector3 vector = new Vector3(x, 0f, z);
			if (scoutingLumbercamp)
			{
				vector += lumbercampOrigin - Vector3.forward * 1650f;
				if ((vector - lumbercampOrigin).sqrMagnitude < 302500f)
				{
					continue;
				}
			}
			Vector3[] headings = Headings;
			foreach (Vector3 heading in headings)
			{
				float[] halfLengths = HalfLengths;
				foreach (float halfLength in halfLengths)
				{
					if (TryMeasure(vector, heading, halfLength))
					{
						if (!scoutingLumbercamp)
						{
							found = true;
						}
						FinishSearch();
						return;
					}
				}
			}
		}
		if (candidateIndex >= 306)
		{
			FinishSearch();
		}
	}

	private void FinishSearch()
	{
		searching = false;
		terrain.Clear();
		if (scoutingLumbercamp)
		{
			scoutingLumbercamp = false;
			if (bestSite != null && bestSite.BlockerCount == 0)
			{
				lumbercampSurveyed = bestSite.Write(logger, "lumbercamp");
			}
			else
			{
				logger.LogInfo($"Lumbercamp scout found no clear runway candidate in the loaded terrain. {measuredFootprints} checked footprints.");
			}
			return;
		}
		if (bestSite != null && bestSite.BlockerCount < exportedBlockerCount && bestSite.Write(logger))
		{
			exportedBlockerCount = bestSite.BlockerCount;
		}
		if (!found)
		{
			logger.LogInfo($"Rough strip survey found no candidate. {measuredFootprints} footprints passed the terrain checks, and {blockedFootprints} of those were obstructed.");
		}
	}

	private bool TryMeasure(Vector3 center, Vector3 heading, float halfLength)
	{
		Vector3 vector = Vector3.Cross(Vector3.up, heading);
		if (!TryGround(center - heading * halfLength, out var ground) || !TryGround(center + heading * halfLength, out var ground2) || Mathf.Abs(ground2.y - ground.y) > halfLength * 0.1f)
		{
			return false;
		}
		for (int i = 0; i <= 10; i++)
		{
			float t = (float)i / 10f;
			float num = Mathf.Lerp(ground.y, ground2.y, t);
			Vector3 vector2 = Vector3.Lerp(ground, ground2, t);
			for (int j = -1; j <= 1; j++)
			{
				if (!TryGround(vector2 + vector * ((float)j * 12f), out var ground3) || Mathf.Abs(ground3.y - num) > 2.5f)
				{
					return false;
				}
			}
		}
		measuredFootprints++;
		Vector3 center2 = Vector3.Lerp(ground, ground2, 0.5f) + Vector3.up * 4f;
		int num2 = 0;
		Collider[] array = Physics.OverlapBox(center2, new Vector3(12f, 9f, halfLength), Quaternion.LookRotation(heading), -5, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if ((!(collider is MeshCollider item) || !terrain.Contains(item)) && collider.GetComponentInParent<PlaneContainer>() == null)
			{
				num2++;
			}
		}
		if (scoutingLumbercamp && num2 == 0 && (!ApproachClear(ground, -heading) || !ApproachClear(ground2, heading)))
		{
			num2++;
		}
		if (bestSite == null || num2 < bestSite.BlockerCount)
		{
			bestSite = new ValleySiteReport(ground, ground2, halfLength * 2f, 24f, num2);
		}
		if (num2 > 0)
		{
			blockedFootprints++;
			return false;
		}
		if (scoutingLumbercamp)
		{
			return true;
		}
		start = ground;
		end = ground2;
		stripOffset = vector * 12f;
		stripHalfLength = halfLength;
		logger.LogInfo(FormattableString.Invariant($"Rough strip candidate: {2f * halfLength:F0} x 24; thresholds ({ground.x:F1}, {ground.y:F1}, {ground.z:F1}) and ({ground2.x:F1}, {ground2.y:F1}, {ground2.z:F1}); grade {100f * (ground2.y - ground.y) / (2f * halfLength):F1}%."));
		return true;
	}

	private bool ApproachClear(Vector3 threshold, Vector3 away)
	{
		for (int i = 30; i <= 150; i += 30)
		{
			Vector3 vector = threshold + away * i;
			float num = 3f + (float)i * 0.08f;
			if (!TryGround(vector, out var ground) || ground.y > threshold.y + num - 2f)
			{
				return false;
			}
			Collider[] array = Physics.OverlapBox(vector + Vector3.up * num, new Vector3(12f, 2f, 15f), Quaternion.LookRotation(away), -5, QueryTriggerInteraction.Ignore);
			foreach (Collider collider in array)
			{
				if ((!(collider is MeshCollider item) || !terrain.Contains(item)) && collider.GetComponentInParent<PlaneContainer>() == null)
				{
					return false;
				}
			}
		}
		return true;
	}

	private bool TryGround(Vector3 position, out Vector3 ground)
	{
		Ray ray = new Ray(new Vector3(position.x, 1500f, position.z), Vector3.down);
		foreach (MeshCollider item in terrain)
		{
			if (!(item == null) && item.enabled)
			{
				Bounds bounds = item.bounds;
				if (!(position.x < bounds.min.x) && !(position.x > bounds.max.x) && !(position.z < bounds.min.z) && !(position.z > bounds.max.z) && item.Raycast(ray, out var hitInfo, 1500f) && hitInfo.point.y >= 3f && hitInfo.normal.y >= 0.97f)
				{
					ground = hitInfo.point;
					return true;
				}
			}
		}
		ground = default;
		return false;
	}

	private void OnGUI()
	{
		if (!SupportedWorld || mapJobs.Visible || Event.current.type != EventType.Repaint)
		{
			return;
		}
		Camera main = Camera.main;
		if (main == null)
		{
			return;
		}
		if (!surveyFlight.Active && surveyFlight.ShowStatus)
		{
			float num = Mathf.Min(500f, (float)Screen.width - 24f);
			DrawFlightLabel(new Rect(((float)Screen.width - num) * 0.5f, 108f, num, 38f), surveyFlight.Status);
		}
		if (surveyFlight.Active && found && !surveyFlight.IsFreight && !surveyFlight.HasWaypoints && !surveyFlight.IsGearFitCheck)
		{
			ValleyStrip valleyStrip = valley;
			if (valleyStrip == null || !valleyStrip.Verified)
			{
				Vector3 vector = start + Vector3.up * 0.4f;
				Vector3 vector2 = end + Vector3.up * 0.4f;
				RunwayPreview.DrawLine(main, vector - stripOffset, vector2 - stripOffset, Color.green);
				RunwayPreview.DrawLine(main, vector + stripOffset, vector2 + stripOffset, Color.green);
				RunwayPreview.DrawLine(main, vector - stripOffset, vector + stripOffset, Color.green);
				RunwayPreview.DrawLine(main, vector2 - stripOffset, vector2 + stripOffset, Color.green);
			}
		}
	}

	private void DrawFlightLabel(Rect rect, string text)
	{
		if (flightLabel == null)
		{
			flightLabel = new GUIStyle(GUI.skin.label)
			{
				alignment = TextAnchor.MiddleCenter,
				fontSize = 13,
				wordWrap = true,
				padding = new RectOffset(12, 12, 0, 0)
			};
			flightLabel.normal.textColor = new Color(0.98f, 0.96f, 0.9f);
		}
		GUIContent content = new GUIContent(text);
		rect.height = Mathf.Max(rect.height, flightLabel.CalcHeight(content, rect.width));
		Color color = GUI.color;
		GUI.color = new Color(0.06f, 0.12f, 0.16f, 0.92f);
		GUI.DrawTexture(rect, Texture2D.whiteTexture);
		GUI.color = new Color(0.94f, 0.74f, 0.43f);
		GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), Texture2D.whiteTexture);
		GUI.color = color;
		GUI.Label(rect, content, flightLabel);
	}
}
