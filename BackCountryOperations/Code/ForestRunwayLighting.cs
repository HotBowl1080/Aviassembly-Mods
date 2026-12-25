using System;
using System.Collections;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestRunwayLighting : MonoBehaviour
{
	private enum LightingService
	{
		None,
		BaseCircuit,
		HospitalCircuit,
		RepairCrew,
		StationCircuit,
		VillageUpgrade
	}

	internal const string WeatherId = "rylan.aviassembly.atmosphere.weather";

	private LightingService service;

	private DeliveryQuest hospitalSupply;

	private Airport airport;

	private ForestLightOpenings openings;

	private WeatherLampSections weatherSections;

	private static bool weatherInstalled;

	[ThreadStatic]
	private static bool unpoweredPapi;

	internal static Harmony Install(ManualLogSource log)
	{
		weatherInstalled = Chainloader.PluginInfos.TryGetValue("rylan.aviassembly.atmosphere.weather", out var value) && (bool)value.Instance;
		if (!weatherInstalled)
		{
			return null;
		}
		Harmony harmony = new Harmony("com.machworks.backcountryoperations.weatherlights");
		try
		{
			Assembly assembly = value.Instance.GetType().Assembly;
			Type type = assembly.GetType("Aviassembly.Atmosphere.RunwayLights", throwOnError: true);
			Type type2 = assembly.GetType("Aviassembly.Atmosphere.PapiLights", throwOnError: true);
			MethodInfo methodInfo = AccessTools.DeclaredMethod(type, "Draw", new Type[4]
			{
				typeof(RunwayGenerator),
				typeof(Camera),
				typeof(Material),
				typeof(float)
			});
			MethodInfo methodInfo2 = AccessTools.DeclaredMethod(type2, "DrawEnd", new Type[4]
			{
				typeof(RunwayGenerator),
				typeof(int),
				typeof(Camera),
				typeof(Vector3)
			});
			if (methodInfo == null || methodInfo2 == null)
			{
				throw new MissingMethodException("Weather runway-light renderer");
			}
			harmony.Patch(methodInfo, new HarmonyMethod(typeof(ForestRunwayLighting), "WeatherRunwayPower"));
			MethodInfo methodInfo3 = AccessTools.DeclaredMethod(type2, "DrawLamp");
			if (methodInfo3 == null)
			{
				harmony.Patch(methodInfo2, new HarmonyMethod(typeof(ForestRunwayLighting), "AllowWeatherDraw"));
			}
			else
			{
				harmony.Patch(methodInfo2, new HarmonyMethod(typeof(ForestRunwayLighting), "WeatherPapiPower"), null, null, new HarmonyMethod(typeof(ForestRunwayLighting), "EndWeatherPapi"), null);
				harmony.Patch(methodInfo3, new HarmonyMethod(typeof(ForestRunwayLighting), "AllowPapiSignal"));
			}
			try
			{
				WeatherLampSections.Configure(type);
				harmony.Patch(methodInfo, null, null, new HarmonyMethod(typeof(WeatherLampSections), "FilterDraw"));
			}
			catch (Exception ex)
			{
				log.LogWarning("Weather taxi opening filter unavailable: " + ex.Message);
			}
			log.LogInfo("Forest runway lighting connected to Atmosphere Weather.");
			return harmony;
		}
		catch (Exception ex2)
		{
			harmony.UnpatchSelf();
			log.LogWarning("Could not connect forest runway lighting to installed Weather: " + ex2.Message);
			return null;
		}
	}

	internal static void Register(Airport airport, Transform root)
	{
		RunwayGenerator componentInChildren = root.GetComponentInChildren<RunwayGenerator>();
		if (!componentInChildren || componentInChildren.TryGetComponent<ForestRunwayLighting>(out var _))
		{
			return;
		}
		LightingService lightingService = Circuit(airport);
		if (lightingService != LightingService.None)
		{
			ForestRunwayLighting forestRunwayLighting = componentInChildren.gameObject.AddComponent<ForestRunwayLighting>();
			forestRunwayLighting.airport = airport;
			forestRunwayLighting.service = lightingService;
			if (!weatherInstalled)
			{
				ForestStandaloneLights.Attach(componentInChildren);
			}
		}
	}

	private ForestLightOpenings GetOpenings(RunwayGenerator strip)
	{
		return openings ?? (openings = new ForestLightOpenings(strip, airport));
	}

	internal static ForestLightOpenings OpeningsFor(RunwayGenerator strip)
	{
		if (!strip.TryGetComponent<ForestRunwayLighting>(out var component))
		{
			return null;
		}
		return component.GetOpenings(strip);
	}

	internal static object WeatherSections(object native, RunwayGenerator strip)
	{
		if (!strip.TryGetComponent<ForestRunwayLighting>(out var component))
		{
			return native;
		}
		if (component.weatherSections == null)
		{
			component.weatherSections = new WeatherLampSections();
		}
		return component.weatherSections.Filter((IList)native, component.GetOpenings(strip));
	}

	private void OnDestroy()
	{
		weatherSections?.Release();
	}

	private static bool AllowWeatherDraw(RunwayGenerator __0)
	{
		return Allowed(__0);
	}

	private static bool ExistingCircuit(RunwayGenerator strip)
	{
		if ((bool)strip && strip.TryGetComponent<ForestRunwayLighting>(out var component))
		{
			if (component.service != LightingService.RepairCrew && component.service != LightingService.StationCircuit)
			{
				return component.service == LightingService.HospitalCircuit;
			}
			return true;
		}
		return false;
	}

	internal static bool ShowStandaloneFixtures(RunwayGenerator strip)
	{
		if (!strip.TryGetComponent<ForestRunwayLighting>(out var component))
		{
			return true;
		}
		if (component.service != LightingService.VillageUpgrade)
		{
			return true;
		}
		if (!OpeningAirfields.CareerOpening)
		{
			return false;
		}
		return ForestLightingUpgrades.Installed(component.airport);
	}

	private static bool WeatherRunwayPower(RunwayGenerator __0, ref float __3)
	{
		if (Allowed(__0))
		{
			return true;
		}
		if (!ExistingCircuit(__0))
		{
			return false;
		}
		__3 = 0f;
		return true;
	}

	private static bool WeatherPapiPower(RunwayGenerator __0, out bool __state)
	{
		__state = unpoweredPapi;
		unpoweredPapi = !Allowed(__0);
		if (unpoweredPapi)
		{
			return ExistingCircuit(__0);
		}
		return true;
	}

	private static void EndWeatherPapi(bool __state)
	{
		unpoweredPapi = __state;
	}

	private static bool AllowPapiSignal()
	{
		return !unpoweredPapi;
	}

	internal static bool Allowed(RunwayGenerator strip)
	{
		if (!strip || !strip.TryGetComponent<ForestRunwayLighting>(out var component))
		{
			return true;
		}
		return Powered(component.service, component.airport, ref component.hospitalSupply);
	}

	private static LightingService Circuit(Airport site)
	{
		switch (site?.id)
		{
		case "DefaultBaseDefaultContinentType":
			return LightingService.BaseCircuit;
		case "HospitalDefaultContinentType":
			return LightingService.HospitalCircuit;
		case "RadioTowerDefaultContinentType":
			return LightingService.StationCircuit;
		case "TurbinesDefaultContinentType":
			return LightingService.RepairCrew;
		case "Village2DefaultContinentType":
		case "Village3DefaultContinentType":
			return LightingService.VillageUpgrade;
		default:
			return LightingService.None;
		}
	}

	private static bool Powered(LightingService service, Airport site, ref DeliveryQuest hospitalSupply)
	{
		if (!OpeningAirfields.CareerOpening)
		{
			return true;
		}
		switch (service)
		{
		case LightingService.BaseCircuit:
			return true;
		case LightingService.HospitalCircuit:
			if (hospitalSupply == null)
			{
				hospitalSupply = HospitalMilestone.FindFirstDelivery(Singleton<AirportManager>.Instance);
			}
			return hospitalSupply?.completed ?? false;
		case LightingService.StationCircuit:
			return CampaignProgress.IsDone(ValleyProgress.WeatherReopened);
		case LightingService.RepairCrew:
			return CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair);
		case LightingService.VillageUpgrade:
			return ForestLightingUpgrades.Installed(site);
		default:
			return false;
		}
	}

	internal static string Briefing(Airport site)
	{
		LightingService lightingService = Circuit(site);
		if (lightingService == LightingService.None || (lightingService == LightingService.VillageUpgrade && !OpeningAirfields.CareerOpening && !weatherInstalled))
		{
			return "Daylight markers only";
		}
		DeliveryQuest deliveryQuest = null;
		if (Powered(lightingService, site, ref deliveryQuest))
		{
			return "Runway lights powered";
		}
		return lightingService switch
		{
			LightingService.HospitalCircuit => "Runway lights offline · needs two Small Batteries", 
			LightingService.StationCircuit => "Runway lights offline · needs a Field Power Unit", 
			LightingService.RepairCrew => "Runway lights offline · repair the runway", 
			_ => "Daylight markers only · lighting system uninstalled", 
		};
	}
}
