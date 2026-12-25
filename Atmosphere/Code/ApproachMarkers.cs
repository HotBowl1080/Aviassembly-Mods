using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aviassembly.Atmosphere;

internal static class ApproachMarkers
{
	private static Harmony patches;

	private static bool quitting;

	private static readonly Dictionary<ThottleUI, (InputManager input, Action original, Action guarded)> throttleCallbacks = new Dictionary<ThottleUI, (InputManager, Action, Action)>();

	private static readonly AccessTools.FieldRef<ThottleUI, List<ThrottleUIElement>> throttleElements = AccessTools.FieldRefAccess<ThottleUI, List<ThrottleUIElement>>("throttleUI");

	private static readonly AccessTools.FieldRef<InputManager, Action> controlListeners = AccessTools.FieldRefAccess<InputManager, Action>("ControlSchemeChanged");

	private static readonly Dictionary<HighlightInstance, (float min, float max, float fade, bool always)> limits = new Dictionary<HighlightInstance, (float, float, float, bool)>();

	private static readonly Dictionary<AirportMapIcon, ApproachRunwayLabel> labels = new Dictionary<AirportMapIcon, ApproachRunwayLabel>();

	internal static void Install()
	{
		patches = new Harmony("rylan.aviassembly.atmosphere.approachmarkers");
		quitting = false;
		Application.quitting += ReleaseThrottleCallbacks;
		patches.Patch(AccessTools.Method(typeof(MouseInput), "GetMousePosition"), new HarmonyMethod(typeof(ApproachMarkers), "CursorReady"));
		patches.Patch(AccessTools.Method(typeof(ThottleUI), "Start"), null, new HarmonyMethod(typeof(ApproachMarkers), "GuardThrottleCallback"));
		patches.Patch(AccessTools.Method(typeof(ThottleUI), "OnDestroy"), new HarmonyMethod(typeof(ApproachMarkers), "ForgetThrottleCallback"));
		patches.Patch(AccessTools.Method(typeof(ThottleUI), "RefreshLayout"), new HarmonyMethod(typeof(ApproachMarkers), "ThrottleReady"));
		patches.Patch(AccessTools.Method(typeof(DeliveryQuest), "GetCurrentStageDescription"), null, null, new HarmonyMethod(typeof(ApproachMarkers), "DeliveryDescription"));
		patches.Patch(AccessTools.Method(typeof(AiportHighlighterManager), "AddHighlightInstance"), new HarmonyMethod(typeof(ApproachMarkers), "Register"));
		patches.Patch(AccessTools.Method(typeof(AiportHighlighterManager), "RemoveHighlightInstance"), null, new HarmonyMethod(typeof(ApproachMarkers), "Restore"));
		patches.Patch(AccessTools.Method(typeof(QuestFeedbackManager), "LateUpdate"), null, new HarmonyMethod(typeof(MissionApproach), "Published"));
		patches.Patch(AccessTools.Method(typeof(Map), "OpenMap"), null, new HarmonyMethod(typeof(SandboxMapView), "Opening"));
		patches.Patch(AccessTools.Method(typeof(FlyingUIController), "ToggleWindow", new Type[2]
		{
			typeof(CanvasGroup),
			typeof(bool)
		}), null, new HarmonyMethod(typeof(SandboxMapView), "Toggled"));
		patches.Patch(AccessTools.Method(typeof(Map), "Update"), new HarmonyMethod(typeof(SandboxMapView), "BeforeMap"), new HarmonyMethod(typeof(ApproachMarkers), "MapIcons"), new HarmonyMethod(typeof(ApproachMarkers), "ChartAirports"));
	}

	private static void ReleaseThrottleCallbacks()
	{
		quitting = true;
		foreach (ThottleUI item in new List<ThottleUI>(throttleCallbacks.Keys))
		{
			ForgetThrottleCallback(item);
		}
	}

	private static void GuardThrottleCallback(ThottleUI __instance)
	{
		InputManager instance = Singleton<InputManager>.Instance;
		if (!instance || !__instance || throttleCallbacks.ContainsKey(__instance))
		{
			return;
		}
		Action action = controlListeners(instance);
		if (action == null)
		{
			return;
		}
		Delegate[] invocationList = action.GetInvocationList();
		for (int i = 0; i < invocationList.Length; i++)
		{
			Action original = (Action)invocationList[i];
			if (original.Target != __instance)
			{
				continue;
			}
			Action action2 = () =>
			{
				if (!quitting && (bool)__instance && ThrottleReady(__instance, throttleElements(__instance)))
				{
					original();
				}
			};
			instance.ControlSchemeChanged -= original;
			instance.ControlSchemeChanged += action2;
			throttleCallbacks.Add(__instance, (instance, original, action2));
			break;
		}
	}

	private static void ForgetThrottleCallback(ThottleUI __instance)
	{
		if (throttleCallbacks.TryGetValue(__instance, out (InputManager, Action, Action) value))
		{
			if ((bool)value.Item1)
			{
				value.Item1.ControlSchemeChanged -= value.Item3;
			}
			throttleCallbacks.Remove(__instance);
		}
	}

	private static bool CursorReady(Mouse ___currentMouse, ref Vector3 __result)
	{
		if (___currentMouse != null)
		{
			return true;
		}
		Mouse current = Mouse.current;
		__result = ((current == null) ? new Vector3(-1f, -1f, 0f) : ((Vector3)current.position.ReadValue()));
		return false;
	}

	private static bool ThrottleReady(ThottleUI __instance, List<ThrottleUIElement> ___throttleUI)
	{
		if (quitting || !__instance || !__instance.uiParent || !Singleton<PlaneContainer>.Instance || ___throttleUI == null)
		{
			return false;
		}
		___throttleUI.RemoveAll((ThrottleUIElement element) => !element);
		return true;
	}

	private static IEnumerable<CodeInstruction> DeliveryDescription(IEnumerable<CodeInstruction> instructions)
	{
		FieldInfo giver = AccessTools.Field(typeof(Quest), "questGiver");
		foreach (CodeInstruction instruction in instructions)
		{
			if (instruction.LoadsField(giver))
			{
				instruction.opcode = OpCodes.Call;
				instruction.operand = AccessTools.Method(typeof(ApproachMarkers), "DeliveryAirport");
			}
			yield return instruction;
		}
	}

	private static Airport DeliveryAirport(DeliveryQuest quest)
	{
		return quest.deliveryAirport ?? quest.questGiver;
	}

	private static void Register(HighlightInstance __0)
	{
		if (__0 != null && (bool)__0.prefab && !limits.ContainsKey(__0))
		{
			AiportHighlighterManager instance = Singleton<AiportHighlighterManager>.Instance;
			bool flag = (bool)instance && __0.prefab == instance.waypointPrefab;
			if (flag || ((bool)Singleton<AirportManager>.Instance && !(__0.prefab != Singleton<AirportManager>.Instance.airportHighlighterPrefab)))
			{
				limits.Add(__0, (__0.minDistance, __0.maxDistance, __0.fadeDistance, __0.alwaysVisable));
				__0.maxDistance = (flag ? 200 : 300);
				__0.minDistance = (flag ? Mathf.Min(10f, __0.minDistance) : 0f);
				__0.fadeDistance = 25f;
				__0.alwaysVisable = false;
			}
		}
	}

	private static void Restore(HighlightInstance __0)
	{
		if (__0 != null && limits.TryGetValue(__0, out (float, float, float, bool) value))
		{
			(__0.minDistance, __0.maxDistance, __0.fadeDistance, __0.alwaysVisable) = value;
			limits.Remove(__0);
		}
	}

	private static IEnumerable<CodeInstruction> ChartAirports(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo method = AccessTools.PropertyGetter(typeof(Airport), "position");
		MethodInfo method2 = AccessTools.Method(typeof(FogOfWar), "LocationDiscovered");
		MethodInfo operand = AccessTools.Method(typeof(ApproachMarkers), "ShowChartAirport");
		MethodInfo method3 = AccessTools.Method(typeof(AirportManager), "GetClosestAirport", new Type[1] { typeof(Vector3) });
		MethodInfo operand2 = AccessTools.Method(typeof(ApproachMarkers), "ChartAirport");
		FieldInfo field = AccessTools.Field(typeof(AirportMapIcon), "airport");
		List<CodeInstruction> list = new List<CodeInstruction>(instructions);
		for (int i = 1; i < list.Count; i++)
		{
			CodeInstruction codeInstruction = list[i];
			CodeInstruction codeInstruction2 = list[i - 1];
			if (codeInstruction2.Calls(method))
			{
				if (codeInstruction.Calls(method2))
				{
					codeInstruction.opcode = OpCodes.Call;
					codeInstruction.operand = operand;
				}
				else if (i + 1 < list.Count && codeInstruction.Calls(method3) && list[i + 1].StoresField(field))
				{
					codeInstruction2.opcode = OpCodes.Nop;
					codeInstruction2.operand = null;
					codeInstruction.opcode = OpCodes.Call;
					codeInstruction.operand = operand2;
				}
			}
		}
		return list;
	}

	private static bool ShowChartAirport(FogOfWar fog, Vector3 position)
	{
		return true;
	}

	private static Airport ChartAirport(AirportManager manager, Airport airport)
	{
		return airport;
	}

	private static void MapIcons(Map __instance, List<AirportMapIcon> ___airportIconInstances, Transform ___topParent)
	{
		if (___airportIconInstances != null)
		{
			foreach (AirportMapIcon ___airportIconInstance in ___airportIconInstances)
			{
				if ((bool)___airportIconInstance && ___airportIconInstance.airport != null)
				{
					Transform transform = ___airportIconInstance.transform;
					transform.localScale = Vector3.one * Mathf.Clamp(transform.localScale.x, 0.28f, 1.1f);
					if (!labels.TryGetValue(___airportIconInstance, out var value))
					{
						value = ___airportIconInstance.gameObject.AddComponent<ApproachRunwayLabel>();
						value.Icon = ___airportIconInstance;
						labels.Add(___airportIconInstance, value);
					}
					value.DrawAboveFog(___topParent);
					value.UpdateLabel();
				}
			}
		}
		SandboxMapView.AfterMap(__instance);
	}

	internal static void Forget(AirportMapIcon icon)
	{
		if ((object)icon != null)
		{
			labels.Remove(icon);
		}
	}

	internal static void Uninstall()
	{
		foreach (ThottleUI item in new List<ThottleUI>(throttleCallbacks.Keys))
		{
			(InputManager, Action, Action) tuple = throttleCallbacks[item];
			ForgetThrottleCallback(item);
			if (!quitting && (bool)item && item.isActiveAndEnabled && (bool)tuple.Item1)
			{
				tuple.Item1.ControlSchemeChanged += tuple.Item2;
			}
		}
		Application.quitting -= ReleaseThrottleCallbacks;
		patches?.UnpatchSelf();
		patches = null;
		SandboxMapView.Release();
		foreach (HighlightInstance item2 in new List<HighlightInstance>(limits.Keys))
		{
			Restore(item2);
		}
		foreach (ApproachRunwayLabel value in labels.Values)
		{
			if ((bool)value)
			{
				value.RestoreIconLayer();
				UnityEngine.Object.Destroy(value);
			}
		}
		labels.Clear();
	}
}
