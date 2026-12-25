using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class CampaignProgress : IDisposable
{
	private enum RepairRoute
	{
		None = 0,
		Wind = 0x10000000,
		Hospital = 0x20000000
	}

	internal const string RepairCargoName = "Runway Patch Kit";

	internal const int PatchKitSpace = 10;

	private const int CarryingLightingSystem = 4;

	private const int CarryingPatchKit = 256;

	private const int CarryingDrainageKit = 512;

	private const int CarryingWornPump = 1024;

	private const int CarryingReliefCargo = 67108864;

	private const int CarryingBlankSurvey = 8;

	private RepairRoute pendingRepairRoute;

	private static readonly AccessTools.FieldRef<CargoInventory, Dictionary<CargoType, int>> InventoryEntries = AccessTools.FieldRefAccess<CargoInventory, Dictionary<CargoType, int>>("currentCargo");

	private static readonly AccessTools.FieldRef<CargoInventory, float> InventoryVolume = AccessTools.FieldRefAccess<CargoInventory, float>("<CurrentVolume>k__BackingField");

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.valleycareer");

	private readonly ManualLogSource log;

	private static CampaignProgress current;

	private ValleyProgress completed;

	private HospitalWork hospitalWorks;

	private CargoType valleyCargo;

	private CargoType repairSupplies;

	private CargoType drainageKit;

	private CargoType wornPump;

	private CargoType lightingSystem;

	private readonly CargoType[] recoveryCargo = new CargoType[RegionalRecovery.Legs.Length];

	private readonly CargoType[] upgradeCargo = new CargoType[RunwayUpgrades.CargoNames.Length];

	private Texture2D repairIcon;

	internal static bool Available => current != null;

	internal static bool HasPatchKit
	{
		get
		{
			if (current != null && (bool)current.repairSupplies && (bool)Singleton<CargoInventory>.Instance)
			{
				return Singleton<CargoInventory>.Instance.GetCargoCount(current.repairSupplies) > 0;
			}
			return false;
		}
	}

	internal static HospitalWork HospitalWorks => current?.hospitalWorks ?? HospitalWork.None;

	internal static bool CanFitFarmGear
	{
		get
		{
			if (UsesBlueprints())
			{
				return IsDone(ValleyProgress.FarmGearCheck);
			}
			return true;
		}
	}

	internal CampaignProgress(ManualLogSource log)
	{
		this.log = log;
		try
		{
			harmony.Patch(AccessTools.DeclaredMethod(typeof(GameManager), "StartGame"), new HarmonyMethod(typeof(CampaignProgress), "NewCareer"));
			harmony.Patch(AccessTools.DeclaredMethod(typeof(PersistentStorage), "Save", new Type[1] { typeof(string) }), null, new HarmonyMethod(typeof(CampaignProgress), "Save"));
			harmony.Patch(AccessTools.DeclaredMethod(typeof(PersistentStorage), "Load", new Type[1] { typeof(string) }), null, new HarmonyMethod(typeof(CampaignProgress), "Load"));
			harmony.Patch(AccessTools.DeclaredMethod(typeof(CargoInventory), "Save"), new HarmonyMethod(typeof(CampaignProgress), "SaveStockCargo"));
			harmony.Patch(AccessTools.DeclaredMethod(typeof(CargoInventoryUI), "Update"), new HarmonyMethod(typeof(CampaignProgress), "ShowCargoOffers"), null, null, new HarmonyMethod(typeof(CampaignProgress), "RestoreAirportCargo"), null);
			harmony.Patch(AccessTools.DeclaredMethod(typeof(AirportInspector), "SetAirport"), new HarmonyMethod(typeof(CampaignProgress), "ShowMissionCargoButton"), null, null, new HarmonyMethod(typeof(CampaignProgress), "RestoreAirportCargo"), null);
			harmony.Patch(AccessTools.DeclaredMethod(typeof(CargoInventory), "AddCargo"), new HarmonyMethod(typeof(CampaignProgress), "AllowMissionPickup"), transpiler: new HarmonyMethod(typeof(CampaignProgress), "AllowReliefConsignment"), postfix: new HarmonyMethod(typeof(CampaignProgress), "TrackMissionPickup"));
			current = this;
		}
		catch (Exception ex)
		{
			harmony.UnpatchSelf();
			log.LogWarning("Campaign integration could not initialize: " + ex.Message);
		}
	}

	internal static bool IsDone(ValleyProgress milestone)
	{
		if (current != null && milestone != ValleyProgress.None)
		{
			return (current.completed & milestone) == milestone;
		}
		return false;
	}

	internal static void RecordHospitalWork(HospitalWork work)
	{
		if (current != null)
		{
			current.hospitalWorks |= work;
		}
	}

	internal static bool RestoreRepairTracking(AirportManager airports, QuestFeedbackManager feedback)
	{
		if (current == null || current.pendingRepairRoute == RepairRoute.None)
		{
			return true;
		}
		if (!airports || !Singleton<StoryState>.Instance || HospitalMilestone.FindFirstDelivery(airports) == null)
		{
			return false;
		}
		RepairRoute repairRoute = current.pendingRepairRoute;
		current.pendingRepairRoute = RepairRoute.None;
		if (feedback.currentQuest == null || HospitalRunwayRepair.IsTracked || WindRepairGuidance.IsTracked)
		{
			if (repairRoute == RepairRoute.Hospital)
			{
				HospitalRunwayRepair.Track(airports);
			}
			if (repairRoute == RepairRoute.Wind)
			{
				WindRepairGuidance.Track(airports, HasPatchKit);
			}
		}
		return true;
	}

	private RepairRoute TrackedRepair()
	{
		QuestFeedbackManager instance = Singleton<QuestFeedbackManager>.Instance;
		if (!instance || instance.currentQuest == null)
		{
			return pendingRepairRoute;
		}
		if (HospitalRunwayRepair.IsTracked)
		{
			return RepairRoute.Hospital;
		}
		if (!WindRepairGuidance.IsTracked)
		{
			return RepairRoute.None;
		}
		return RepairRoute.Wind;
	}

	private static void ShowCargoOffers(bool ___airportUI, out (Airport Airport, CargoType[] Stock) __state)
	{
		__state = default;
		if (!___airportUI || !OpeningAirfields.CareerOpening)
		{
			return;
		}
		AirportManager instance = Singleton<AirportManager>.Instance;
		PlaneContainer instance2 = Singleton<PlaneContainer>.Instance;
		if ((bool)instance && (bool)instance2)
		{
			Airport closestAirport = instance.GetClosestAirport(instance2.transform.position);
			if (closestAirport?.flatnessObject != null && instance2.IsAtAirport(closestAirport) && OpeningAirfields.AtAirport(closestAirport, instance2.transform.position))
			{
				__state = AddMissionOffer(instance, closestAirport);
			}
		}
	}

	private static void ShowMissionCargoButton(Airport __0, out (Airport Airport, CargoType[] Stock) __state)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		__state = (((bool)instance && __0 != null && OpeningAirfields.CareerOpening) ? AddMissionOffer(instance, __0) : default((Airport, CargoType[])));
	}

	private static (Airport Airport, CargoType[] Stock) AddMissionOffer(AirportManager manager, Airport airport)
	{
		CargoType item = null;
		bool flag = airport == manager.GetHomeBase();
		if (flag)
		{
			if (TownContracts.IsOffered(8))
			{
				item = TownContracts.Cargo(manager, 8);
			}
		}
		else if (OpeningAirfields.Matches(airport, TownContracts.MaplewoodPosition) && TownContracts.IsOffered(9))
		{
			item = TownContracts.Cargo(manager, 9);
		}
		CargoInventory inventory = Singleton<CargoInventory>.Instance;
		if (!inventory)
		{
			return default;
		}
		CargoType[] cargoType = airport.cargoType;
		if (flag && ForestLightingUpgrades.SuppliesAvailable)
		{
			Offer(LightingCargo());
		}
		for (int i = 0; i < RunwayUpgrades.CargoNames.Length; i++)
		{
			if (RunwayUpgrades.Offers(airport, i))
			{
				Offer(UpgradeCargo(i));
			}
		}
		if (RegionalRecovery.Available)
		{
			int pending = RegionalRecovery.Pending;
			if (airport.id == RegionalRecovery.Legs[pending].Origin)
			{
				Offer(RecoveryCargo(pending));
			}
		}
		Offer(item);
		if (flag)
		{
			int openRepairOrders = OpeningAirfields.OpenRepairOrders;
			if (openRepairOrders > 0)
			{
				Offer(OpeningAirfields.RepairCargo(manager), openRepairOrders);
			}
		}
		if (airport.cargoType != cargoType)
		{
			return (Airport: airport, Stock: cargoType);
		}
		return default;
		void Offer(CargoType cargoType2, int orderLimit = 1)
		{
			if ((bool)cargoType2 && inventory.GetCargoCount(cargoType2) < orderLimit)
			{
				CargoType[] cargoType3 = airport.cargoType;
				if (cargoType3 == null || Array.IndexOf(cargoType3, cargoType2) < 0)
				{
					CargoType[] array = new CargoType[(cargoType3?.Length ?? 0) + 1];
					array[0] = cargoType2;
					cargoType3?.CopyTo(array, 1);
					airport.cargoType = array;
				}
			}
		}
	}

	private static void RestoreAirportCargo((Airport Airport, CargoType[] Stock) __state)
	{
		if (__state.Airport != null)
		{
			__state.Airport.cargoType = __state.Stock;
		}
	}

	private static bool AllowMissionPickup(CargoInventory __instance, CargoType __0)
	{
		if (!__0 || current == null)
		{
			return true;
		}
		if (__0 == current.valleyCargo)
		{
			return ValleyFreightState.CanLoadAtBase(__instance);
		}
		int num = Array.IndexOf(current.upgradeCargo, __0);
		if (num >= 0)
		{
			AirportManager instance = Singleton<AirportManager>.Instance;
			PlaneContainer instance2 = Singleton<PlaneContainer>.Instance;
			Airport airport = (((bool)instance && (bool)instance2) ? instance.GetClosestAirport(instance2.transform.position) : null);
			if (airport?.flatnessObject != null && instance2.IsAtAirport(airport) && __instance.GetCargoCount(__0) == 0)
			{
				return RunwayUpgrades.Offers(airport, num);
			}
			return false;
		}
		if (__0 == current.lightingSystem)
		{
			AirportManager instance3 = Singleton<AirportManager>.Instance;
			PlaneContainer instance4 = Singleton<PlaneContainer>.Instance;
			Airport airport2 = (instance3 ? instance3.GetHomeBase() : null);
			if (ForestLightingUpgrades.SuppliesAvailable && __instance.GetCargoCount(__0) == 0 && (bool)instance4 && airport2?.flatnessObject != null && OpeningAirfields.AtAirport(airport2, instance4.transform.position))
			{
				return instance4.IsAtAirport(airport2);
			}
			return false;
		}
		bool flag = __0 == current.repairSupplies;
		int num2 = TownPickupIndex(__0);
		int num3 = Array.IndexOf(current.recoveryCargo, __0);
		if (num3 >= 0)
		{
			PlaneContainer instance5 = Singleton<PlaneContainer>.Instance;
			AirportManager instance6 = Singleton<AirportManager>.Instance;
			Airport airport3 = (((bool)instance6 && (bool)instance5) ? instance6.GetClosestAirport(instance5.transform.position) : null);
			if (RegionalRecovery.Available && num3 == RegionalRecovery.Pending && __instance.GetCargoCount(__0) == 0 && airport3?.flatnessObject != null && airport3.id == RegionalRecovery.Legs[num3].Origin)
			{
				return instance5.IsAtAirport(airport3);
			}
			return false;
		}
		if (!flag && num2 < 0)
		{
			return true;
		}
		int num4 = ((!flag) ? 1 : OpeningAirfields.OpenRepairOrders);
		if (!OpeningAirfields.CareerOpening || __instance.GetCargoCount(__0) >= num4 || (flag && __instance.CurrentVolume + (float)__0.cargoSpace > __instance.MaxVolume) || (!flag && !TownContracts.IsOffered(num2)))
		{
			return false;
		}
		PlaneContainer instance7 = Singleton<PlaneContainer>.Instance;
		AirportManager instance8 = Singleton<AirportManager>.Instance;
		Airport airport4;
		if ((bool)instance8)
		{
			airport4 = (flag ? instance8.GetHomeBase() : TownContracts.Pickup(instance8, num2));
		}
		else
		{
			airport4 = null;
		}
		if (airport4?.flatnessObject != null && (bool)instance7 && OpeningAirfields.AtAirport(airport4, instance7.transform.position))
		{
			return instance7.IsAtAirport(airport4);
		}
		return false;
	}

	private static int TownPickupIndex(CargoType cargo)
	{
		if (current != null && (bool)cargo)
		{
			if (!(cargo == current.drainageKit))
			{
				if (!(cargo == current.wornPump))
				{
					return -1;
				}
				return 9;
			}
			return 8;
		}
		return -1;
	}

	private static IEnumerable<CodeInstruction> AllowReliefConsignment(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo stockGate = AccessTools.DeclaredMethod(typeof(Airport), "CargoUnlocked");
		MethodInfo cargoGate = AccessTools.DeclaredMethod(typeof(CampaignProgress), "CargoAvailable");
		foreach (CodeInstruction instruction in instructions)
		{
			if (!instruction.Calls(stockGate))
			{
				yield return instruction;
				continue;
			}
			yield return new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(instruction);
			yield return new CodeInstruction(OpCodes.Call, cargoGate);
		}
	}

	private static bool CargoAvailable(Airport airport, CargoType cargo)
	{
		if (airport.CargoUnlocked())
		{
			return true;
		}
		if (current == null || !cargo)
		{
			return false;
		}
		if (cargo == current.valleyCargo)
		{
			if ((bool)Singleton<AirportManager>.Instance && airport == Singleton<AirportManager>.Instance.GetHomeBase())
			{
				return ValleyFreightState.CanLoadAtBase(Singleton<CargoInventory>.Instance);
			}
			return false;
		}
		if (cargo == current.repairSupplies)
		{
			if ((bool)Singleton<AirportManager>.Instance && airport == Singleton<AirportManager>.Instance.GetHomeBase())
			{
				return OpeningAirfields.PatchKitAvailable;
			}
			return false;
		}
		int num = Array.IndexOf(current.upgradeCargo, cargo);
		if (num >= 0)
		{
			return RunwayUpgrades.Offers(airport, num);
		}
		int num2 = Array.IndexOf(current.recoveryCargo, cargo);
		if (num2 >= 0 && airport.id == RegionalRecovery.Legs[num2].Origin && RegionalRecovery.Available)
		{
			return RegionalRecovery.Pending == num2;
		}
		return false;
	}

	private static void TrackMissionPickup(CargoInventory __instance, CargoType __0, bool __runOriginal)
	{
		if (__runOriginal && current != null && (bool)__0 && __instance.GetCargoCount(__0) > 0)
		{
			int num = Array.IndexOf(current.recoveryCargo, __0);
			if (num >= 0)
			{
				RegionalRecovery.Track(Singleton<AirportManager>.Instance, num);
			}
		}
		if (__runOriginal && current != null && (bool)__0 && __0 == current.repairSupplies && __instance.GetCargoCount(__0) == 1)
		{
			if (HospitalRunwayRepair.IsTracked || !OpeningAirfields.WindRepairOffered)
			{
				HospitalRunwayRepair.Track(Singleton<AirportManager>.Instance);
			}
			else
			{
				WindRepairGuidance.Track(Singleton<AirportManager>.Instance, delivering: true);
			}
		}
		int num2 = TownPickupIndex(__0);
		if (__runOriginal && num2 >= 0 && __instance.GetCargoCount(__0) == 1 && TownContracts.IsOffered(num2))
		{
			TownContracts.Track(Singleton<AirportManager>.Instance, num2);
		}
	}

	internal static void Complete(ValleyProgress milestone)
	{
		if (current != null)
		{
			current.completed |= milestone;
		}
	}

	internal static CargoType ValleyCargo(CargoType template)
	{
		if (current == null || !template)
		{
			return null;
		}
		if (!current.valleyCargo)
		{
			current.valleyCargo = MakeCargo(template, "Valley supplies", 1f);
			current.valleyCargo.cargoSpace = 10;
		}
		return current.valleyCargo;
	}

	internal static CargoType RepairCargo(CargoType template)
	{
		if (current == null || !template)
		{
			return null;
		}
		if (!current.repairSupplies)
		{
			current.repairSupplies = MakeCargo(template, "Runway Patch Kit", 3f);
			current.repairSupplies.name = "Runway Patch Kit";
			current.repairSupplies.cargoSpace = 10;
			current.repairIcon = LoadRepairIcon();
			if ((bool)current.repairIcon)
			{
				current.repairSupplies.icon = current.repairIcon;
			}
		}
		return current.repairSupplies;
	}

	internal static CargoType TownCargo(CargoType template, bool drainage)
	{
		if (current == null || !template)
		{
			return null;
		}
		ref CargoType reference = ref drainage ? ref current.drainageKit : ref current.wornPump;
		if (!reference)
		{
			string name = (drainage ? "Drainage Kit" : "Worn Pump");
			reference = MakeCargo(template, name, drainage ? 0.8f : 2.5f);
			reference.name = name;
			reference.cargoSpace = 15;
		}
		return reference;
	}

	internal static CargoType LightingCargo()
	{
		if (current == null)
		{
			return null;
		}
		if (!current.lightingSystem)
		{
			current.lightingSystem = CreateWorkshopCargo("Runway Lighting System");
		}
		return current.lightingSystem;
	}

	internal static CargoType RecoveryCargo(int index)
	{
		if (current == null || index < 0 || index >= current.recoveryCargo.Length)
		{
			return null;
		}
		if (!current.recoveryCargo[index])
		{
			current.recoveryCargo[index] = CreateWorkshopCargo(RegionalRecovery.Legs[index].CargoName);
		}
		return current.recoveryCargo[index];
	}

	internal static CargoType UpgradeCargo(int index)
	{
		if (current == null || index < 0 || index >= current.upgradeCargo.Length)
		{
			return null;
		}
		if (!current.upgradeCargo[index])
		{
			CargoType cargoType = CreateWorkshopCargo(RunwayUpgrades.CargoNames[index]);
			if (!cargoType)
			{
				return null;
			}
			cargoType.weight = RunwayUpgrades.CargoWeight(index);
			if (index >= 4)
			{
				cargoType.cargoSpace = 25;
			}
			current.upgradeCargo[index] = cargoType;
		}
		return current.upgradeCargo[index];
	}

	private static CargoType CreateWorkshopCargo(string name)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		if (!instance || instance.allCargoTypes == null)
		{
			return null;
		}
		CargoType[] allCargoTypes = instance.allCargoTypes;
		foreach (CargoType cargoType in allCargoTypes)
		{
			if ((bool)cargoType && cargoType.name == "Tools")
			{
				CargoType cargoType2 = MakeCargo(cargoType, name, 1f);
				cargoType2.name = name;
				cargoType2.cargoSpace = 10;
				return cargoType2;
			}
		}
		return null;
	}

	private static Texture2D LoadRepairIcon()
	{
		using Stream stream = typeof(CampaignProgress).Assembly.GetManifestResourceStream("BackCountryOperations.RunwayPatchKit.png");
		if (stream == null)
		{
			return null;
		}
		using MemoryStream memoryStream = new MemoryStream();
		stream.CopyTo(memoryStream);
		Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false)
		{
			name = "Runway Patch Kit",
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp
		};
		if (texture2D.LoadImage(memoryStream.ToArray(), markNonReadable: true))
		{
			return texture2D;
		}
		UnityEngine.Object.Destroy(texture2D);
		return null;
	}

	private static CargoType MakeCargo(CargoType template, string name, float mass)
	{
		CargoType cargoType = UnityEngine.Object.Instantiate(template);
		cargoType.name = "BackCountry " + name;
		cargoType.cargoName = name;
		cargoType.weight *= mass;
		cargoType.basePrice = 0f;
		cargoType.fragile = false;
		cargoType.expires = false;
		cargoType.hideFlags = HideFlags.DontSave;
		return cargoType;
	}

	private static bool SaveStockCargo(CargoInventory __instance, GameDataWriter __0)
	{
		if (current == null)
		{
			return true;
		}
		Dictionary<CargoType, int> stock = __instance.GetCurrentCargo();
		float volume = 0f;
		bool flag = RemoveReserved(current.valleyCargo);
		flag |= RemoveReserved(current.repairSupplies);
		flag |= RemoveReserved(current.drainageKit);
		flag |= RemoveReserved(current.wornPump);
		flag |= RemoveReserved(current.lightingSystem);
		CargoType[] array = current.recoveryCargo;
		foreach (CargoType cargo in array)
		{
			flag |= RemoveReserved(cargo);
		}
		array = current.upgradeCargo;
		foreach (CargoType cargo2 in array)
		{
			flag |= RemoveReserved(cargo2);
		}
		if (!flag)
		{
			return true;
		}
		__0.Write(stock.Count);
		__0.Write(Mathf.Max(0f, __instance.CurrentVolume - volume));
		foreach (KeyValuePair<CargoType, int> item in stock)
		{
			__0.Write(Singleton<AirportManager>.Instance.CargoTypeToIndex(item.Key));
			__0.Write(item.Value);
		}
		return false;
		bool RemoveReserved(CargoType cargoType)
		{
			if (!cargoType || !stock.TryGetValue(cargoType, out var value))
			{
				return false;
			}
			stock.Remove(cargoType);
			volume += value * cargoType.cargoSpace;
			return true;
		}
	}

	internal static bool CanFit(BushFlapKit kit)
	{
		if (kit == BushFlapKit.None || !UsesBlueprints())
		{
			return true;
		}
		if (kit != BushFlapKit.Utility)
		{
			if (!IsDone(ValleyProgress.PumpReturn))
			{
				return IsDone(ValleyProgress.LoadedSupply);
			}
			return true;
		}
		if (!IsDone(ValleyProgress.MaplewoodDrains))
		{
			return IsDone(ValleyProgress.FirstSupply);
		}
		return true;
	}

	private static bool UsesBlueprints()
	{
		GameModeData gameModeData = Singleton<GameManager>.Instance?.gameModeData;
		WorldAsset worldAsset = Singleton<ContinentManager>.Instance?.worldAsset;
		if (current != null && gameModeData != null && !gameModeData.creativeMode && !gameModeData.disableAirports && !gameModeData.unlockAll)
		{
			if ((bool)worldAsset)
			{
				return OpeningAirfields.IsSupported(worldAsset);
			}
			return true;
		}
		return false;
	}

	private static void NewCareer(GameManager __instance)
	{
		if (!__instance.Loading)
		{
			ValleyFreightState.Reset();
			current.completed = ValleyProgress.None;
			current.hospitalWorks = HospitalWork.None;
			current.pendingRepairRoute = RepairRoute.None;
			RunwayUpgrades.Works = 0;
		}
	}

	private static string Sidecar(PersistentStorage storage, string name)
	{
		return Path.Combine(storage.SaveFilePath, name + ".plane.backcountry");
	}

	private static void Save(PersistentStorage __instance, string __0)
	{
		if (string.IsNullOrEmpty(__0))
		{
			return;
		}
		string text = Sidecar(__instance, __0);
		try
		{
			if (OpeningAirfields.CareerOpening && OpeningAirfields.QuakeDamageActive)
			{
				current.completed |= ValleyProgress.QuakeDamageObserved;
			}
			int num = (int)current.completed;
			CargoInventory instance = Singleton<CargoInventory>.Instance;
			if ((bool)instance)
			{
				if (instance.GetCargoCount(current.repairSupplies) > 0)
				{
					num |= 0x100;
				}
				if (instance.GetCargoCount(current.drainageKit) > 0)
				{
					num |= 0x200;
				}
				if (instance.GetCargoCount(current.wornPump) > 0)
				{
					num |= 0x400;
				}
				if (instance.GetCargoCount(current.lightingSystem) > 0)
				{
					num |= 4;
				}
				int pending = RegionalRecovery.Pending;
				if (pending >= 0 && (bool)current.recoveryCargo[pending] && instance.GetCargoCount(current.recoveryCargo[pending]) > 0)
				{
					num |= 0x4000000;
					if (RegionalRecovery.NeedsSurvey(pending))
					{
						num |= 8;
					}
				}
			}
			WriteFlags(text, num);
			int num2 = RunwayUpgrades.Works | (int)current.TrackedRepair();
			if ((bool)instance)
			{
				for (int i = 0; i < current.upgradeCargo.Length; i++)
				{
					if ((bool)current.upgradeCargo[i] && instance.GetCargoCount(current.upgradeCargo[i]) > 0)
					{
						num2 |= 1 << 16 + i;
					}
				}
			}
			if (current.hospitalWorks != HospitalWork.None || (OpeningAirfields.CareerOpening && OpeningAirfields.QuakeDamageActive))
			{
				num2 |= (int)(current.hospitalWorks | HospitalWork.Recorded);
			}
			if ((bool)instance && (bool)current.repairSupplies && instance.GetCargoCount(current.repairSupplies) > 1)
			{
				num2 |= 0x2000000;
			}
			WriteFlags(text + ".runways", num2);
			WriteFlags(text + ".valley", ValleyFreightState.Encode(current.valleyCargo));
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			current.log.LogWarning("Could not save BackCountry mission progress: " + ex.Message);
		}
	}

	private static void WriteFlags(string path, int flags)
	{
		if (flags != 0 || File.Exists(path))
		{
			string text = path + ".tmp";
			File.WriteAllText(text, flags.ToString(CultureInfo.InvariantCulture));
			if (File.Exists(path))
			{
				File.Replace(text, path, null);
			}
			else
			{
				File.Move(text, path);
			}
		}
	}

	private static void Load(PersistentStorage __instance, string __0)
	{
		ValleyFreightState.Reset();
		current.completed = ValleyProgress.None;
		current.hospitalWorks = HospitalWork.None;
		current.pendingRepairRoute = RepairRoute.None;
		RunwayUpgrades.Works = 0;
		if (string.IsNullOrEmpty(__0))
		{
			return;
		}
		try
		{
			string text = Sidecar(__instance, __0);
			int result = 0;
			if (File.Exists(text))
			{
				int.TryParse(File.ReadAllText(text), NumberStyles.None, CultureInfo.InvariantCulture, out result);
			}
			current.completed = (ValleyProgress)(result & 0x7BFFF8F3);
			int result2 = 0;
			try
			{
				if (File.Exists(text + ".runways"))
				{
					int.TryParse(File.ReadAllText(text + ".runways"), NumberStyles.None, CultureInfo.InvariantCulture, out result2);
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				current.log.LogWarning("Could not read the runway works record: " + ex.Message);
			}
			RunwayUpgrades.Works = result2 & 0xFFFF;
			current.pendingRepairRoute = (RepairRoute)(result2 & 0x30000000);
			HospitalWork hospitalWork = (HospitalWork)result2;
			current.hospitalWorks = hospitalWork & (HospitalWork.Patched | HospitalWork.DispatchHeard);
			if ((hospitalWork & HospitalWork.Recorded) == 0 && IsDone(ValleyProgress.HospitalReopened))
			{
				RecordHospitalWork(HospitalWork.Patched);
			}
			int result3 = 0;
			try
			{
				if (File.Exists(text + ".valley"))
				{
					int.TryParse(File.ReadAllText(text + ".valley"), NumberStyles.None, CultureInfo.InvariantCulture, out result3);
				}
			}
			catch (Exception ex2) when (ex2 is IOException || ex2 is UnauthorizedAccessException)
			{
				current.log.LogWarning("Could not read the Valley freight record: " + ex2.Message);
			}
			ValleyFreightState.Decode(result3);
			RestoreCargo(result, result2);
		}
		catch (Exception ex3) when (ex3 is IOException || ex3 is UnauthorizedAccessException)
		{
			current.log.LogWarning("Could not load BackCountry mission progress: " + ex3.Message);
		}
	}

	private static void RestoreCargo(int flags, int runways)
	{
		CargoInventory inventory = Singleton<CargoInventory>.Instance;
		AirportManager instance = Singleton<AirportManager>.Instance;
		if (!inventory || !instance)
		{
			return;
		}
		int num = ((!IsDone(ValleyProgress.WindRunwayRepair)) ? 1 : 0) + ((!HospitalRunwayRepair.Repaired) ? 1 : 0);
		if (ValleyFreightState.SavedCrates > 0)
		{
			Restore(ValleyCargo(HospitalMilestone.FindFirstDelivery(instance)?.cargoType), ValleyFreightState.SavedCrates);
		}
		int num2 = (((flags & 0x100) != 0) ? 1 : 0);
		if ((runways & 0x2000000) != 0)
		{
			num2++;
		}
		if (num2 > 0 && num > 0)
		{
			Restore(OpeningAirfields.RepairCargo(instance), Mathf.Min(num2, num));
		}
		if ((flags & 0x200) != 0 && !IsDone(ValleyProgress.MaplewoodDrains))
		{
			Restore(TownContracts.Cargo(instance, 8));
		}
		if ((flags & 0x400) != 0 && !IsDone(ValleyProgress.PumpReturn))
		{
			Restore(TownContracts.Cargo(instance, 9));
		}
		if ((flags & 0x4000000) != 0)
		{
			int pending = RegionalRecovery.Pending;
			if (pending == 2 && (flags & 8) == 0)
			{
				Complete(ValleyProgress.FarmSurveyRecorded);
			}
			Restore(RecoveryCargo(pending));
		}
		if ((flags & 4) != 0)
		{
			Restore(LightingCargo());
		}
		for (int i = 0; i < current.upgradeCargo.Length; i++)
		{
			if ((runways & (1 << 16 + i)) != 0)
			{
				Restore(UpgradeCargo(i));
			}
		}
		void Restore(CargoType cargo, int units = 1)
		{
			if ((bool)cargo && units != 0 && inventory.GetCargoCount(cargo) <= 0)
			{
				InventoryEntries(inventory)[cargo] = units;
				InventoryVolume(inventory) += units * cargo.cargoSpace;
			}
		}
	}

	public void Dispose()
	{
		harmony.UnpatchSelf();
		if ((bool)valleyCargo)
		{
			UnityEngine.Object.Destroy(valleyCargo);
		}
		if ((bool)repairSupplies)
		{
			UnityEngine.Object.Destroy(repairSupplies);
		}
		if ((bool)drainageKit)
		{
			UnityEngine.Object.Destroy(drainageKit);
		}
		if ((bool)wornPump)
		{
			UnityEngine.Object.Destroy(wornPump);
		}
		if ((bool)lightingSystem)
		{
			UnityEngine.Object.Destroy(lightingSystem);
		}
		CargoType[] array = recoveryCargo;
		foreach (CargoType cargoType in array)
		{
			if ((bool)cargoType)
			{
				UnityEngine.Object.Destroy(cargoType);
			}
		}
		array = upgradeCargo;
		foreach (CargoType cargoType2 in array)
		{
			if ((bool)cargoType2)
			{
				UnityEngine.Object.Destroy(cargoType2);
			}
		}
		if ((bool)repairIcon)
		{
			UnityEngine.Object.Destroy(repairIcon);
		}
		if (current == this)
		{
			current = null;
			RunwayUpgrades.Works = 0;
		}
	}
}
