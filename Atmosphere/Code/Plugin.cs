using System;
using BepInEx;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

[BepInPlugin("rylan.aviassembly.atmosphere", "Aviassembly Atmosphere", "0.26.1")]
public sealed class Plugin : BaseUnityPlugin
{
	public const string Id = "rylan.aviassembly.atmosphere";

	internal const string Version = "0.26.1";

	public ConfigEntry<float> HudScale;

	public ConfigEntry<bool> ShowFlightInstruments;

	internal ConfigEntry<bool> InstrumentApproaches;

	internal ConfigEntry<bool> MissionApproaches;

	internal ConfigEntry<bool> ClearWeatherBoxes;

	internal ConfigEntry<bool> UseApproachV2;

	internal ConfigEntry<bool> LandingScoring;

	public ConfigEntry<float> EffectsVolume;

	public ConfigEntry<bool> Automatic;

	public ConfigEntry<WeatherKind> ManualWeather;

	public ConfigEntry<float> Transition;

	public ConfigEntry<float> Intensity;

	public ConfigEntry<float> WindDirection;

	public ConfigEntry<int> Seed;

	public ConfigEntry<int> ManualVariation;

	public ConfigEntry<Key> GaugesKey;

	public ConfigEntry<Key> MenuKey;

	internal ConfigEntry<Key> ApproachGpsKey;

	internal ConfigEntry<ApproachGpsButton> ApproachGpsGamepadButton;

	public ConfigEntry<bool> TestShortcut;

	public ConfigEntry<bool> InstrumentTestShortcut;

	private WeatherKind previousSelection;

	private float previousDirection;

	private bool previousAutomatic;

	private bool visualsFailed;

	internal ArrivalGuidance guidance;

	private FlightDiagnostics diagnostics;

	private readonly ApproachLights approachLights = new ApproachLights();

	internal readonly LandingRatings Landings = new LandingRatings();

	public static Plugin Instance { get; private set; }

	internal DayClock Clock { get; private set; }

	public AtmosphereModel Model { get; private set; }

	public WeatherVisuals Visuals { get; private set; }

	public FlightHud Hud { get; private set; }

	public FlightAdvisories Advisories { get; private set; }

	public WeatherMenu Menu { get; private set; }

	public InstrumentTestView TestView { get; private set; }

	internal HudLayout Layout { get; private set; }

	internal bool GaugesShortcutEnabled
	{
		get
		{
			if (GaugesKey.Value != Key.None && GaugesKey.Value != Key.Escape && GaugesKey.Value != EffectiveMenuKey && GaugesKey.Value != Key.F5 && GaugesKey.Value.ToString() != "IMESelected" && (GaugesKey.Value != Key.F9 || !TestShortcut.Value))
			{
				if (GaugesKey.Value == Key.F10)
				{
					return !InstrumentTestShortcut.Value;
				}
				return true;
			}
			return false;
		}
	}

	private bool ApproachGpsKeyboardEnabled
	{
		get
		{
			Key value = ApproachGpsKey.Value;
			if (value > Key.None && value <= Key.MediaForward && value != Key.Escape && value.ToString() != "IMESelected" && value != EffectiveMenuKey && value != Key.F5 && (value != GaugesKey.Value || !GaugesShortcutEnabled) && (value != Key.F9 || !TestShortcut.Value))
			{
				if (value == Key.F10)
				{
					return !InstrumentTestShortcut.Value;
				}
				return true;
			}
			return false;
		}
	}

	internal string ApproachGpsShortcutLabel
	{
		get
		{
			string text = (ApproachGpsKeyboardEnabled ? CompactKeyLabel(ApproachGpsKey.Value) : "");
			string text2;
			if (ApproachGpsGamepadButton.Value == ApproachGpsButton.RightStick)
			{
				text2 = "R3";
			}
			else
			{
				text2 = ((ApproachGpsGamepadButton.Value == ApproachGpsButton.LeftStick) ? "L3" : "");
			}
			if (text.Length != 0)
			{
				if (text2.Length != 0)
				{
					return text + " / " + text2;
				}
				return text;
			}
			return text2;
		}
	}

	public Key EffectiveMenuKey
	{
		get
		{
			if (MenuKey.Value != Key.None && MenuKey.Value != Key.Escape && MenuKey.Value != Key.F5 && !(MenuKey.Value.ToString() == "IMESelected"))
			{
				return MenuKey.Value;
			}
			return Key.O;
		}
	}

	public string MenuShortcutLabel => CompactKeyLabel(EffectiveMenuKey);

	public static bool InFlight
	{
		get
		{
			if (Singleton<GameManager>.Instance != null && !Singleton<GameManager>.Instance.Loading && !Singleton<GameManager>.Instance.inMenu && GameManager.gameMode == GameMode.Flying)
			{
				return Singleton<PlaneContainer>.Instance != null;
			}
			return false;
		}
	}

	public static bool GameplayInputAllowed
	{
		get
		{
			if (WeatherContextAllowed)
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
						goto IL_0129;
					}
				}
				Plugin instance3 = Instance;
				if ((object)instance3 == null || instance3.Menu?.OwnsTextFocus != true)
				{
					return false;
				}
			}
			goto IL_0129;
			IL_0129:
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

	internal static bool PreviewOverAirport
	{
		get
		{
			Plugin instance = Instance;
			if ((object)instance == null || instance.Menu?.IsEditingLayout != true)
			{
				Plugin instance2 = Instance;
				if ((object)instance2 == null)
				{
					return false;
				}
				return instance2.TestView?.WantsPlayerFlight == true;
			}
			return true;
		}
	}

	internal static bool ParkedGaugesRequested
	{
		get
		{
			if (!PreviewOverAirport)
			{
				Plugin instance = Instance;
				if ((object)instance == null || !instance.ShowFlightInstruments.Value)
				{
					Plugin instance2 = Instance;
					if ((object)instance2 == null)
					{
						return false;
					}
					return instance2.Layout?.PreviewGauges == true;
				}
			}
			return true;
		}
	}

	public static bool WeatherContextAllowed
	{
		get
		{
			if (InFlight)
			{
				return WeatherMenuContextAllowed;
			}
			return false;
		}
	}

	internal static void MigrateWeatherKey(ConfigEntry<Key> key, ConfigEntry<bool> migrated)
	{
		if (!migrated.Value)
		{
			if (key.Value == Key.F8)
			{
				key.Value = Key.O;
			}
			migrated.Value = true;
		}
	}

	public static string CompactKeyLabel(Key key)
	{
		switch (key)
		{
		case Key.Backquote:
			return "`";
		case Key.Quote:
			return "'";
		case Key.Semicolon:
			return ";";
		case Key.Comma:
			return ",";
		case Key.Period:
			return ".";
		case Key.Slash:
			return "/";
		case Key.Backslash:
			return "\\";
		case Key.LeftBracket:
			return "[";
		case Key.RightBracket:
			return "]";
		case Key.Minus:
			return "-";
		case Key.Equals:
			return "=";
		case Key.LeftShift:
			return "LShift";
		case Key.RightShift:
			return "RShift";
		case Key.LeftCtrl:
			return "LCtrl";
		case Key.RightCtrl:
			return "RCtrl";
		case Key.LeftAlt:
			return "LAlt";
		case Key.RightAlt:
			return "RAlt";
		case Key.LeftMeta:
			return "LMeta";
		case Key.RightMeta:
			return "RMeta";
		case Key.ContextMenu:
			return "Menu";
		case Key.LeftArrow:
			return "Left";
		case Key.RightArrow:
			return "Right";
		case Key.UpArrow:
			return "Up";
		case Key.DownArrow:
			return "Down";
		case Key.Backspace:
			return "Bksp";
		case Key.PageDown:
			return "PgDn";
		case Key.PageUp:
			return "PgUp";
		case Key.Insert:
			return "Ins";
		case Key.Delete:
			return "Del";
		case Key.CapsLock:
			return "Caps";
		case Key.NumLock:
			return "NumLk";
		case Key.PrintScreen:
			return "PrtSc";
		case Key.ScrollLock:
			return "ScrLk";
		case Key.NumpadEnter:
			return "KP Ent";
		case Key.NumpadDivide:
			return "KP /";
		case Key.NumpadMultiply:
			return "KP *";
		case Key.NumpadPlus:
			return "KP +";
		case Key.NumpadMinus:
			return "KP -";
		case Key.NumpadPeriod:
			return "KP .";
		case Key.NumpadEquals:
			return "KP =";
		case Key.MediaPlayPause:
			return "Play";
		case Key.MediaRewind:
			return "Rew";
		case Key.MediaForward:
			return "Fwd";
		default:
			switch (key)
			{
			case Key.Digit1:
			case Key.Digit2:
			case Key.Digit3:
			case Key.Digit4:
			case Key.Digit5:
			case Key.Digit6:
			case Key.Digit7:
			case Key.Digit8:
			case Key.Digit9:
				return ((int)(key - 41 + 1)).ToString();
			case Key.Digit0:
				return "0";
			default:
				if (key >= Key.Numpad0 && key <= Key.Numpad9)
				{
					return "KP " + (int)(key - 84);
				}
				return key.ToString();
			}
		}
	}

	private void Awake()
	{
		Automatic = Config.Bind("Weather", "Automatic", defaultValue: true, "Slow automatic weather changes; otherwise use SelectedWeather.");
		ManualWeather = Config.Bind("Weather", "SelectedWeather", WeatherKind.Clear, "Manual weather applies immediately.");
		Transition = Config.Bind("Weather", "TransitionSeconds", 120f, new ConfigDescription("Automatic weather transition duration", new AcceptableValueRange<float>(30f, 600f)));
		Intensity = Config.Bind("Weather", "Intensity", 1f, new ConfigDescription("Wind, turbulence, precipitation and low fog intensity", new AcceptableValueRange<float>(0f, 1.5f)));
		WindDirection = Config.Bind("Weather", "WindTowardDegrees", 0f, new ConfigDescription("Direction air moves toward: north 0, east 90", new AcceptableValueRange<float>(0f, 360f)));
		Seed = Config.Bind("Advanced", "Seed", 1701, "Repeatable weather seed; takes effect on restart.");
		ManualVariation = Config.Bind("Weather", "PatternVariation", 0, "Saved coherent manual pattern variation; zero uses the standard preset.");
		MenuKey = Config.Bind("Interface", "WeatherMenuKey", Key.O, "Open Weather at the airport, in the hangar or in flight. None, Escape, the F5 developer shortcut and IMESelected fall back to O.");
		MigrateWeatherKey(MenuKey, Config.Bind("Interface", "WeatherShortcutMigrated", defaultValue: false, "Set automatically after migrating the former default weather shortcut to O."));
		TestShortcut = Config.Bind("Development", "EnableF9WeatherTest", defaultValue: false, "Enable the developer-only F9 quick weather cycle.");
		InstrumentTestShortcut = Config.Bind("Development", "EnableF10InstrumentTest", defaultValue: false, "Enable F10 to cover the outside scene for instrument testing, with a visible TEST badge. F10 restores the scene; menus or flight-context changes also restore it. Disabled when WeatherMenuKey uses F10. Does not change weather, physics or validate instrument-only landing.");
		EffectsVolume = Config.Bind("Audio", "WeatherEffectsVolume", 0.08f, new ConfigDescription("Separate quiet weather effects level; zero mutes weather audio", new AcceptableValueRange<float>(0f, 1f)));
		ShowFlightInstruments = Config.Bind("Interface", "ShowFlightInstruments", defaultValue: false, "Show the additional attitude and flight readings during flight. Change this in the Weather menu.");
		LandingScoring = Config.Bind("Interface", "LandingScoring", defaultValue: true, "Score touchdowns and show the landing result. Change this in Landing under Advanced guidance.");
		HudScale = Config.Bind("Interface", "Scale", 1f, new ConfigDescription("Scale the Atmosphere weather button and optional flight instruments", new AcceptableValueRange<float>(0.85f, 1.25f)));
		GaugesKey = Config.Bind("Interface", "GaugesKey", Key.F7, "Toggle the default gauge group while flying. Individual saved visibility overrides take precedence. None disables the shortcut.");
		ApproachGpsKey = Config.Bind("Navigation", "ApproachGpsKey", Key.F6, "Toggle the approach GPS while flying. None disables the keyboard shortcut.");
		ApproachGpsGamepadButton = Config.Bind("Navigation", "ApproachGpsGamepadButton", ApproachGpsButton.RightStick, "Toggle the approach GPS with a stick click. RightStick is R3, LeftStick is L3, and None disables the controller shortcut.");
		Layout = new HudLayout(Config.Bind("Interface", "HudLayout", "", "Saved flight HUD positions and visibility. Use Customize UI in Weather to edit or reset."));
		Clock = new DayClock(Config);
		Model = new AtmosphereModel(Seed.Value);
		Visuals = new WeatherVisuals();
		Hud = new FlightHud();
		Advisories = new FlightAdvisories();
		Instance = this;
		Menu = new WeatherMenu(this);
		TestView = new InstrumentTestView(this);
		previousSelection = ManualWeather.Value;
		previousDirection = WindDirection.Value;
		previousAutomatic = Automatic.Value;
		Model.Automatic = Automatic.Value;
		Model.TransitionSeconds = Transition.Value;
		if (!Automatic.Value)
		{
			Model.ApplyManual(ManualWeather.Value, WindDirection.Value, ManualVariation.Value, Intensity.Value);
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
			Logger.LogError("Atmosphere physics disabled; unsupported game or patch conflict: " + ex);
		}
		try
		{
			Visuals.Install();
		}
		catch (Exception error)
		{
			DisableVisuals(error);
		}
		UseApproachV2 = Config.Bind("Navigation", "ApproachV2", defaultValue: false, "Use the new approach planner and instrument guidance. The original planner is also available from Landing.");
		MissionApproaches = Config.Bind("Navigation", "MissionApproaches", defaultValue: true, "Arm a local runway intercept when arriving at the tracked mission airport.");
		ClearWeatherBoxes = Config.Bind("Navigation", "ClearWeatherBoxes", defaultValue: false, "Show visual approach boxes in clear weather as well as IFR.");
		InstrumentApproaches = Config.Bind("Navigation", "InstrumentApproaches", defaultValue: false, "Hide all approach boxes and use instrument guidance for all approaches.");
		guidance = new ArrivalGuidance(approachLights);
		diagnostics = new FlightDiagnostics(this);
		try
		{
			ApproachMarkers.Install();
		}
		catch (Exception ex2)
		{
			ApproachMarkers.Uninstall();
			Logger.LogWarning("Approach marker ranges unavailable: " + ex2.Message);
		}
		try
		{
			ApproachZones.Install();
		}
		catch (Exception ex3)
		{
			ApproachZones.Uninstall();
			Logger.LogWarning("Approach clearance unavailable: " + ex3);
		}
		try
		{
			WetRunwayPhysics.Install();
		}
		catch (Exception ex4)
		{
			WetRunwayPhysics.Uninstall();
			Logger.LogWarning("Wet runway grip unavailable: " + ex4.Message);
		}
		Logger.LogInfo("Atmosphere foundation loaded; world height uses HeightDial Y+9, 1 world unit assumed 1 atmosphere metre.");
	}

	private void FixedUpdate()
	{
		if (!LandingScoring.Value)
		{
			Landings.Reset();
		}
		else if (InFlight)
		{
			Landings.Tick(Singleton<PlaneContainer>.Instance);
		}
	}

	private void LateUpdate()
	{
		if (!visualsFailed)
		{
			try
			{
				if (InFlight && FlightPhysics.Ready)
				{
					Visuals.Tick((CameraController.cam != null) ? CameraController.cam : Camera.main, Model, Time.deltaTime, EffectsVolume.Value);
				}
				else
				{
					Visuals.ClearScene();
				}
			}
			catch (Exception error)
			{
				DisableVisuals(error);
			}
		}
		if (InFlight && FlightPhysics.Ready)
		{
			Layout.ApplyNative();
			Hud.ShowAdvisory(Advisories.Title, Advisories.Detail, Advisories.Urgent);
			Hud.UiScale = HudScale.Value;
			Hud.Tick((CameraController.cam != null) ? CameraController.cam : Camera.main, Singleton<PlaneContainer>.Instance, Model, GameplayInputAllowed || Menu.IsOpen);
		}
		else
		{
			Layout.ReleaseNative();
			Hud.Dispose();
		}
		bool active = TestView.Active;
		Camera camera = ((CameraController.cam != null) ? CameraController.cam : Camera.main);
		TestView.Tick(camera, Hud.Canvas);
		if (InFlight && (bool)camera && !TestView.Active)
		{
			approachLights.Draw(camera, Singleton<PlaneContainer>.Instance.transform.position);
		}
		guidance.Tick(this, camera);
		diagnostics.Tick();
		if (active != TestView.Active && InFlight && FlightPhysics.Ready)
		{
			Hud.Tick(camera, Singleton<PlaneContainer>.Instance, Model, GameplayInputAllowed || Menu.IsOpen);
		}
		if (InFlight && FlightPhysics.Ready)
		{
			bool flag = GameplayInputAllowed && !Menu.IsOpen && !guidance.LandingMenuOpen && !diagnostics.Visible && (!TestView.Active || TestView.PlayerActive);
			Hud.TickApproachGps(guidance, Singleton<PlaneContainer>.Instance, flag);
			Hud.TickLandingRating(guidance, (flag && LandingScoring.Value) ? Landings.Visible : null);
		}
	}

	private void DisableVisuals(Exception error)
	{
		visualsFailed = true;
		try
		{
			Visuals?.Dispose();
		}
		catch (Exception ex)
		{
			Logger.LogWarning("Weather visual cleanup: " + ex.Message);
		}
		Logger.LogError("Weather visuals disabled for this session: " + error);
	}

	private void Update()
	{
		GameManager instance = Singleton<GameManager>.Instance;
		Clock.Tick(Time.unscaledDeltaTime, (bool)instance && !instance.Loading && !instance.inMenu && Time.timeScale > 0f && (InFlight || GameManager.gameMode == GameMode.Building));
		bool isOpen = Menu.IsOpen;
		Menu.Tick();
		if (!isOpen && !Menu.IsOpen && GameplayInputAllowed)
		{
			InstrumentTestView testView = TestView;
			if ((testView == null || !testView.Active) && GaugesShortcutEnabled)
			{
				Keyboard current = Keyboard.current;
				if (current != null && current[GaugesKey.Value].wasPressedThisFrame)
				{
					ShowFlightInstruments.Value = !ShowFlightInstruments.Value;
				}
			}
			if (!guidance.LandingMenuOpen && !diagnostics.Visible && ApproachGpsShortcutPressed())
			{
				Hud.ToggleApproachGps();
			}
		}
		if (previousAutomatic && !Automatic.Value)
		{
			SetAutomatic(value: false);
		}
		Model.Automatic = Automatic.Value;
		Model.TransitionSeconds = Transition.Value;
		Model.Intensity = Intensity.Value;
		if (!Automatic.Value && (previousAutomatic || previousSelection != ManualWeather.Value || previousDirection != WindDirection.Value))
		{
			ManualVariation.Value = 0;
			Model.ApplyManual(ManualWeather.Value, WindDirection.Value, 0, Intensity.Value);
		}
		previousAutomatic = Automatic.Value;
		previousSelection = ManualWeather.Value;
		previousDirection = WindDirection.Value;
		if (InFlight)
		{
			Model.Tick(Time.deltaTime);
			WetRunwayPhysics.Tick(Model.State.Rain * Model.EffectiveIntensity, Time.deltaTime);
			Advisories.Tick(Singleton<PlaneContainer>.Instance, Model);
			return;
		}
		if (GameManager.gameMode != GameMode.Building && !(Singleton<PlaneContainer>.Instance == null))
		{
			GameManager instance2 = Singleton<GameManager>.Instance;
			if ((object)instance2 == null || !instance2.Loading)
			{
				return;
			}
		}
		Advisories.Reset();
		Landings.Reset();
	}

	private bool ApproachGpsShortcutPressed()
	{
		if (ApproachGpsKeyboardEnabled)
		{
			Keyboard current = Keyboard.current;
			if (current != null && current[ApproachGpsKey.Value].wasPressedThisFrame)
			{
				return true;
			}
		}
		Gamepad current2 = Gamepad.current;
		if (current2 == null || !current2.enabled)
		{
			return false;
		}
		return ApproachGpsGamepadButton.Value switch
		{
			ApproachGpsButton.RightStick => current2.rightStickButton.wasPressedThisFrame, 
			ApproachGpsButton.LeftStick => current2.leftStickButton.wasPressedThisFrame, 
			_ => false, 
		};
	}

	public void ChooseWeather(WeatherKind kind, float direction, bool test = false)
	{
		ChoosePattern(kind, direction, 0, test);
	}

	public void ChoosePattern(WeatherKind kind, float direction, int variation, bool test = false)
	{
		Automatic.Value = false;
		ManualWeather.Value = kind;
		WindDirection.Value = direction;
		ManualVariation.Value = variation;
		Model.Automatic = false;
		Model.ApplyManual(kind, direction, variation, Intensity.Value);
		previousAutomatic = false;
		previousSelection = kind;
		previousDirection = direction;
	}

	public void RandomWeather()
	{
		Model.PickRandom(out var kind, out var direction);
		ChooseWeather(kind, direction);
	}

	public void SetAutomatic(bool value)
	{
		Automatic.Value = value;
		Model.Automatic = value;
		if (!value)
		{
			ManualWeather.Value = Model.TargetKind;
			WindDirection.Value = Model.TargetWindDirection;
			ManualVariation.Value = Model.TargetVariation;
			previousSelection = ManualWeather.Value;
			previousDirection = WindDirection.Value;
		}
		previousAutomatic = value;
	}

	public void NextWeather(bool test = false)
	{
		ChooseWeather(AtmosphereModel.Cycle(Model.TargetKind, 1), WindDirection.Value, test);
	}

	private void OnApplicationQuit()
	{
		Clock?.Save();
	}

	private void OnDisable()
	{
		Clock?.Save();
		Visuals?.ClearScene();
		Menu?.Close();
		Layout?.ReleaseNative();
		TestView?.Close();
		diagnostics?.Close();
		Landings.Reset();
	}

	private void OnDestroy()
	{
		diagnostics?.Dispose();
		guidance?.Dispose();
		ApproachMarkers.Uninstall();
		ApproachZones.Uninstall();
		approachLights.Dispose();
		TestView?.Dispose();
		Menu?.Dispose();
		Layout?.Dispose();
		Hud?.Dispose();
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
