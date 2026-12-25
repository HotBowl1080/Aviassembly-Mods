using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class PistonEngineAddons : IDisposable
{
	private readonly struct EngineSnapshot
	{
		internal readonly bool Changed;

		internal readonly float Thrust;

		internal readonly float FuelConsumption;

		internal EngineSnapshot(Engine engine)
		{
			Changed = true;
			Thrust = engine.thrust;
			FuelConsumption = engine.fuelConsumption;
		}
	}

	private const string TurboSuffix = "_BCOTurbo";

	private const string PropSuffix = "_BCOClimbProp";

	private const string CloneSuffix = "(Clone)";

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.pistonaddons");

	private readonly Dictionary<string, GameObject> variants = new Dictionary<string, GameObject>();

	private static PistonEngineAddons current;

	private ManualLogSource log;

	private GameObject templates;

	public static PistonEngineAddons Install(ManualLogSource log)
	{
		PistonEngineAddons pistonEngineAddons = new PistonEngineAddons
		{
			log = log
		};
		try
		{
			current = pistonEngineAddons;
			pistonEngineAddons.Patch(typeof(PartPrefabs), "Awake", null, "CreateVariants");
			pistonEngineAddons.Patch(typeof(PartPrefabs), "GetPartPrefab", null, "ResolveVariant");
			pistonEngineAddons.Patch(typeof(ResearchManager), "FindPart", "ResolveResearchPart");
			pistonEngineAddons.Patch(typeof(PartSettingsPanel), "OpenSettings", null, "AddSettingsPage");
			pistonEngineAddons.Patch(typeof(Engine), "set_currentThrottle", "LimitPistonThrottle");
			pistonEngineAddons.Patch(typeof(ButtonPrompt), "SetContent", "ShowFlightPrompt");
			pistonEngineAddons.Patch(typeof(Engine), "UpdatePart", "ApplyPerformance", null, "RestorePerformance");
			pistonEngineAddons.Patch(typeof(Engine), "GetThrustAtSpeed", null, "PreviewThrust");
			return pistonEngineAddons;
		}
		catch (Exception arg)
		{
			pistonEngineAddons.Dispose();
			log.LogError($"Could not install piston engine add-ons: {arg}");
			return null;
		}
	}

	private void Patch(Type type, string target, string prefix = null, string postfix = null, string finalizer = null)
	{
		harmony.Patch(AccessTools.DeclaredMethod(type, target), (prefix == null) ? null : new HarmonyMethod(typeof(PistonEngineAddons), prefix), (postfix == null) ? null : new HarmonyMethod(typeof(PistonEngineAddons), postfix), null, (finalizer == null) ? null : new HarmonyMethod(typeof(PistonEngineAddons), finalizer), null);
	}

	private static bool ShowFlightPrompt(string __0)
	{
		return __0 != "Reverse_thrust";
	}

	private static void CreateVariants(List<GameObject> ___allPartPrefabs)
	{
		if ((bool)current.templates)
		{
			return;
		}
		GameObject gameObject = new GameObject("BackCountry Piston Engine Templates");
		gameObject.SetActive(value: false);
		UnityEngine.Object.DontDestroyOnLoad(gameObject);
		current.templates = gameObject;
		try
		{
			foreach (GameObject ___allPartPrefab in ___allPartPrefabs)
			{
				if ((bool)___allPartPrefab && Supported(___allPartPrefab.name) != PistonFittings.None && IsPiston(___allPartPrefab.GetComponentInChildren<Engine>(includeInactive: true)))
				{
					BuildingPart component = ___allPartPrefab.GetComponent<BuildingPart>();
					current.CreateVariant(component, PistonFittings.ClimbProp);
					if ((Supported(___allPartPrefab.name) & PistonFittings.Turbo) != 0)
					{
						current.CreateVariant(component, PistonFittings.Turbo);
						current.CreateVariant(component, PistonFittings.Turbo | PistonFittings.ClimbProp);
					}
				}
			}
			current.log.LogInfo($"Registered {current.variants.Count} piston engine add-on configurations.");
		}
		catch (Exception arg)
		{
			current.variants.Clear();
			UnityEngine.Object.Destroy(gameObject);
			current.templates = null;
			current.log.LogError($"Could not build piston engine add-ons: {arg}");
		}
	}

	private void CreateVariant(BuildingPart stock, PistonFittings fittings)
	{
		string text = VariantId(stock.name, fittings);
		if (!variants.ContainsKey(text))
		{
			GameObject gameObject = UnityEngine.Object.Instantiate(stock.gameObject, templates.transform, worldPositionStays: false);
			gameObject.name = text;
			BuildingPart component = gameObject.GetComponent<BuildingPart>();
			Engine componentInChildren = gameObject.GetComponentInChildren<Engine>(includeInactive: true);
			AttachFittings(component, componentInChildren, stock.name, fittings);
			variants.Add(text, gameObject);
		}
	}

	private static PistonFittings Supported(string baseId)
	{
		switch (baseId)
		{
		case "WoodEngine":
			return PistonFittings.ClimbProp;
		case "Engine":
		case "SmallPropEngine":
			return PistonFittings.Turbo | PistonFittings.ClimbProp;
		default:
			return PistonFittings.None;
		}
	}

	private static bool IsPiston(Engine engine)
	{
		if ((bool)engine && !engine.electricEngine && !engine.helicopterRotor)
		{
			return !engine.useAfterburner;
		}
		return false;
	}

	private static void LimitPistonThrottle(Engine __instance, ref float __0)
	{
		if (!(__0 >= 0f) && IsPiston(__instance))
		{
			BuildingPart componentInParent = __instance.GetComponentInParent<BuildingPart>();
			if ((bool)componentInParent && Supported(BaseId(componentInParent.name)) != PistonFittings.None)
			{
				__0 = 0f;
			}
		}
	}

	internal static string VariantId(string baseId, PistonFittings fittings)
	{
		return baseId + (((fittings & PistonFittings.Turbo) != 0) ? "_BCOTurbo" : "") + (((fittings & PistonFittings.ClimbProp) != 0) ? "_BCOClimbProp" : "");
	}

	internal static string BaseId(string currentId)
	{
		string text = currentId.Replace("(Clone)", "");
		if (text.EndsWith("_BCOClimbProp", StringComparison.Ordinal))
		{
			text = text.Substring(0, text.Length - "_BCOClimbProp".Length);
		}
		if (text.EndsWith("_BCOTurbo", StringComparison.Ordinal))
		{
			text = text.Substring(0, text.Length - "_BCOTurbo".Length);
		}
		return text;
	}

	private static void ResolveVariant(string __0, ref GameObject __result)
	{
		if (!__result && current.variants.TryGetValue(__0.Replace("(Clone)", ""), out var value))
		{
			__result = value;
		}
	}

	private static void ResolveResearchPart(ref string __0)
	{
		if (!string.IsNullOrEmpty(__0) && current.variants.ContainsKey(__0.Replace("(Clone)", "")))
		{
			__0 = BaseId(__0);
		}
	}

	private static void AddSettingsPage(PartSettingsPanel __instance, PlanePart __0, bool __1)
	{
		if (__1 || !__instance.content || !(__0 is Engine engine) || !IsPiston(engine))
		{
			return;
		}
		BuildingPart componentInParent = engine.GetComponentInParent<BuildingPart>();
		if ((bool)componentInParent)
		{
			string baseId = BaseId(componentInParent.name);
			PistonFittings pistonFittings = Supported(baseId);
			if (pistonFittings != PistonFittings.None && current.variants.ContainsKey(VariantId(baseId, PistonFittings.ClimbProp)))
			{
				PistonEngineAddonPanel.Attach(__instance, componentInParent, engine, baseId, pistonFittings);
			}
		}
	}

	internal static PistonFittings GetFittings(Engine engine)
	{
		if (!engine.TryGetComponent<PistonEngineFitting>(out var component))
		{
			return PistonFittings.None;
		}
		return component.Fittings;
	}

	internal static void SetFittings(BuildingPart part, Engine engine, string baseId, PistonFittings fittings)
	{
		fittings &= Supported(baseId);
		if (fittings == PistonFittings.None || current.variants.ContainsKey(VariantId(baseId, fittings)))
		{
			AttachFittings(part, engine, baseId, fittings);
		}
	}

	private static void AttachFittings(BuildingPart part, Engine engine, string baseId, PistonFittings fittings)
	{
		string text = (part.name.EndsWith("(Clone)", StringComparison.Ordinal) ? "(Clone)" : "");
		if (!engine.TryGetComponent<PistonEngineFitting>(out var component))
		{
			component = engine.gameObject.AddComponent<PistonEngineFitting>();
		}
		component.Apply(engine, fittings);
		part.gameObject.name = VariantId(baseId, fittings) + text;
	}

	private static void ApplyPerformance(Engine __instance, out EngineSnapshot __state)
	{
		__state = default;
		if ((bool)__instance.rb && __instance.TryGetComponent<PistonEngineFitting>(out var component) && component.Fittings != PistonFittings.None)
		{
			Vector2 performance = component.GetPerformance(__instance.transform.position.y, __instance.rb.linearVelocity.magnitude);
			__state = new EngineSnapshot(__instance);
			__instance.thrust *= performance.x;
			__instance.fuelConsumption *= performance.y;
		}
	}

	private static void RestorePerformance(Engine __instance, EngineSnapshot __state)
	{
		if (__state.Changed)
		{
			__instance.thrust = __state.Thrust;
			__instance.fuelConsumption = __state.FuelConsumption;
		}
	}

	private static void PreviewThrust(Engine __instance, float __0, ref float __result)
	{
		if (__instance.TryGetComponent<PistonEngineFitting>(out var component))
		{
			__result *= component.GetPerformance(__instance.rb ? __instance.transform.position.y : 0f, __0).x;
		}
	}

	public void Dispose()
	{
		harmony.UnpatchSelf();
		if ((bool)templates)
		{
			UnityEngine.Object.Destroy(templates);
		}
		variants.Clear();
		current = null;
	}
}
