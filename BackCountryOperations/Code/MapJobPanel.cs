using System;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MachWorks.BackCountryOperations;

internal sealed class MapJobPanel : IDisposable
{
	private sealed class BushMapQuest : Quest
	{
		private readonly MapJobPanel panel;

		internal readonly int Index;

		internal BushMapQuest(MapJobPanel panel, int index, Airport site)
		{
			this.panel = panel;
			Index = index;
			questGiver = site;
			questID = "BackCountryMap" + index;
			questName = RoughStripScout.JobNames[index];
			initialized = true;
		}

		public override Vector3 GetCurrentMarkerPosition()
		{
			if (!panel.flight.HasMapTarget)
			{
				return panel.stripPosition;
			}
			return panel.flight.Target;
		}

		public override Vector3[] GetRelatedAirportLocations()
		{
			return new Vector3[1] { GetCurrentMarkerPosition() };
		}

		public override QuestStage GetCurrentStageDescription()
		{
			return new QuestStage(panel.flight.Status, panel.flight.TrackingStage);
		}

		protected override bool CheckCompletion()
		{
			return panel.flight.IsCompleted(questName);
		}
	}

	private static readonly string[] Briefings = new string[10] { "Fly through the inland checkpoint, then land and stop at Base.", "Fly through three inland checkpoints, then return to Base.", "Fly through three coastal checkpoints, then return to Base.", "Land and stop at Valley Strip, then fly back to Base.", "Load one crate at Base. Land on the grass runway at Valley Strip and unload in the outlined bay. Unlocks Utility flaps.", "Land at The Farm with wheeled gear, taxi slowly, then stop for three seconds. Unlocks balloon tires and upgraded brakes.", "Carry both crates together from Base to the marked Valley bay. Unlocks High-Lift flaps.", "Load a Runway Patch Kit at Base (10 space each). Both open repairs can be supplied in one trip with two kits. Park in the yellow SERVICE box at Wind.", "The culvert at Maplewood has split. Fly a Drainage Kit from Base to the marked bay so the crew can restore access.", "The crew has pulled the broken pump. Load it at Maplewood and park in the marked bay at Base." };

	private static MapJobPanel current;

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.runwaycontracts");

	private readonly SurveyFlight flight;

	private readonly Func<int, bool> acceptJob;

	private Map map;

	private AirportMapIcon valleyPin;

	private AirportData valleyPinData;

	private Airport site;

	private Airport hospital;

	private Airport wind;

	private Airport home;

	private Airport farm;

	private Airport valley;

	private RectTransform rows;

	private float stockHeight;

	private float nextMapLookup;

	private bool stripAvailable;

	private bool career;

	private bool laterReady;

	private CargoType freightCargo;

	private Vector3 stripPosition;

	private string rendered;

	private string error;

	private int failedJob = -1;

	private readonly RunwayMapCard runwayCard = new RunwayMapCard();

	internal bool Visible
	{
		get
		{
			if ((bool)map)
			{
				return map.isActiveAndEnabled;
			}
			return false;
		}
	}

	internal static bool TrackingValley
	{
		get
		{
			if ((bool)Singleton<QuestFeedbackManager>.Instance && Singleton<QuestFeedbackManager>.Instance.currentQuest is BushMapQuest bushMapQuest)
			{
				return RoughStripScout.IsFreightJob(bushMapQuest.Index);
			}
			return false;
		}
	}

	private static int RecoveryRow => Briefings.Length;

	private static int LightingRow => RecoveryRow + 1;

	private static int HospitalRepairRow => LightingRow + 1;

	internal MapJobPanel(SurveyFlight flight, Func<int, bool> acceptJob)
	{
		this.flight = flight;
		this.acceptJob = acceptJob;
		current = this;
		Patch(typeof(MapInspector), "SelectAirport", null, "AfterInspecting");
		Patch(typeof(AirportMapIcon), "OnPointerEnter", null, "InspectCompletedAirfield");
		Patch(typeof(MapInspector), "Disable", "AllowClose");
	}

	private void Patch(Type type, string method, string prefix = null, string postfix = null, string finalizer = null)
	{
		harmony.Patch(AccessTools.DeclaredMethod(type, method), (prefix == null) ? null : new HarmonyMethod(typeof(MapJobPanel), prefix), (postfix == null) ? null : new HarmonyMethod(typeof(MapJobPanel), postfix), null, (finalizer == null) ? null : new HarmonyMethod(typeof(MapJobPanel), finalizer), null);
	}

	internal void Update(bool stripReady, Vector3? stripCenter, bool isCareer, bool laterJobsReady, CargoType freight, Airport hospitalAirport, Airport windAirport)
	{
		stripAvailable = stripReady;
		freightCargo = freight;
		career = isCareer;
		laterReady = laterJobsReady;
		hospital = hospitalAirport;
		wind = windAirport;
		UpdateTracking();
		if (!Visible)
		{
			if (site != null)
			{
				CloseRows();
			}
			if (Time.unscaledTime < nextMapLookup)
			{
				return;
			}
			nextMapLookup = Time.unscaledTime + 0.35f;
			Map map = UnityEngine.Object.FindFirstObjectByType<Map>();
			if (!map || !map.inspector || !map.iconParent || !map.airportItemPrefab)
			{
				return;
			}
			if (map != this.map)
			{
				Reset(clearTracking: false);
				this.map = map;
			}
		}
		AirportManager instance = Singleton<AirportManager>.Instance;
		home = (instance ? instance.GetHomeBase() : null);
		farm = OpeningAirfields.Find(instance, OpeningAirfields.FarmPosition);
		stripPosition = stripCenter.GetValueOrDefault();
		if (!valleyPin && stripCenter.HasValue && career && laterReady)
		{
			BuildValleyPin();
		}
		bool flag = (bool)valleyPin && stripCenter.HasValue && career && laterReady && this.map.WorldPositionIsInsideMap(stripPosition) && (!this.map.useFogOfWar || !Singleton<FogOfWar>.Instance || Singleton<FogOfWar>.Instance.LocationDiscovered(stripPosition));
		if ((bool)valleyPin)
		{
			valleyPin.gameObject.SetActive(flag);
		}
		if (flag)
		{
			valleyPin.transform.localScale = Vector3.one * (6384f / this.map.zoom);
			valleyPin.transform.position = this.map.WorldToMapPosition(stripPosition);
		}
		if (site != null)
		{
			RenderRows();
			runwayCard.Update(this.map, site);
		}
	}

	private void BuildValleyPin()
	{
		valleyPinData = ScriptableObject.CreateInstance<AirportData>();
		valleyPinData.hideFlags = HideFlags.DontSave;
		valley = new Airport
		{
			airportName = "Valley Strip",
			data = valleyPinData
		};
		AccessTools.PropertySetter(typeof(Airport), "position").Invoke(valley, new object[1] { ValleyStrip.Center });
		GameObject gameObject = UnityEngine.Object.Instantiate(map.airportItemPrefab, map.iconParent, worldPositionStays: false);
		gameObject.name = "Valley Strip runway pin";
		gameObject.SetActive(value: false);
		valleyPin = gameObject.GetComponent<AirportMapIcon>();
		valleyPin.airport = valley;
		valleyPin.panel = map.inspector;
		Button component = gameObject.GetComponent<Button>();
		component.onClick = new Button.ButtonClickedEvent();
		component.onClick.AddListener(() =>
		{
			map.inspector.SelectAirport(valley);
		});
	}

	private bool IsActive(int index)
	{
		if (index < Briefings.Length && flight.Active)
		{
			return flight.JobName == RoughStripScout.JobNames[index];
		}
		return false;
	}

	private bool Offered(int index)
	{
		if (index != LightingRow && index != HospitalRepairRow)
		{
			if (index != RecoveryRow)
			{
				if (!IsActive(index))
				{
					if (RoughStripScout.ShowJob(index, career, laterReady))
					{
						if (RoughStripScout.IsFreightJob(index))
						{
							return !flight.IsCompleted(RoughStripScout.JobNames[index]);
						}
						return true;
					}
					return false;
				}
				return true;
			}
			if (career)
			{
				return RegionalRecovery.Available;
			}
			return false;
		}
		return career;
	}

	private Airport Host(int index)
	{
		if (IsActive(index) && flight.MapAirport != null)
		{
			return flight.MapAirport;
		}
		if (RoughStripScout.IsFreightJob(index))
		{
			if (!IsActive(index) || !flight.AwaitingPickup)
			{
				return valley;
			}
			return home;
		}
		return index switch
		{
			3 => valley, 
			5 => farm, 
			7 => wind, 
			_ => home, 
		};
	}

	private bool HasOffers(Airport airport)
	{
		for (int i = 0; i <= HospitalRepairRow; i++)
		{
			if (MatchesHost(i, airport) && Offered(i))
			{
				return true;
			}
		}
		return false;
	}

	private bool MatchesHost(int index, Airport airport)
	{
		if (airport == null)
		{
			return false;
		}
		if (index == LightingRow)
		{
			return ForestLightingUpgrades.ShowsCard(airport);
		}
		if (index == HospitalRepairRow)
		{
			return HospitalRunwayRepair.ShowsCard(airport);
		}
		if (index == RecoveryRow)
		{
			int pending = RegionalRecovery.Pending;
			if (pending < 0)
			{
				return false;
			}
			RegionalRecovery.Leg leg = RegionalRecovery.Legs[pending];
			if (!(airport.id == leg.Origin) && !(airport.id == leg.Destination))
			{
				if (RegionalRecovery.NeedsSurvey(pending))
				{
					return airport.id == "FarmDefaultContinentType";
				}
				return false;
			}
			return true;
		}
		if (index == 7)
		{
			if (airport != home)
			{
				return airport == wind;
			}
			return true;
		}
		if (RoughStripScout.IsFreightJob(index))
		{
			if (airport != home)
			{
				return airport == valley;
			}
			return true;
		}
		if (!TownContracts.IsTownJob(index))
		{
			return Host(index) == airport;
		}
		AirportManager instance = Singleton<AirportManager>.Instance;
		if (airport != TownContracts.Pickup(instance, index))
		{
			return airport == TownContracts.Destination(instance, index);
		}
		return true;
	}

	private string Blocked(int index)
	{
		if (index == 3 && !stripAvailable)
		{
			return "Awaiting runway clearance.";
		}
		if (RoughStripScout.IsFreightJob(index) && !freightCargo)
		{
			if (!stripAvailable)
			{
				return "Awaiting runway clearance.";
			}
			return "The cargo bay is still being surveyed.";
		}
		if (index == 7 && (hospital == null || wind == null))
		{
			return "Waiting for airport data.";
		}
		return null;
	}

	private string Describe(int index)
	{
		if (index == LightingRow)
		{
			return ForestLightingUpgrades.Describe(site);
		}
		if (index == HospitalRepairRow)
		{
			return HospitalRunwayRepair.Instructions;
		}
		if (index == RecoveryRow)
		{
			int pending = RegionalRecovery.Pending;
			return RegionalRecovery.Instructions(Singleton<AirportManager>.Instance, pending, RegionalRecovery.HasCargo(pending));
		}
		if (index == failedJob)
		{
			return error;
		}
		if (IsActive(index))
		{
			if (!flight.CargoActionQueued)
			{
				return flight.Status;
			}
			return "Close the map to finish the transfer.";
		}
		string text = Blocked(index) ?? Briefings[index];
		if (RoughStripScout.IsFreightJob(index) && (bool)freightCargo)
		{
			int num = RoughStripScout.FreightAmount(index);
			CargoInventory instance = Singleton<CargoInventory>.Instance;
			string text2 = (instance ? $" Free now: {Mathf.Max(0f, instance.MaxVolume - instance.CurrentVolume):0.#}." : "");
			return text + $" {num * freightCargo.cargoSpace:0.#} cargo space, {(float)num * freightCargo.weight:0.##} weight. Pays {ValleyFreightState.Reward(index)} coins." + text2;
		}
		if (TownContracts.IsTownJob(index))
		{
			CargoType cargoType = TownContracts.Cargo(Singleton<AirportManager>.Instance, index);
			if ((bool)cargoType)
			{
				text += $" {cargoType.weight:0.##} weight · {cargoType.cargoSpace} cargo space.";
			}
			return text + " Unlocks " + TownContracts.Reward(index) + ".";
		}
		if (index == 7)
		{
			if (WindRepairGuidance.HasKit)
			{
				return "Kit aboard. Follow the arrows to the amber SERVICE beacon at Wind and stop in the yellow box. A second kit can supply the Hospital when both repairs are open.";
			}
			CargoType cargoType2 = OpeningAirfields.MedicineTemplate(hospital);
			if ((bool)cargoType2)
			{
				CargoType cargoType3 = CampaignProgress.RepairCargo(cargoType2);
				if ((bool)cargoType3)
				{
					text += $" {cargoType3.weight:0.#} weight · {cargoType3.cargoSpace} cargo space.";
				}
			}
		}
		return text;
	}

	private string ActionFor(int index)
	{
		if (index == LightingRow)
		{
			if (!ForestLightingUpgrades.CanInstall(site))
			{
				return "";
			}
			return "Install lights";
		}
		if (index == HospitalRepairRow)
		{
			if (!HospitalRunwayRepair.Available)
			{
				return "";
			}
			return "Track";
		}
		if (index == RecoveryRow && RegionalRecovery.CanLoadShipment(site, RegionalRecovery.Pending))
		{
			return "Load shipment";
		}
		if (index == 7 || index == RecoveryRow)
		{
			return "Track";
		}
		if (TownContracts.IsTownJob(index))
		{
			if (!TownContracts.HasCargo(Singleton<AirportManager>.Instance, index))
			{
				return "";
			}
			return "Track";
		}
		if (IsActive(index))
		{
			if (!flight.CanLoad)
			{
				if (!flight.CanUnload)
				{
					return "Track";
				}
				return "Unload cargo";
			}
			return "Load cargo";
		}
		if (!flight.Active && Blocked(index) == null)
		{
			return "Start";
		}
		return "";
	}

	private static void AfterInspecting(MapInspector __instance, Airport __0)
	{
		MapJobPanel mapJobPanel = current;
		if (mapJobPanel != null && !mapJobPanel.Visible)
		{
			Map map = __instance.GetComponentInParent<Map>() ?? UnityEngine.Object.FindFirstObjectByType<Map>();
			if ((bool)map && map.isActiveAndEnabled && map.inspector == __instance && map != mapJobPanel.map)
			{
				mapJobPanel.Reset(clearTracking: false);
				mapJobPanel.map = map;
			}
		}
		if (mapJobPanel != null && mapJobPanel.Visible && !(__instance != mapJobPanel.map.inspector))
		{
			if (mapJobPanel.site != __0)
			{
				mapJobPanel.failedJob = -1;
				mapJobPanel.error = null;
			}
			mapJobPanel.site = __0;
			RectTransform rectTransform = (RectTransform)__instance.contractPanel.transform;
			mapJobPanel.stockHeight = rectTransform.sizeDelta.y;
			mapJobPanel.rendered = null;
			mapJobPanel.RenderRows();
			mapJobPanel.runwayCard.Update(mapJobPanel.map, __0);
		}
	}

	private static void InspectCompletedAirfield(AirportMapIcon __instance, GameObject ___completedCheckmark)
	{
		if (___completedCheckmark.activeInHierarchy && RunwayRatings.TryGet(__instance.airport, out var _))
		{
			__instance.panel.SelectAirport(__instance.airport);
		}
	}

	private static bool AllowClose(MapInspector __instance)
	{
		MapJobPanel mapJobPanel = current;
		if (mapJobPanel == null || !mapJobPanel.Visible || __instance != mapJobPanel.map.inspector || mapJobPanel.site == null)
		{
			return true;
		}
		if (mapJobPanel.HasOffers(mapJobPanel.site) || mapJobPanel.runwayCard.HasAction)
		{
			return false;
		}
		mapJobPanel.runwayCard.Clear();
		mapJobPanel.site = null;
		return true;
	}

	private void RenderRows()
	{
		ContractPanel contractPanel = map.inspector.contractPanel;
		RectTransform rectTransform = (RectTransform)contractPanel.transform;
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i <= HospitalRepairRow; i++)
		{
			if (MatchesHost(i, site) && Offered(i))
			{
				stringBuilder.Append(i).Append(Describe(i)).Append(ActionFor(i))
					.Append('\n');
			}
		}
		string text = stringBuilder.ToString();
		if (text == rendered)
		{
			return;
		}
		rendered = text;
		if ((bool)rows)
		{
			rows.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(rows.gameObject);
		}
		rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, stockHeight);
		if (text.Length == 0)
		{
			return;
		}
		CargoType[] cargoType = site.cargoType;
		float num = Mathf.Max((cargoType != null && cargoType.Length != 0) ? 114f : 62f, stockHeight - 8f);
		rows = Rect("Runway contracts", rectTransform, 16f, num, rectTransform.sizeDelta.x - 32f, 1f);
		rows.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
		float num2 = 0f;
		for (int j = 0; j <= HospitalRepairRow; j++)
		{
			if (!MatchesHost(j, site) || !Offered(j))
			{
				continue;
			}
			int index = j;
			RectTransform rectTransform2 = (RectTransform)UnityEngine.Object.Instantiate(contractPanel.childQuestPrefab, rows, worldPositionStays: false).transform;
			string name;
			if (j != LightingRow)
			{
				if (j == HospitalRepairRow)
				{
					name = "Repair the Hospital runway";
				}
				else
				{
					name = ((j == RecoveryRow) ? RegionalRecovery.Legs[RegionalRecovery.Pending].Title : RoughStripScout.JobNames[j]);
				}
			}
			else
			{
				name = ((site == home) ? "Runway lighting supplies" : "Runway lighting");
			}
			rectTransform2.name = name;
			WorkshopSettingsUi.Place(rectTransform2, 0f, num2, rows.sizeDelta.x, 82f);
			QuestChildUI component = rectTransform2.GetComponent<QuestChildUI>();
			component.enabled = false;
			component.checkbox.SetActive(value: false);
			component.reward.gameObject.SetActive(value: false);
			RawImage[] componentsInChildren = rectTransform2.GetComponentsInChildren<RawImage>(includeInactive: true);
			foreach (RawImage rawImage in componentsInChildren)
			{
				if (rawImage != component.icon)
				{
					rawImage.gameObject.SetActive(value: false);
				}
			}
			Texture texture = ContractIcon(j);
			component.icon.texture = texture;
			component.icon.gameObject.SetActive(texture);
			component.icon.raycastTarget = false;
			float num3 = (texture ? 72f : 14f);
			float num4 = rectTransform2.sizeDelta.x - num3 - 14f;
			component.header.text = ((j == 7) ? "Repair the runway" : rectTransform2.name);
			component.header.alignment = TextAlignmentOptions.MidlineLeft;
			component.header.enableAutoSizing = true;
			component.header.fontSizeMin = 16f;
			component.header.fontSizeMax = component.header.fontSize;
			WorkshopSettingsUi.Place(component.header.rectTransform, num3, 6f, num4, 34f);
			TMP_Text tMP_Text = Text(contractPanel.description, rectTransform2, Describe(j), num3, 40f, num4, 42f, 20f);
			float y = tMP_Text.GetPreferredValues(tMP_Text.text, num4, 0f).y;
			tMP_Text.rectTransform.sizeDelta = new Vector2(num4, y);
			string text2 = ActionFor(j);
			if (text2.Length > 0)
			{
				TMP_Text tMP_Text2 = Text(contractPanel.header, rectTransform2, text2, num3, 44f + y, num4, 22f, 18f);
				tMP_Text2.alignment = TextAlignmentOptions.Right;
				if (j == LightingRow)
				{
					Airport selectedAirport = site;
					float num5 = Mathf.Min(num4, tMP_Text2.GetPreferredValues(text2).x + 12f);
					WorkshopSettingsUi.Place(tMP_Text2.rectTransform, num3 + num4 - num5, 44f + y, num5, 22f);
					tMP_Text2.raycastTarget = true;
					Button button = tMP_Text2.gameObject.AddComponent<Button>();
					button.targetGraphic = tMP_Text2;
					button.onClick.AddListener(() =>
					{
						if (Visible && site == selectedAirport && ForestLightingUpgrades.TryInstall(selectedAirport))
						{
							RenderRows();
						}
					});
				}
				else
				{
					Button button2 = rectTransform2.gameObject.AddComponent<Button>();
					button2.targetGraphic = rectTransform2.GetComponent<Image>();
					button2.onClick.AddListener(() =>
					{
						Select(index);
					});
				}
			}
			float num6 = Mathf.Max(82f, 51f + y + ((text2.Length > 0) ? 25f : 0f));
			rectTransform2.sizeDelta = new Vector2(rectTransform2.sizeDelta.x, num6);
			num2 += num6 + 10f;
		}
		rows.sizeDelta = new Vector2(rows.sizeDelta.x, num2);
		rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, num + num2 + 12f);
	}

	private Texture ContractIcon(int index)
	{
		if (index == LightingRow)
		{
			return null;
		}
		if (index == HospitalRepairRow)
		{
			return OpeningAirfields.RepairCargo(Singleton<AirportManager>.Instance)?.icon;
		}
		if (index == RecoveryRow)
		{
			return CampaignProgress.RecoveryCargo(RegionalRecovery.Pending)?.icon;
		}
		if (index == 7)
		{
			return OpeningAirfields.RepairCargo(Singleton<AirportManager>.Instance)?.icon;
		}
		if (TownContracts.IsTownJob(index))
		{
			return TownContracts.Cargo(Singleton<AirportManager>.Instance, index)?.icon;
		}
		if (!RoughStripScout.IsFreightJob(index))
		{
			return null;
		}
		return freightCargo?.icon;
	}

	internal static RectTransform Rect(string name, Transform parent, float left, float top, float width, float height)
	{
		RectTransform component = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
		component.SetParent(parent, worldPositionStays: false);
		WorkshopSettingsUi.Place(component, left, top, width, height);
		return component;
	}

	internal static TMP_Text Text(TMP_Text native, Transform parent, string message, float left, float top, float width, float height, float size)
	{
		TextMeshProUGUI textMeshProUGUI = Rect("Contract text", parent, left, top, width, height).gameObject.AddComponent<TextMeshProUGUI>();
		textMeshProUGUI.font = native.font;
		textMeshProUGUI.fontSharedMaterial = native.fontSharedMaterial;
		textMeshProUGUI.color = native.color;
		textMeshProUGUI.fontSize = size;
		textMeshProUGUI.alignment = TextAlignmentOptions.TopLeft;
		textMeshProUGUI.text = message;
		textMeshProUGUI.raycastTarget = false;
		return textMeshProUGUI;
	}

	private void Select(int index)
	{
		if (index == HospitalRepairRow)
		{
			HospitalRunwayRepair.Track(Singleton<AirportManager>.Instance);
		}
		else if (index == RecoveryRow)
		{
			if (Offered(index) && !RegionalRecovery.TryLoadShipment(site, RegionalRecovery.Pending))
			{
				RegionalRecovery.Track(Singleton<AirportManager>.Instance, RegionalRecovery.Pending);
			}
		}
		else if (index == 7 && Offered(index))
		{
			WindRepairGuidance.Track(Singleton<AirportManager>.Instance, WindRepairGuidance.HasKit);
		}
		else
		{
			if (!Offered(index))
			{
				return;
			}
			if (TownContracts.IsTownJob(index))
			{
				TownContracts.Track(Singleton<AirportManager>.Instance, index);
				return;
			}
			failedJob = -1;
			if (IsActive(index))
			{
				flight.RequestCargoAction();
			}
			else if (!flight.Active && Blocked(index) == null && !acceptJob(index))
			{
				failedJob = index;
				error = flight.Status;
				RenderRows();
				return;
			}
			QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
			if (IsActive(index) && (bool)instance && (!(instance.currentQuest is BushMapQuest bushMapQuest) || bushMapQuest.Index != index))
			{
				instance.SelectQuest(new BushMapQuest(this, index, site));
			}
			RenderRows();
		}
	}

	private void UpdateTracking()
	{
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		int activeJob = ValleyFreightState.ActiveJob;
		if ((bool)instance && ValleyFreightState.RestoreMarker && RoughStripScout.IsFreightJob(activeJob) && IsActive(activeJob))
		{
			AirportManager instance2 = Singleton<AirportManager>.Instance;
			Airport airport = (instance2 ? instance2.GetHomeBase() : null);
			if (airport != null)
			{
				if (instance.currentQuest == null)
				{
					instance.SelectQuest(new BushMapQuest(this, activeJob, airport));
				}
				ValleyFreightState.RestoreMarker = false;
			}
		}
		if ((bool)instance && instance.currentQuest is BushMapQuest bushMapQuest && !IsActive(bushMapQuest.Index))
		{
			bushMapQuest.completed = flight.IsCompleted(bushMapQuest.questName);
			if (!bushMapQuest.completed)
			{
				instance.SelectQuest(bushMapQuest);
			}
		}
	}

	private void CloseRows()
	{
		runwayCard.Clear();
		MapInspector mapInspector = (map ? map.inspector : null);
		site = null;
		failedJob = -1;
		rendered = null;
		if ((bool)rows)
		{
			if ((bool)mapInspector)
			{
				RectTransform rectTransform = (RectTransform)mapInspector.contractPanel.transform;
				rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, stockHeight);
			}
			rows.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(rows.gameObject);
			rows = null;
		}
		if ((bool)mapInspector)
		{
			mapInspector.Disable();
		}
	}

	internal void Reset(bool clearTracking = true)
	{
		CloseRows();
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if (clearTracking && (bool)instance && instance.currentQuest is BushMapQuest quest)
		{
			instance.SelectQuest(quest);
		}
		if ((bool)valleyPin)
		{
			UnityEngine.Object.Destroy(valleyPin.gameObject);
		}
		if ((bool)valleyPinData)
		{
			UnityEngine.Object.Destroy(valleyPinData);
		}
		map = null;
	}

	public void Dispose()
	{
		Reset();
		harmony.UnpatchSelf();
		if (current == this)
		{
			current = null;
		}
	}
}
