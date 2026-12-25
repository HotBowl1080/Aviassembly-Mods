using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class FlightHud : IDisposable
{
	private GameObject root;

	private CanvasGroup group;

	private RectTransform weather;

	private RectTransform altitudeCap;

	private TMP_Text condition;

	private TMP_Text shortcut;

	private TMP_Text windSpeed;

	private TMP_Text altitude;

	private WindArrow windArrow;

	private WeatherSymbol symbol;

	private Button weatherButton;

	private static readonly string[] Conditions = new string[8] { "Clear", "Partly cloudy", "Overcast", "Breezy", "Gusty", "Light rain", "Distant storms", "Marginal VFR" };

	public Canvas Canvas { get; private set; }

	public static string WeatherName(WeatherKind kind)
	{
		return Conditions[(int)AtmosphereModel.NormalizeKind(kind)];
	}

	private bool Create()
	{
		TMP_FontAsset tMP_FontAsset = null;
		TMP_Text[] array = Resources.FindObjectsOfTypeAll<TMP_Text>();
		foreach (TMP_Text tMP_Text in array)
		{
			if ((bool)tMP_Text.font && tMP_Text.font.name == "Alatsi-Regular SDF")
			{
				tMP_FontAsset = tMP_Text.font;
				break;
			}
		}
		if (!tMP_FontAsset)
		{
			return false;
		}
		root = new GameObject("Atmosphere Weather HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup), typeof(GraphicRaycaster));
		Canvas = root.GetComponent<Canvas>();
		Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		Canvas.sortingOrder = 1;
		CanvasScaler component = root.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component.referenceResolution = new Vector2(1920f, 1080f);
		component.matchWidthOrHeight = 1f;
		group = root.GetComponent<CanvasGroup>();
		weather = InstrumentUi.Rect(root.transform, "Weather instrument", Vector2.zero, new Vector2(286f, 40f));
		RectTransform rectTransform = weather;
		RectTransform rectTransform2 = weather;
		Vector2 vector = (weather.pivot = new Vector2(0f, 1f));
		Vector2 anchorMin = (rectTransform2.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		weatherButton = InstrumentButton.Create(weather);
		weatherButton.onClick.AddListener(() =>
		{
			Plugin.Instance?.Menu?.Open();
		});
		RectTransform rectTransform3 = weatherButton.targetGraphic.rectTransform;
		symbol = InstrumentUi.Rect(rectTransform3, "Weather symbol", new Vector2(-122f, -20f), new Vector2(33f, 33f)).gameObject.AddComponent<WeatherSymbol>();
		symbol.raycastTarget = false;
		condition = InstrumentUi.Text(rectTransform3, tMP_FontAsset, "Weather condition", new Vector2(-50f, -20f), new Vector2(108f, 32f), 21f);
		condition.enableAutoSizing = true;
		condition.fontSizeMin = 15f;
		condition.fontSizeMax = 21f;
		condition.alignment = TextAlignmentOptions.Left;
		windArrow = WindArrow.Create(rectTransform3, "Wind arrow", new Vector2(20f, -20f), 20f);
		windSpeed = InstrumentUi.Text(rectTransform3, tMP_FontAsset, "Wind speed", new Vector2(62f, -20f), new Vector2(58f, 30f), 19f);
		RectTransform parent = InstrumentUi.Face(rectTransform3, "Weather key", new Vector2(114f, -20f), new Vector2(46f, 27f), inset: true);
		shortcut = InstrumentUi.Text(parent, tMP_FontAsset, "Weather shortcut", new Vector2(0f, -13.5f), new Vector2(41f, 25f), 17f);
		shortcut.color = Color.white;
		shortcut.enableAutoSizing = true;
		shortcut.fontSizeMin = 10f;
		shortcut.fontSizeMax = 17f;
		altitudeCap = InstrumentUi.Rect(root.transform, "Exact altitude cap", Vector2.zero, Vector2.one);
		RectTransform rectTransform4 = altitudeCap;
		anchorMin = (altitudeCap.anchorMax = Vector2.zero);
		rectTransform4.anchorMin = anchorMin;
		InstrumentTab instrumentTab = altitudeCap.gameObject.AddComponent<InstrumentTab>();
		instrumentTab.color = new Color32(238, 166, 68, byte.MaxValue);
		instrumentTab.raycastTarget = false;
		altitude = InstrumentUi.Text(altitudeCap, tMP_FontAsset, "Altitude", Vector2.zero, Vector2.one, 16f);
		altitude.fontStyle = FontStyles.Bold;
		altitude.enableAutoSizing = true;
		RectTransform rectTransform5 = altitude.rectTransform;
		rectTransform5.anchorMin = Vector2.zero;
		rectTransform5.anchorMax = Vector2.one;
		rectTransform5.offsetMin = new Vector2(2f, 0f);
		rectTransform5.offsetMax = new Vector2(-2f, 0f);
		return true;
	}

	public void Tick(PlaneContainer plane, AtmosphereModel model, float uiScale, bool visible)
	{
		if (!root && !Create())
		{
			return;
		}
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		float num;
		if (visible)
		{
			if ((bool)nativeFlightUi && (bool)nativeFlightUi.HUD)
			{
				num = (nativeFlightUi.HUD.gameObject.activeInHierarchy ? nativeFlightUi.HUD.alpha : 0f);
			}
			else
			{
				num = 1f;
			}
		}
		else
		{
			num = 0f;
		}
		group.alpha = num;
		CanvasGroup canvasGroup = group;
		bool blocksRaycasts = (group.interactable = num > 0.95f);
		canvasGroup.blocksRaycasts = blocksRaycasts;
		if (num <= 0f)
		{
			if (altitudeCap.gameObject.activeSelf)
			{
				altitudeCap.gameObject.SetActive(value: false);
			}
			return;
		}
		weather.anchoredPosition = NativeHudLayout.GetWeatherOrigin(Canvas);
		weather.localScale = Vector3.one * (FlightTelemetry.Finite(uiScale) ? Mathf.Clamp(uiScale, 0.85f, 1.25f) : 1f);
		Vector3 wind = WeatherReadout.LocalWind(plane, model);
		windArrow.Set(wind, WeatherReadout.ArrowReference(plane));
		windSpeed.text = WeatherReadout.Speed(wind);
		condition.text = WeatherName(model.CurrentKind);
		symbol.Set(model.CurrentKind);
		shortcut.text = Plugin.Instance.MenuShortcutLabel;
		float heightUnitsPerWorldUnit = NativeHudLayout.HeightUnitsPerWorldUnit;
		bool flag2 = NativeHudLayout.AltitudeTape(Canvas, out var tape) && tape.width >= 8f;
		if (altitudeCap.gameObject.activeSelf != flag2)
		{
			altitudeCap.gameObject.SetActive(flag2);
		}
		if (flag2)
		{
			altitude.text = ((FlightTelemetry.TryAltitude(plane, out var num2) && FlightTelemetry.Finite(heightUnitsPerWorldUnit)) ? (num2 * heightUnitsPerWorldUnit).ToString("0.0") : "-");
			Vector2 sizeDelta = new Vector2(tape.width, Mathf.Clamp(tape.width * 0.38f, 16f, 28f));
			RectTransform rectTransform = altitudeCap;
			Vector2 anchorMin = (altitudeCap.anchorMax = Vector2.zero);
			rectTransform.anchorMin = anchorMin;
			altitudeCap.pivot = Vector2.one * 0.5f;
			altitudeCap.localScale = Vector3.one;
			altitudeCap.sizeDelta = sizeDelta;
			altitudeCap.anchoredPosition = new Vector2(tape.center.x, tape.yMax + 2f + sizeDelta.y * 0.5f);
			float num3 = sizeDelta.y * 0.72f;
			altitude.fontSizeMin = num3 * 0.62f;
			altitude.fontSizeMax = num3;
			altitude.fontSize = num3;
		}
	}

	public void Dispose()
	{
		if ((bool)root)
		{
			UnityEngine.Object.Destroy(root);
		}
		root = null;
		Canvas = null;
	}
}
