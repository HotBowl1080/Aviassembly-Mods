using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

[BepInPlugin("com.machworks.backcountryoperations", "BackCountry Operations", "0.30.0")]
[BepInDependency("com.andrewstack.aviassembly.flaps", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("rylan.aviassembly.atmosphere.weather", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class BackCountryOperationsPlugin : BaseUnityPlugin
{
	public const string PluginId = "com.machworks.backcountryoperations";

	public const string PluginName = "BackCountry Operations";

	public const string PluginVersion = "0.30.0";

	private ConfigEntry<bool> diagnosticsEnabled;

	private SceneryProbe sceneryProbe;

	private InlandClearance inlandClearance;

	private TitleScreenBrand titleScreenBrand;

	private BushLandingGear bushLandingGear;

	private IDisposable bushWings;

	private IDisposable pistonAddons;

	private IntegratedFlapMod integratedFlaps;

	private CampaignProgress campaignProgress;

	private SurfaceHandling surfaceHandling;

	private Harmony forestSurfaces;

	private Harmony weatherLights;

	private void Awake()
	{
		diagnosticsEnabled = Config.Bind("Developer", "EnableDiagnostics", defaultValue: false, "Log additional startup and shutdown information.");
		Logger.LogInfo(string.Format("{0} {1} started. Aviassembly version {2}.", "BackCountry Operations", Info.Metadata.Version, Application.version));
		surfaceHandling = SurfaceHandling.Install(Logger);
		titleScreenBrand = TitleScreenBrand.Install(Logger);
		integratedFlaps = IntegratedFlapMod.Install(gameObject, Logger);
		bushLandingGear = BushLandingGear.Install(Logger);
		bushWings = BushUtilityWings.Install(Logger);
		pistonAddons = PistonEngineAddons.Install(Logger);
		if (diagnosticsEnabled.Value)
		{
			Logger.LogInfo("Diagnostics enabled. Unity version " + Application.unityVersion + ".");
		}
		sceneryProbe = SceneryProbe.Start(Config, Logger);
		bool value = Config.Bind("RoughStripScout", "Enabled", defaultValue: true, "Enable BackCountry jobs and surveys in flight.").Value;
		inlandClearance = InlandClearance.Start(Config, Logger, value, value);
		if (Config.Bind("RunwayPreview", "Enabled", defaultValue: false, "Enable the runway marking tools. Restart to apply.").Value)
		{
			gameObject.AddComponent<RunwayPreview>().Initialize(Logger);
		}
		if (value)
		{
			weatherLights = ForestRunwayLighting.Install(Logger);
			forestSurfaces = ForestAirportFinish.Install(Logger);
			campaignProgress = new CampaignProgress(Logger);
			gameObject.AddComponent<QuakeParking>();
			gameObject.AddComponent<RunwayWeight>();
			gameObject.AddComponent<RoughStripScout>().Initialize(Logger, valleyEnabled: true);
		}
	}

	private void OnDestroy()
	{
		weatherLights?.UnpatchSelf();
		forestSurfaces?.UnpatchSelf();
		sceneryProbe?.Dispose();
		inlandClearance?.Dispose();
		titleScreenBrand?.Dispose();
		bushLandingGear?.Dispose();
		bushWings?.Dispose();
		pistonAddons?.Dispose();
		integratedFlaps?.Dispose();
		campaignProgress?.Dispose();
		surfaceHandling?.Dispose();
		RunwayWorkFeedback.Clear();
	}

	private void OnApplicationQuit()
	{
		ConfigEntry<bool> configEntry = diagnosticsEnabled;
		if (configEntry != null && configEntry.Value)
		{
			Logger.LogInfo("BackCountry Operations received the application quit event.");
		}
	}
}
