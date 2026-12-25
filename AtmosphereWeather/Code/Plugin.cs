using System;
using BepInEx;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

[BepInPlugin("rylan.aviassembly.atmosphere.weather", "Atmosphere Weather", "1.0.16")]
[BepInIncompatibility("rylan.aviassembly.atmosphere")]
public sealed class Plugin : BaseUnityPlugin
{
	public const string Id = "rylan.aviassembly.atmosphere.weather";

	public const string Version = "1.0.16";

	public ConfigEntry<WeatherQuality> Quality;

	internal ConfigEntry<bool> ShowAirportLights;

	public ConfigEntry<bool> Automatic;

	public ConfigEntry<WeatherKind> ManualWeather;

	public ConfigEntry<float> Transition;

	public ConfigEntry<float> Intensity;

	public ConfigEntry<float> WindDirection;

	public ConfigEntry<float> EffectsVolume;

	public ConfigEntry<float> HudScale;

	public ConfigEntry<int> ManualVariation;

	public ConfigEntry<Key> MenuKey;

	private PapiLights papi;

	private bool visualsFailed;

	private bool previousAutomatic;

	private WeatherKind previousKind;

	private float previousDirection;

	private int previousVariation;

	public static Plugin Instance { get; private set; }

	public AtmosphereModel Model { get; private set; }

	public WeatherVisuals Visuals { get; private set; }

	public FlightHud Hud { get; private set; }

	public WeatherMenu Menu { get; private set; }

	internal DayClock Clock { get; private set; }

	internal static bool LowQuality
	{
		get
		{
			if ((bool)Instance)
			{
				return Instance.Quality.Value == WeatherQuality.Low;
			}
			return false;
		}
	}

	public Key EffectiveMenuKey
	{
		get
		{
			if (MenuKey.Value > Key.None && MenuKey.Value <= Key.MediaForward && MenuKey.Value != Key.Escape && !(MenuKey.Value.ToString() == "IMESelected"))
			{
				return MenuKey.Value;
			}
			return Key.O;
		}
	}

	public string MenuShortcutLabel => EffectiveMenuKey.ToString();

	public static bool InFlight
	{
		get
		{
			if ((bool)Singleton<GameManager>.Instance && !Singleton<GameManager>.Instance.Loading && !Singleton<GameManager>.Instance.inMenu && GameManager.gameMode == GameMode.Flying)
			{
				return Singleton<PlaneContainer>.Instance;
			}
			return false;
		}
	}

	public static bool GameplayInputAllowed
	{
		get
		{
			if (InFlight && WeatherMenuContextAllowed)
			{
				return Singleton<InputManager>.Instance?.currentInputBlocker == null;
			}
			return false;
		}
	}

	public static bool WeatherMenuContextAllowed
	{
		get
		{
			GameManager instance = Singleton<GameManager>.Instance;
			if (!instance || instance.Loading || instance.inMenu || instance.modalsOpen || Time.timeScale <= 0f)
			{
				return false;
			}
			MenuDialog instance2 = Singleton<MenuDialog>.Instance;
			if ((bool)instance2 && (((bool)instance2.settingsPanel && instance2.settingsPanel.activeInHierarchy) || ((bool)instance2.menuDialog && instance2.menuDialog.activeInHierarchy) || ((bool)instance2.saveDialog && instance2.saveDialog.activeInHierarchy) || ((bool)instance2.quitDialog && instance2.quitDialog.activeInHierarchy)))
			{
				return false;
			}
			GameObject gameObject = EventSystem.current?.currentSelectedGameObject;
			if ((bool)gameObject)
			{
				TMP_InputField componentInParent = gameObject.GetComponentInParent<TMP_InputField>();
				if ((object)componentInParent == null || !componentInParent.isFocused)
				{
					InputField componentInParent2 = gameObject.GetComponentInParent<InputField>();
					if ((object)componentInParent2 == null || !componentInParent2.isFocused)
					{
						goto IL_00f0;
					}
				}
				return false;
			}
			goto IL_00f0;
			IL_00f0:
			if (GameManager.gameMode == GameMode.Building)
			{
				return true;
			}
			if (!InFlight)
			{
				return false;
			}
			FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
			if ((bool)nativeFlightUi)
			{
				if (!nativeFlightUi.UIOpen && !nativeFlightUi.lockUI)
				{
					if ((bool)nativeFlightUi.HUD)
					{
						if (nativeFlightUi.HUD.gameObject.activeInHierarchy)
						{
							return nativeFlightUi.HUD.alpha >= 0.95f;
						}
						return false;
					}
					return true;
				}
				return false;
			}
			return true;
		}
	}

	private void Awake()
	{
		Quality = Config.Bind("Graphics", "WeatherQuality", WeatherQuality.High, "Flight range uses 2x the stock scenery distance on High and 1.5x on Low, with a 4900 m minimum for MVFR. Low also reduces rain and local lighting costs.");
		ShowAirportLights = Config.Bind("Graphics", "ShowAirportLights", defaultValue: true, "Draw the mod's runway lights, PAPI fixtures and airport lighting.");
		Automatic = Config.Bind("Weather", "Automatic", defaultValue: true, "Change weather gradually during flight.");
		ManualWeather = Config.Bind("Weather", "SelectedWeather", WeatherKind.Clear, "Saved manual weather.");
		WindDirection = Config.Bind("Weather", "WindTowardDegrees", 0f, new ConfigDescription("Direction air moves toward. North is 0, east is 90.", new AcceptableValueRange<float>(0f, 360f)));
		ManualVariation = Config.Bind("Weather", "PatternVariation", 0, "Saved manual pattern variation.");
		Transition = Config.Bind("Weather", "TransitionSeconds", 120f, new ConfigDescription("Automatic transition duration.", new AcceptableValueRange<float>(30f, 600f)));
		Intensity = Config.Bind("Weather", "Intensity", 1f, new ConfigDescription("Weather strength within the Marginal VFR floors.", new AcceptableValueRange<float>(0f, 1.5f)));
		EffectsVolume = Config.Bind("Audio", "WeatherEffectsVolume", 0.08f, new ConfigDescription("Weather effects volume.", new AcceptableValueRange<float>(0f, 1f)));
		MenuKey = Config.Bind("Interface", "WeatherMenuKey", Key.O, "Open the Weather menu.");
		HudScale = Config.Bind("Interface", "Scale", 1f, new ConfigDescription("Weather button and menu scale.", new AcceptableValueRange<float>(0.85f, 1.25f)));
		Clock = new DayClock(Config);
		Model = new AtmosphereModel(Config.Bind("Advanced", "Seed", 1701, "Repeatable weather seed.").Value);
		Visuals = new WeatherVisuals();
		Hud = new FlightHud();
		papi = new PapiLights();
		Instance = this;
		Menu = new WeatherMenu(this);
		Model.Automatic = Automatic.Value;
		Model.TransitionSeconds = Transition.Value;
		Model.Intensity = Intensity.Value;
		ManualWeather.Value = AtmosphereModel.NormalizeKind(ManualWeather.Value);
		RememberSettings();
		if (!Automatic.Value)
		{
			ApplySavedWeather();
		}
		try
		{
			FlightPhysics.Install();
			WindPhysics.Install();
		}
		catch (Exception ex)
		{
			WindPhysics.Uninstall();
			FlightPhysics.Uninstall();
			Logger.LogError("Weather physics could not initialize: " + ex);
		}
		try
		{
			WetRunwayPhysics.Install();
		}
		catch (Exception ex2)
		{
			Logger.LogWarning("Wet runway grip unavailable: " + ex2.Message);
		}
		try
		{
			Visuals.Install();
		}
		catch (Exception error)
		{
			DisableVisuals(error);
		}
		Logger.LogInfo("Weather, accurate altitude and PAPI initialized.");
	}

	private void RememberSettings()
	{
		previousAutomatic = Automatic.Value;
		previousKind = ManualWeather.Value;
		previousDirection = WindDirection.Value;
		previousVariation = ManualVariation.Value;
	}

	private void ApplySavedWeather()
	{
		Model.ApplyManual(ManualWeather.Value, WindDirection.Value, ManualVariation.Value, Intensity.Value);
	}

	public void ChoosePattern(WeatherKind kind, float direction, int variation)
	{
		ManualWeather.Value = AtmosphereModel.NormalizeKind(kind);
		WindDirection.Value = (FlightTelemetry.Finite(direction) ? Mathf.Repeat(direction, 360f) : 0f);
		ManualVariation.Value = variation;
		Automatic.Value = (Model.Automatic = false);
		ApplySavedWeather();
		RememberSettings();
	}

	public void SetAutomatic(bool automatic)
	{
		if (!automatic)
		{
			ChoosePattern(Model.TargetKind, Model.TargetWindDirection, Model.TargetVariation);
			return;
		}
		Automatic.Value = (Model.Automatic = true);
		RememberSettings();
	}

	private void Update()
	{
		GameManager instance = Singleton<GameManager>.Instance;
		Clock.Tick(Time.unscaledDeltaTime, (bool)instance && !instance.Loading && !instance.inMenu && Time.timeScale > 0f && (InFlight || GameManager.gameMode == GameMode.Building));
		Menu.Tick();
		Model.Automatic = Automatic.Value;
		Model.TransitionSeconds = Transition.Value;
		Model.Intensity = Intensity.Value;
		ManualWeather.Value = AtmosphereModel.NormalizeKind(ManualWeather.Value);
		if (!Automatic.Value && (previousAutomatic || previousKind != ManualWeather.Value || previousDirection != WindDirection.Value || previousVariation != ManualVariation.Value))
		{
			ApplySavedWeather();
		}
		RememberSettings();
		if (InFlight)
		{
			Model.Tick(Time.deltaTime);
			WetRunwayPhysics.Tick(Model.State.Rain * Model.EffectiveIntensity, Time.deltaTime);
		}
	}

	private void LateUpdate()
	{
		if (!InFlight)
		{
			papi.LightsOff();
			Visuals.ClearScene();
			Hud.Dispose();
			return;
		}
		Camera camera = (CameraController.cam ? CameraController.cam : Camera.main);
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (!visualsFailed)
		{
			try
			{
				Visuals.Tick(camera, Model, Time.deltaTime, EffectsVolume.Value);
			}
			catch (Exception error)
			{
				DisableVisuals(error);
			}
		}
		Hud.Tick(instance, Model, HudScale.Value, GameplayInputAllowed && !Menu.IsOpen);
	}

	private void OnEnable()
	{
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine(Camera.onPreCull, new Camera.CameraCallback(DrawAirportLights));
	}

	private void DrawAirportLights(Camera camera)
	{
		if (InFlight && !(camera != (CameraController.cam ? CameraController.cam : Camera.main)))
		{
			papi.Draw(camera, Singleton<PlaneContainer>.Instance.transform.position, ShowAirportLights.Value);
		}
	}

	private void DisableVisuals(Exception error)
	{
		visualsFailed = true;
		try
		{
			Visuals.Dispose();
		}
		catch (Exception ex)
		{
			Logger.LogWarning("Weather visual cleanup: " + ex.Message);
		}
		Logger.LogError("Weather visuals disabled for this session: " + error);
	}

	private void OnApplicationQuit()
	{
		Clock?.Save();
	}

	private void OnDisable()
	{
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove(Camera.onPreCull, new Camera.CameraCallback(DrawAirportLights));
		Clock?.Save();
		papi?.LightsOff();
		Visuals?.ClearScene();
		Menu?.Close();
		Hud?.Dispose();
	}

	private void OnDestroy()
	{
		Menu?.Dispose();
		Hud?.Dispose();
		papi?.Dispose();
		Visuals?.Dispose();
		WetRunwayPhysics.Uninstall();
		WindPhysics.Uninstall();
		FlightPhysics.Uninstall();
		if (Instance == this)
		{
			Instance = null;
		}
	}
}
