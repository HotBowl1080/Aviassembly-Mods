using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("com.andrewstack.aviassembly.flaps", "Flap Mod", "0.23.1")]
public class FlapsPlugin : BaseUnityPlugin
{
	internal static readonly List<FlapMarker> fittedWings = new List<FlapMarker>();

	internal static FlyingUIController flightUI;

	internal static GameObject template;

	internal static FlapsPlugin instance;

	internal static PlaneContainer activePlane;

	internal static bool spoilersRequested;

	private readonly FlapFlightInput flapInput = new FlapFlightInput();

	internal static int stage { get; private set; }

	internal static bool ShowSelector
	{
		get
		{
			if (!activePlane || !activePlane.FlightModeInitialized || ((bool)flightUI && flightUI.UIOpen))
			{
				return false;
			}
			foreach (FlapMarker fittedWing in fittedWings)
			{
				if ((bool)fittedWing && fittedWing.HasFlaps && fittedWing.CanOperate(activePlane))
				{
					return true;
				}
			}
			return false;
		}
	}

	internal static bool Supports(Wing wing)
	{
		if (!wing || !wing.orientation || WingFlapIds.Of(wing.name) == 0)
		{
			return false;
		}
		WingVisual componentInChildren = wing.GetComponentInChildren<WingVisual>(includeInactive: true);
		return (bool)componentInChildren && (bool)componentInChildren.controlSurface;
	}

	internal static bool SupportsSpoilers(Wing wing)
	{
		return (bool)wing && WingFlapIds.Of(wing.name) == 1;
	}

	internal static void LogDetail(string message)
	{
		if ((bool)instance)
		{
			instance.Logger.LogInfo(message);
		}
	}

	private void Awake()
	{
		instance = this;
		new Harmony("com.andrewstack.aviassembly.flaps").PatchAll();
	}

	private void Update()
	{
		PlaneContainer planeContainer = Singleton<PlaneContainer>.Instance;
		if (GameManager.gameMode != GameMode.Flying || !planeContainer || !planeContainer.FlightModeInitialized)
		{
			planeContainer = null;
		}
		if (planeContainer != activePlane)
		{
			activePlane = planeContainer;
			stage = 0;
			flapInput.Reset();
		}
		InputManager inputManager = Singleton<InputManager>.Instance;
		float num = 0f;
		if ((bool)activePlane && activePlane.planeParts != null)
		{
			foreach (PlanePart planePart in activePlane.planeParts)
			{
				Engine engine = planePart as Engine;
				if ((bool)engine && engine.isActiveAndEnabled)
				{
					num = Mathf.Max(num, engine.currentThrottle);
				}
			}
		}
		spoilersRequested = (bool)activePlane && activePlane.FlightModeInitialized && (bool)inputManager && inputManager.throttleInput < 0f && num <= 0.02f && (!flightUI || !flightUI.UIOpen);
		int num2 = flapInput.ReadStep(ShowSelector && FlapFlightInput.Allowed);
		if (num2 != 0)
		{
			SelectStage(stage + num2);
		}
	}

	internal static void SelectStage(int desired)
	{
		if (ShowSelector && FlapFlightInput.Allowed)
		{
			stage = Mathf.Clamp(desired, 0, BigWingPreset.FlapAngles.Length - 1);
		}
	}

	internal static GameObject FindTemplate()
	{
		if ((bool)template)
		{
			return template;
		}
		Engine[] array = Resources.FindObjectsOfTypeAll<Engine>();
		foreach (Engine engine in array)
		{
			if ((bool)engine && (bool)engine.settingsPrefab && (bool)engine.settingsPrefab.GetComponent<EngineSettings>())
			{
				return template = engine.settingsPrefab;
			}
		}
		return null;
	}
}
