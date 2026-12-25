using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[HarmonyPatch(typeof(PartSettingsPanel), "OpenSettings")]
internal static class WingUpgradeMenu
{
	private static FlapOptionCircle Circle(RectTransform parent, bool outline, float size)
	{
		GameObject gameObject = new GameObject(outline ? "Upgrade outline" : "Upgrade dot", typeof(RectTransform), typeof(FlapOptionCircle));
		FlapOptionCircle component = gameObject.GetComponent<FlapOptionCircle>();
		component.outline = outline;
		component.color = (outline ? new Color(0.34f, 0.34f, 0.34f) : new Color(0.12f, 0.12f, 0.12f));
		component.raycastTarget = false;
		RectTransform rectTransform = component.rectTransform;
		rectTransform.SetParent(parent, worldPositionStays: false);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 0.5f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0.5f, 0.5f);
		rectTransform.anchoredPosition = new Vector2(17f, 0f);
		rectTransform.sizeDelta = new Vector2(size, size);
		return component;
	}

	private static TMP_Text Label(TMP_Text source, RectTransform parent, int row, float height)
	{
		TMP_Text tMP_Text = UnityEngine.Object.Instantiate(source, parent, worldPositionStays: false);
		tMP_Text.gameObject.SetActive(value: true);
		RectTransform rectTransform = tMP_Text.rectTransform;
		rectTransform.anchorMin = new Vector2(0f, 1f);
		rectTransform.anchorMax = new Vector2(1f, 1f);
		rectTransform.pivot = new Vector2(0.5f, 1f);
		rectTransform.anchoredPosition = new Vector2(0f, (float)(-row) * 34f);
		rectTransform.sizeDelta = new Vector2(-12f, height);
		tMP_Text.margin = Vector4.zero;
		tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
		tMP_Text.raycastTarget = false;
		tMP_Text.enableAutoSizing = true;
		tMP_Text.fontSizeMin = 12f;
		tMP_Text.fontSizeMax = 18f;
		return tMP_Text;
	}

	private static void Row(RectTransform body, TMP_Text source, ColorBlock colors, WingUpgrades state, WingUpgradeOptions option, string name, int index, TMP_Text status, PartPlacer placer, WingUpgradeMenuRefresh live)
	{
		GameObject gameObject = new GameObject("Flap Mod " + name + " purchase", typeof(RectTransform), typeof(Image), typeof(Toggle));
		RectTransform rectTransform = (RectTransform)gameObject.transform;
		rectTransform.SetParent(body, worldPositionStays: false);
		rectTransform.anchorMin = new Vector2(0f, 1f);
		rectTransform.anchorMax = new Vector2(1f, 1f);
		rectTransform.pivot = new Vector2(0.5f, 1f);
		rectTransform.sizeDelta = new Vector2(0f, 32f);
		rectTransform.anchoredPosition = new Vector2(0f, (float)(-index) * 34f);
		gameObject.GetComponent<Image>().color = Color.clear;
		Toggle toggle = gameObject.GetComponent<Toggle>();
		FlapOptionCircle flapOptionCircle = Circle(rectTransform, outline: true, 20f);
		FlapOptionCircle dot = Circle(flapOptionCircle.rectTransform, outline: false, 10f);
		RectTransform rectTransform2 = dot.rectTransform;
		Vector2 anchorMin = (dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform2.anchorMin = anchorMin;
		dot.rectTransform.anchoredPosition = Vector2.zero;
		toggle.targetGraphic = flapOptionCircle;
		toggle.graphic = dot;
		toggle.colors = colors;
		toggle.toggleTransition = Toggle.ToggleTransition.None;
		TMP_Text label = Label(source, rectTransform, 0, 32f);
		label.rectTransform.offsetMin = new Vector2(36f, -32f);
		label.rectTransform.offsetMax = new Vector2(-4f, 0f);
		Action refresh = () =>
		{
			if ((bool)state)
			{
				bool flag = (state.Options & option) != 0;
				toggle.SetIsOnWithoutNotify(flag);
				dot.canvasRenderer.SetAlpha(flag ? 1f : 0f);
				List<WingUpgrades> list = WingUpgradeMirroring.Group(state, placer);
				float num = 0f;
				bool flag2 = true;
				foreach (WingUpgrades item in list)
				{
					if ((item.Options & option) != 0 == flag)
					{
						num += item.UnitPrice;
						flag2 &= item.Part.hasBeenPlaced;
					}
				}
				bool flag3 = (bool)Singleton<GameManager>.Instance && Singleton<GameManager>.Instance.gameModeData.creativeMode;
				string text = num.ToString("#,0.##", CultureInfo.InvariantCulture);
				label.text = name + (flag ? ("  -$" + text + ((flag2 && !flag3) ? " refund" : " value")) : ("  +$" + text)) + ((list.Count > 1) ? " (pair)" : "");
			}
		};
		refresh();
		live.refresh = (Action)Delegate.Combine(live.refresh, refresh);
		toggle.onValueChanged.AddListener((bool selected) =>
		{
			if ((bool)state)
			{
				List<WingUpgrades> list = WingUpgradeMirroring.Group(state, placer);
				bool flag = WingUpgrades.TrySetGroup(list, option, selected, out var error);
				refresh();
				status.text = ((!flag) ? error : ((list.Count > 1) ? "25% per wing; mirrored settings" : "25% of base wing price per upgrade"));
				status.color = (flag ? source.color : new Color(0.7f, 0.14f, 0.14f));
			}
		});
	}

	private static bool Prefix(PartSettingsPanel __instance, PlanePart __0, bool __1)
	{
		Wing wing = __0 as Wing;
		if (!FlapsPlugin.Supports(wing) | __1)
		{
			return true;
		}
		GameObject gameObject = FlapsPlugin.FindTemplate();
		if (!gameObject)
		{
			return true;
		}
		WingUpgrades state = WingUpgrades.Ensure(wing);
		if ((bool)__instance.content)
		{
			UnityEngine.Object.Destroy(__instance.content.gameObject);
		}
		GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject);
		gameObject2.transform.SetParent(__instance.transform, worldPositionStays: false);
		gameObject2.transform.localScale = Vector3.one;
		RectTransform rectTransform = (__instance.content = (RectTransform)gameObject2.transform);
		EngineSettings component = gameObject2.GetComponent<EngineSettings>();
		component.enabled = false;
		TMP_Text tMP_Text = Array.Find(gameObject2.GetComponentsInChildren<TMP_Text>(includeInactive: true), (TMP_Text t) => t.name == "InvertLabel");
		if (!tMP_Text)
		{
			throw new InvalidOperationException("Flap Mod settings label is missing");
		}
		ColorBlock colors = component.invertToggle.colors;
		LayoutGroup[] components = gameObject2.GetComponents<LayoutGroup>();
		foreach (LayoutGroup layoutGroup in components)
		{
			layoutGroup.enabled = false;
		}
		ContentSizeFitter component2 = gameObject2.GetComponent<ContentSizeFitter>();
		if ((bool)component2)
		{
			component2.enabled = false;
		}
		for (int num2 = 0; num2 < rectTransform.childCount; num2++)
		{
			rectTransform.GetChild(num2).gameObject.SetActive(value: false);
		}
		int num3 = ((!FlapsPlugin.SupportsSpoilers(wing)) ? 1 : 2);
		rectTransform.sizeDelta = new Vector2(280f, (float)num3 * 34f + 26f);
		TMP_Text tMP_Text2 = Label(tMP_Text, rectTransform, num3, 24f);
		tMP_Text2.text = "25% of base wing price per upgrade";
		tMP_Text2.fontSizeMax = 13f;
		WingUpgradeMenuRefresh live = gameObject2.AddComponent<WingUpgradeMenuRefresh>();
		Row(rectTransform, tMP_Text, colors, state, WingUpgradeOptions.Flaps, "Flaps", 0, tMP_Text2, __instance.partPlacer, live);
		if (num3 == 2)
		{
			Row(rectTransform, tMP_Text, colors, state, WingUpgradeOptions.Spoilers, "Spoilers", 1, tMP_Text2, __instance.partPlacer, live);
		}
		__instance.Update();
		return false;
	}
}
