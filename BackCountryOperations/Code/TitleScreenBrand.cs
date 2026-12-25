using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MachWorks.BackCountryOperations;

internal sealed class TitleScreenBrand : IDisposable
{
	private const string LabelName = "BackCountry Operations title";

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.title");

	private readonly ManualLogSource logger;

	private static TitleScreenBrand active;

	private GameObject badge;

	private RectTransform subtitle;

	private RectTransform menuRect;

	private Canvas rootCanvas;

	private MainMenu stockMenu;

	private TitleScreenBrand(ManualLogSource logger)
	{
		this.logger = logger;
	}

	internal static TitleScreenBrand Install(ManualLogSource logger)
	{
		TitleScreenBrand titleScreenBrand = new TitleScreenBrand(logger);
		try
		{
			MethodInfo methodInfo = AccessTools.DeclaredMethod(typeof(MainMenu), "Start", Type.EmptyTypes);
			if (methodInfo == null)
			{
				throw new MissingMethodException("MainMenu", "Start");
			}
			titleScreenBrand.harmony.Patch(methodInfo, null, new HarmonyMethod(typeof(TitleScreenBrand), "AfterMenuStart"));
			active = titleScreenBrand;
			return titleScreenBrand;
		}
		catch (Exception ex)
		{
			logger.LogWarning("Could not enable the BackCountry title label: " + ex.Message);
			return null;
		}
	}

	private static void AfterMenuStart(MainMenu __instance)
	{
		active?.AddBadge(__instance);
	}

	private void AddBadge(MainMenu instance)
	{
		GameObject mainMenu = instance.mainMenu;
		if (mainMenu == null || badge != null)
		{
			return;
		}
		try
		{
			Canvas componentInParent = mainMenu.GetComponentInParent<Canvas>();
			if (!(componentInParent == null))
			{
				rootCanvas = componentInParent.rootCanvas;
				menuRect = rootCanvas.transform as RectTransform;
				if (!(menuRect == null))
				{
					stockMenu = instance;
					TMP_Text componentInChildren = mainMenu.GetComponentInChildren<TMP_Text>(includeInactive: true);
					badge = new GameObject("BackCountry Operations title", typeof(RectTransform));
					subtitle = (RectTransform)badge.transform;
					subtitle.SetParent(menuRect, worldPositionStays: false);
					TMP_FontAsset font = ((componentInChildren != null) ? componentInChildren.font : null);
					AddText("Subtitle shadow", font, new Color(0.04f, 0.2f, 0.32f, 0.85f), new Vector2(2f, -3f));
					AddText("Subtitle", font, new Color(1f, 0.92f, 0.74f, 1f), Vector2.zero);
					AddStripe("Left wing stripe", 0f, 0.085f);
					AddStripe("Right wing stripe", 0.915f, 1f);
					PositionSubtitle();
					Canvas.willRenderCanvases -= PositionSubtitle;
					Canvas.willRenderCanvases += PositionSubtitle;
					logger.LogInfo("BackCountry Operations title subtitle added.");
				}
			}
		}
		catch (Exception ex)
		{
			if (badge != null)
			{
				UnityEngine.Object.Destroy(badge);
			}
			badge = null;
			logger.LogWarning("Could not add the BackCountry title label: " + ex.Message);
		}
	}

	private void AddText(string name, TMP_FontAsset font, Color color, Vector2 offset)
	{
		TextMeshProUGUI component = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
		component.rectTransform.SetParent(subtitle, worldPositionStays: false);
		component.rectTransform.anchorMin = new Vector2(0.105f, 0f);
		component.rectTransform.anchorMax = new Vector2(0.895f, 1f);
		RectTransform rectTransform = component.rectTransform;
		Vector2 offsetMin = (component.rectTransform.offsetMax = offset);
		rectTransform.offsetMin = offsetMin;
		if (font != null)
		{
			component.font = font;
		}
		component.text = "BackCountry Operations";
		component.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
		component.alignment = TextAlignmentOptions.Center;
		component.characterSpacing = 6f;
		component.color = color;
		component.enableAutoSizing = true;
		component.fontSizeMin = 12f;
		component.fontSizeMax = 74f;
		component.raycastTarget = false;
	}

	private void AddStripe(string name, float left, float right)
	{
		Image component = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		component.rectTransform.SetParent(subtitle, worldPositionStays: false);
		component.rectTransform.anchorMin = new Vector2(left, 0.46f);
		component.rectTransform.anchorMax = new Vector2(right, 0.54f);
		RectTransform rectTransform = component.rectTransform;
		Vector2 offsetMin = (component.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		component.color = new Color(1f, 0.76f, 0.4f, 0.95f);
		component.raycastTarget = false;
	}

	private void PositionSubtitle()
	{
		if (subtitle == null || menuRect == null || rootCanvas == null || stockMenu == null)
		{
			return;
		}
		bool flag = (stockMenu.mainMenu != null && stockMenu.mainMenu.activeInHierarchy) || (stockMenu.playGameMenu != null && stockMenu.playGameMenu.activeInHierarchy) || (stockMenu.loadPanel != null && stockMenu.loadPanel.activeInHierarchy);
		if (badge.activeSelf != flag)
		{
			badge.SetActive(flag);
		}
		if (!flag)
		{
			return;
		}
		Rect pixelRect = rootCanvas.pixelRect;
		float num = Mathf.Min(pixelRect.width / 1920f, pixelRect.height / 1080f);
		Vector2 vector = new Vector2(pixelRect.center.x, pixelRect.yMin + pixelRect.height * 0.75f);
		Vector2 vector2 = new Vector2(348f, 29f) * num;
		Camera cam = ((rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : rootCanvas.worldCamera);
		if (RectTransformUtility.ScreenPointToLocalPointInRectangle(menuRect, vector - vector2, cam, out var localPoint) && RectTransformUtility.ScreenPointToLocalPointInRectangle(menuRect, vector + vector2, cam, out var localPoint2))
		{
			Vector3 vector3 = (localPoint + localPoint2) * 0.5f;
			Vector2 vector4 = localPoint2 - localPoint;
			if (subtitle.localPosition != vector3)
			{
				subtitle.localPosition = vector3;
			}
			if (subtitle.sizeDelta != vector4)
			{
				subtitle.sizeDelta = vector4;
			}
		}
	}

	public void Dispose()
	{
		Canvas.willRenderCanvases -= PositionSubtitle;
		if (active == this)
		{
			active = null;
		}
		if (badge != null)
		{
			UnityEngine.Object.Destroy(badge);
		}
		harmony.UnpatchSelf();
	}
}
