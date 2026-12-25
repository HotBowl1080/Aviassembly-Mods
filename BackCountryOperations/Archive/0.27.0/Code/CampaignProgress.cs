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
	internal const string RepairCargoName = "Runway Patch Kit";

	private const int CarryingLightingSystem = 4;

	private const int CarryingPatchKit = 256;

	private const int CarryingDrainageKit = 512;

	private const int CarryingWornPump = 1024;

	private const int CarryingReliefCargo = 67108864;

	private const int CarryingBlankSurvey = 8;

	private static readonly AccessTools.FieldRef<CargoInventory, Dictionary<CargoType, int>> InventoryEntries = AccessTools.FieldRefAccess<CargoInventory, Dictionary<CargoType, int>>("currentCargo");

	private static readonly AccessTools.FieldRef<CargoInventory, float> InventoryVolume = AccessTools.FieldRefAccess<CargoInventory, float>("<CurrentVolume>k__BackingField");

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.valleycareer");

	private readonly ManualLogSource log;

	private static CampaignProgress current;

	private ValleyProgress completed;

	private CargoType valleyCargo;

	private CargoType repairSupplies;

	private CargoType drainageKit;

	private CargoType wornPump;

	private CargoType lightingSystem;

	private readonly CargoType[] recoveryCargo = new CargoType[RegionalRecovery.Legs.Length];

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

	internal static bool CanFitBalloon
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

	private static void ShowCargoOffers(bool ___airportUI, out (Airport Airport, CargoType[] Stock) __state)
	{
		__state = default;
		if (!___airportUI || !OpeningAirfields.CareerOpening)
		{
			return;
		}
		AirportManager instance = Singleton<AirportManager>.Instance;
		PlaneContainer instance2 = Singleton<PlaneContainer>.Instance;
		if ((bool)instance && (bool)instance2 && instance2.IsAtAirport())
		{
			Airport closestAirport = instance.GetClosestAirport(instance2.transform.position);
			if (closestAirport != null && OpeningAirfields.AtAirport(closestAirport, instance2.transform.position))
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
		if (airport == manager.GetHomeBase())
		{
			if (OpeningAirfields.WindRepairOffered)
			{
				item = OpeningAirfields.RepairCargo(manager);
			}
			else if (TownContracts.IsOffered(8))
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
		if (airport == manager.GetHomeBase() && ForestLightingUpgrades.SuppliesAvailable)
		{
			Offer(LightingCargo());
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
		if (airport.cargoType != cargoType)
		{
			return (Airport: airport, Stock: cargoType);
		}
		return default;
		void Offer(CargoType cargoType2)
		{
			if ((bool)cargoType2 && inventory.GetCargoCount(cargoType2) <= 0)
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
		if (__0 == current.lightingSystem)
		{
			AirportManager instance = Singleton<AirportManager>.Instance;
			PlaneContainer instance2 = Singleton<PlaneContainer>.Instance;
			if (ForestLightingUpgrades.SuppliesAvailable && __instance.GetCargoCount(__0) == 0 && (bool)instance && (bool)instance2 && instance2.IsAtAirport())
			{
				return OpeningAirfields.AtAirport(instance.GetHomeBase(), instance2.transform.position);
			}
			return false;
		}
		bool flag = __0 == current.repairSupplies;
		int num = TownPickupIndex(__0);
		int num2 = Array.IndexOf(current.recoveryCargo, __0);
		if (num2 >= 0)
		{
			PlaneContainer instance3 = Singleton<PlaneContainer>.Instance;
			if (RegionalRecovery.Available && num2 == RegionalRecovery.Pending && __instance.GetCargoCount(__0) == 0 && (bool)instance3 && instance3.IsAtAirport())
			{
				return Singleton<AirportManager>.Instance.GetClosestAirport(instance3.transform.position)?.id == RegionalRecovery.Legs[num2].Origin;
			}
			return false;
		}
		if (!flag && num < 0)
		{
			return true;
		}
		if (!OpeningAirfields.CareerOpening || __instance.GetCargoCount(__0) != 0 || (flag ? (!OpeningAirfields.WindRepairOffered) : (!TownContracts.IsOffered(num))))
		{
			return false;
		}
		PlaneContainer instance4 = Singleton<PlaneContainer>.Instance;
		AirportManager instance5 = Singleton<AirportManager>.Instance;
		Airport airport;
		if ((bool)instance5)
		{
			airport = (flag ? instance5.GetHomeBase() : TownContracts.Pickup(instance5, num));
		}
		else
		{
			airport = null;
		}
		if (airport != null && (bool)instance4 && instance4.IsAtAirport())
		{
			return OpeningAirfields.AtAirport(airport, instance4.transform.position);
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
		int num = Array.IndexOf(current.recoveryCargo, cargo);
		if (num >= 0 && airport.id == RegionalRecovery.Legs[num].Origin && RegionalRecovery.Available)
		{
			return RegionalRecovery.Pending == num;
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
			WindRepairGuidance.Track(Singleton<AirportManager>.Instance, delivering: true);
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
			current.completed = ValleyProgress.None;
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
		string text2 = text + ".tmp";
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
			if (num != 0 || File.Exists(text))
			{
				File.WriteAllText(text2, num.ToString(CultureInfo.InvariantCulture));
				if (File.Exists(text))
				{
					File.Replace(text2, text, null);
				}
				else
				{
					File.Move(text2, text);
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			current.log.LogWarning("Could not save BackCountry mission progress: " + ex.Message);
		}
	}

	private static void Load(PersistentStorage __instance, string __0)
	{
		current.completed = ValleyProgress.None;
		if (string.IsNullOrEmpty(__0))
		{
			return;
		}
		try
		{
			string path = Sidecar(__instance, __0);
			if (File.Exists(path) && int.TryParse(File.ReadAllText(path), NumberStyles.None, CultureInfo.InvariantCulture, out var result))
			{
				current.completed = (ValleyProgress)(result & 0x7BFFF8F3);
				RestoreCargo(result);
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			current.log.LogWarning("Could not load BackCountry mission progress: " + ex.Message);
		}
	}

	private static void RestoreCargo(int flags)
	{
		CargoInventory inventory = Singleton<CargoInventory>.Instance;
		AirportManager instance = Singleton<AirportManager>.Instance;
		if ((flags & 0x4000704) == 0 || !inventory || !instance)
		{
			return;
		}
		if ((flags & 0x100) != 0 && !IsDone(ValleyProgress.WindRunwayRepair))
		{
			Restore(OpeningAirfields.RepairCargo(instance));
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
		void Restore(CargoType cargo)
		{
			if ((bool)cargo && inventory.GetCargoCount(cargo) <= 0)
			{
				InventoryEntries(inventory)[cargo] = 1;
				InventoryVolume(inventory) += cargo.cargoSpace;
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
		if ((bool)repairIcon)
		{
			UnityEngine.Object.Destroy(repairIcon);
		}
		if (current == this)
		{
			current = null;
		}
	}
}
