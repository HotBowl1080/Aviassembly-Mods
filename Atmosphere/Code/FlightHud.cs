using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class FlightHud : IDisposable
{
	private GameObject root;

	private Canvas canvas;

	private CanvasGroup group;

	private TMP_FontAsset font;

	private RectTransform weather;

	private RectTransform warning;

	private TMP_Text condition;

	private TMP_Text shortcut;

	private TMP_Text windSpeed;

	private WindArrow windArrow;

	private WeatherSymbol symbol;

	private Button weatherButton;

	private HudWarningBadge warningBadge;

	private FlightCompass compassTape;

	private ApproachGpsPanel approachGps;

	private readonly List<Rect> occupiedHud = new List<Rect>(30);

	private bool gpsOpen;

	private bool gpsPositioned;

	private float nextGpsPosition;

	private Vector2 gpsViewport;

	private LandingRatingCard landingCard;

	private LandingResult displayedLanding;

	private bool landingPositioned;

	private float nextLandingPosition;

	private Vector2 landingViewport;

	private Image stockDiamond;

	private Image stockDiamondInk;

	private LayeredAttitudeIndicator gauge;

	private RectTransform navigationTab;

	private RectTransform altitudeFlag;

	private RectTransform rateCap;

	private RectTransform gpsTab;

	private TMP_Text gpsBearing;

	private TMP_Text gpsGuidance;

	private TMP_Text navigation;

	private TMP_Text altitude;

	private TMP_Text rate;

	private TMP_Text airspeed;

	private string advisoryTitle;

	private string advisoryDetail;

	private bool advisoryUrgent;

	public float UiScale = 1f;

	private static readonly string[] conditions = new string[8] { "Clear", "Partly cloudy", "Overcast", "Breezy", "Gusty", "Light rain", "Distant storms", "Heavy rain" };

	public Canvas Canvas => canvas;

	internal TMP_FontAsset Font => font;

	public string AttitudeText => gauge?.ReadoutText ?? "";

	internal bool ApproachGpsOpen => gpsOpen;

	public static string WeatherName(WeatherKind kind)
	{
		return conditions[Mathf.Clamp((int)kind, 0, conditions.Length - 1)];
	}

	private bool Create()
	{
		TMP_Text[] array = Resources.FindObjectsOfTypeAll<TMP_Text>();
		foreach (TMP_Text tMP_Text in array)
		{
			if ((bool)tMP_Text.font && tMP_Text.font.name == "Alatsi-Regular SDF")
			{
				font = tMP_Text.font;
				break;
			}
		}
		if (!font)
		{
			return false;
		}
		root = new GameObject("Atmosphere flight HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup), typeof(GraphicRaycaster));
		canvas = root.GetComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 1;
		CanvasScaler component = root.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component.referenceResolution = new Vector2(1920f, 1080f);
		component.matchWidthOrHeight = 1f;
		group = root.GetComponent<CanvasGroup>();
		weather = InstrumentUi.Rect(root.transform, "Weather instrument", Vector2.zero, new Vector2(286f, 40f));
		weatherButton = InstrumentButton.Create(weather);
		RectTransform rectTransform = weatherButton.targetGraphic.rectTransform;
		RectTransform rectTransform2 = InstrumentUi.Rect(rectTransform, "Weather symbol", new Vector2(-122f, -20f), new Vector2(33f, 33f));
		symbol = rectTransform2.gameObject.AddComponent<WeatherSymbol>();
		symbol.raycastTarget = false;
		condition = InstrumentUi.Text(rectTransform, font, "Weather and air", new Vector2(-50f, -20f), new Vector2(108f, 32f), 21f);
		condition.enableAutoSizing = true;
		condition.fontSizeMin = 16f;
		condition.fontSizeMax = 21f;
		condition.alignment = TextAlignmentOptions.Left;
		windArrow = WindArrow.Create(rectTransform, "Chip wind arrow", new Vector2(20f, -20f), 20f);
		windSpeed = InstrumentUi.Text(rectTransform, font, "Chip wind speed", new Vector2(62f, -20f), new Vector2(58f, 30f), 19f);
		RectTransform parent = InstrumentUi.Face(rectTransform, "Weather key", new Vector2(114f, -20f), new Vector2(46f, 27f), inset: true);
		shortcut = InstrumentUi.Text(parent, font, "Weather shortcut", new Vector2(0f, -13.5f), new Vector2(41f, 25f), 17f);
		shortcut.color = Color.white;
		shortcut.enableAutoSizing = true;
		shortcut.fontSizeMin = 10f;
		shortcut.fontSizeMax = 17f;
		weatherButton.onClick.AddListener(() =>
		{
			Plugin.Instance?.Menu?.Open();
		});
		warningBadge = HudWarningBadge.Create(root.transform, font, "Atmosphere flight advisory");
		warning = warningBadge.Rect;
		compassTape = FlightCompass.Create(root.transform, font);
		stockDiamond = InstrumentArtwork.Rect(root.transform, "Stock compass diamond", Vector2.one * 18f).gameObject.AddComponent<Image>();
		stockDiamond.raycastTarget = false;
		stockDiamond.color = new Color32(14, 27, 36, byte.MaxValue);
		stockDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
		stockDiamondInk = InstrumentArtwork.Rect(stockDiamond.transform, "Bearing color", Vector2.one * 12f).gameObject.AddComponent<Image>();
		stockDiamondInk.raycastTarget = false;
		stockDiamond.gameObject.SetActive(value: false);
		return true;
	}

	private static void TopLeft(RectTransform item, Vector2 offset, float scale)
	{
		Vector2 vector = (item.pivot = new Vector2(0f, 1f));
		Vector2 anchorMin = (item.anchorMax = vector);
		item.anchorMin = anchorMin;
		item.anchoredPosition = offset;
		item.localScale = Vector3.one * scale;
	}

	public void ShowAdvisory(string title, string detail, bool urgent)
	{
		advisoryTitle = title;
		advisoryDetail = detail;
		advisoryUrgent = urgent;
		Plugin instance = Plugin.Instance;
		if ((bool)warning && (instance?.Layout?.Visible("mod.advisory", fallback: true) ?? true))
		{
			UpdateAdvisory((object)instance != null && instance.Menu?.IsEditingLayout == true);
		}
	}

	private void UpdateAdvisory(bool editing)
	{
		bool flag = !string.IsNullOrEmpty(advisoryTitle);
		WarningGlyph next = ((advisoryTitle == "Low airflow") ? WarningGlyph.Airspeed : ((advisoryTitle == "Past lift peak" || advisoryTitle == "High wing AoA") ? WarningGlyph.Wing : WarningGlyph.Terrain));
		HudWarningBadge hudWarningBadge = warningBadge;
		string title;
		if (flag)
		{
			title = advisoryTitle;
		}
		else
		{
			title = (editing ? "Flight advisory" : null);
		}
		hudWarningBadge.Set(next, title, flag ? advisoryDetail : "Appears as needed", flag && advisoryUrgent);
	}

	public void Tick(Camera camera, PlaneContainer plane, AtmosphereModel model, bool visible = true)
	{
		if (!plane)
		{
			Dispose();
		}
		else
		{
			if (!root && !Create())
			{
				return;
			}
			Plugin instance = Plugin.Instance;
			HudLayout hudLayout = instance?.Layout;
			FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
			bool flag = (object)instance != null && instance.Menu?.IsOpen == true;
			bool flag2 = (object)instance != null && instance.Menu?.IsEditingLayout == true;
			visible = visible && (!flag | flag2);
			float num = (visible ? 1f : 0f);
			if (num > 0f && (bool)nativeFlightUi && (bool)nativeFlightUi.HUD)
			{
				num = (nativeFlightUi.HUD.gameObject.activeInHierarchy ? nativeFlightUi.HUD.alpha : 0f);
			}
			group.alpha = num;
			CanvasGroup canvasGroup = group;
			bool blocksRaycasts = (group.interactable = num > 0.95f && !flag2);
			canvasGroup.blocksRaycasts = blocksRaycasts;
			if (num <= 0f)
			{
				return;
			}
			float num2 = (FlightTelemetry.Finite(UiScale) ? Mathf.Clamp(UiScale, 0.85f, 1.25f) : 1f);
			Vector2 weatherOrigin = NativeHudLayout.GetWeatherOrigin(canvas);
			TopLeft(weather, weatherOrigin, num2);
			TopLeft(warning, weatherOrigin + Vector2.down * (46f * num2), num2);
			ApplyElement(hudLayout, "mod.weather", weather, available: true, defaultVisible: true);
			bool flag4 = !string.IsNullOrEmpty(advisoryTitle);
			UpdateAdvisory(flag2);
			ApplyElement(hudLayout, "mod.advisory", warning, flag4 | flag2, defaultVisible: true);
			condition.text = (((object)instance != null && instance.TestView?.PlayerActive == true) ? "IFR · Exit" : WeatherName(model.CurrentKind));
			Vector3 wind = WeatherReadout.LocalWind(plane, model);
			windArrow.Set(wind, WeatherReadout.ArrowReference(plane));
			windSpeed.text = WeatherReadout.Speed(wind);
			symbol.Set(model.CurrentKind);
			shortcut.text = ((instance == null) ? "O" : instance.MenuShortcutLabel);
			weatherButton.interactable = !flag2 && Plugin.GameplayInputAllowed;
			bool flag5 = hudLayout?.WideCompass ?? true;
			bool flag6 = NativeHudLayout.CompassBounds(canvas, out var bounds);
			bool flag7 = (!flag5 & flag6) && (hudLayout?.Visible("native.compass", fallback: true) ?? true);
			Vector3 position = plane.transform.position;
			float azimuth = HudProjection.Heading(plane.Forward);
			GpsFix fix = default;
			string target = null;
			ArrivalGuidance arrivalGuidance = instance?.guidance;
			bool flag8 = (arrivalGuidance != null && arrivalGuidance.TryCompassFix(position, out fix, out target)) || (arrivalGuidance?.Active == null && FlightGps.TryGet(position, out fix));
			if (flag8 && target == null)
			{
				target = (fix.IsWaypoint ? "Waypoint" : "Objective");
			}
			if (!flag8)
			{
				fix = new GpsFix(waypoint: false, float.NaN, 0f);
			}
			Vector2 size = ((RectTransform)canvas.transform).rect.size;
			UpdateCompass(hudLayout, nativeFlightUi, flag5, flag7, bounds, size, azimuth, fix, target, num2, flag2);
			bool flag9 = instance != null && (instance.ShowFlightInstruments.Value || (instance.TestView?.Active ?? false));
			bool flag10 = flag9 || (hudLayout?.PreviewGauges ?? false);
			if ((gauge == null) & flag10)
			{
				CreateInstruments();
			}
			if (gauge == null)
			{
				return;
			}
			if (!flag10)
			{
				ApplyReadings(hudLayout, speedAvailable: false, tapeAvailable: false, compassAvailable: false, detailed: false);
				return;
			}
			FlightReadings readings = FlightTelemetry.Sample(plane, model);
			float heightUnitsPerWorldUnit = NativeHudLayout.HeightUnitsPerWorldUnit;
			bool flag11 = readings.MotionValid && FlightTelemetry.Finite(heightUnitsPerWorldUnit);
			bool flag12 = NativeHudLayout.SpeedBounds(canvas, out var bounds2, out var leftLimit);
			if (flag12)
			{
				float num3 = Mathf.Min(bounds2.width, bounds2.height);
				float num4 = Mathf.Max(5f, num3 * 0.045f);
				float num5 = leftLimit - num4 - num3 * 0.5f;
				if (num5 - num3 * 0.5f < 4f)
				{
					num5 = bounds2.xMax + num4 + num3 * 0.5f;
				}
				Place(gauge.Rect, new Vector2(num5, bounds2.center.y), Vector2.one * 270f, num3 / 270f);
				airspeed.text = (readings.AirspeedValid ? ("<size=76%>AIR</size> <b>" + readings.Airspeed.ToString("0") + "</b> <size=76%>kt</size>") : "<size=76%>AIR</size> <b>-</b>");
				Vector2 center = bounds2.center + new Vector2(NativeHudLayout.AirLabelOffset * num3, num3 * 0.146f);
				Place(airspeed.rectTransform, center, new Vector2(num3 * 0.32f, num3 * 0.105f));
				Fit(airspeed, num3 * 0.086f);
				rate.text = (flag11 ? ("VS " + (readings.VerticalSpeed * heightUnitsPerWorldUnit).ToString("+0.0;-0.0;0.0") + "/s") : "VS -");
				Vector2 size2 = new Vector2(Mathf.Max(50f, num3 * 0.48f), Mathf.Clamp(num3 * 0.15f, 17f, 29f));
				Place(rateCap, new Vector2(bounds2.center.x, bounds2.yMax + 2f + size2.y * 0.5f), size2);
				Fit(rate, size2.y * 0.72f);
			}
			bool flag13 = NativeHudLayout.AltitudeMarker(canvas, out var tape, out var _);
			if (flag13)
			{
				altitude.text = (flag11 ? (readings.Altitude * heightUnitsPerWorldUnit).ToString("0.0") : "—");
				Vector2 size3 = new Vector2(tape.width, Mathf.Clamp(tape.width * 0.38f, 16f, 28f));
				Place(altitudeFlag, new Vector2(tape.center.x, tape.yMax + 2f + size3.y * 0.5f), size3);
				Fit(altitude, size3.y * 0.72f);
			}
			bool flag14 = !flag5 && !flag7 && NativeHudLayout.BaseToolbarVisible && (hudLayout?.Visible("native.compass", fallback: true) ?? true);
			if (flag7 | flag14)
			{
				float num6 = (flag14 ? (40f * num2) : (bounds.height * 0.43f));
				float num7 = (flag14 ? (86f * num2) : (bounds.width * 0.85f));
				float num8 = (flag8 ? (num6 * 4.55f) : 0f);
				float num9 = num7 + num8;
				Vector2 center3 = (flag14 ? new Vector2(weatherOrigin.x + (weather.sizeDelta.x + 4f) * num2 + num9 * 0.5f, size.y + weatherOrigin.y - num6 * 0.5f) : new Vector2(bounds.xMax + 3f + num9 * 0.5f, bounds.yMin + num6 * 0.5f));
				if (!flag14 && center3.x + num9 * 0.5f > size.x - 4f)
				{
					center3.x = bounds.xMin - 3f - num9 * 0.5f;
				}
				center3.x = Mathf.Clamp(center3.x, num9 * 0.5f + 4f, size.x - num9 * 0.5f - 4f);
				Place(navigationTab, center3, new Vector2(num9, num6));
				navigation.rectTransform.offsetMax = new Vector2(0f - num8 - 2f, 0f);
				string text = (readings.Attitude.HeadingValid ? (HudProjection.RoundedHeading(readings.Attitude.Heading).ToString("000") + "°") : "—");
				string text2 = (readings.TrackValid ? (HudProjection.RoundedHeading(readings.Track).ToString("000") + "°") : "—");
				navigation.text = "HDG  " + text + "\nTRK  " + text2;
				Fit(navigation, num6 * 0.365f);
				if (gpsTab.gameObject.activeSelf != flag8)
				{
					gpsTab.gameObject.SetActive(flag8);
				}
				if (flag8)
				{
					UpdateGps(fix, (arrivalGuidance?.Active == null && target == (fix.IsWaypoint ? "Waypoint" : "Objective")) ? null : target, readings, num7, num6);
				}
			}
			ApplyReadings(hudLayout, flag12, flag13, flag7 | flag14, flag9);
			if (!flag2 && !flag5)
			{
				NativeHudLayout.ClearFlightWarning(canvas, navigationTab);
			}
			if (flag12 && gauge.Rect.gameObject.activeSelf)
			{
				gauge.Update(readings.Attitude);
			}
		}
	}

	internal void ToggleApproachGps()
	{
		int num;
		if (!gpsOpen)
		{
			Plugin instance = Plugin.Instance;
			num = (((object)instance != null && instance.guidance?.HasFlightApproach == true) ? 1 : 0);
		}
		else
		{
			num = 0;
		}
		gpsOpen = (byte)num != 0;
		nextGpsPosition = 0f;
		if (!gpsOpen && (bool)approachGps)
		{
			approachGps.gameObject.SetActive(value: false);
		}
	}

	internal void TickApproachGps(ArrivalGuidance guidance, PlaneContainer plane, bool visible)
	{
		if (!root || !plane || guidance == null || !guidance.HasFlightApproach)
		{
			gpsOpen = false;
		}
		if (!gpsOpen || !visible || group.alpha <= 0.01f)
		{
			if ((bool)approachGps && approachGps.gameObject.activeSelf)
			{
				approachGps.gameObject.SetActive(value: false);
			}
			nextGpsPosition = 0f;
			return;
		}
		if (!approachGps)
		{
			approachGps = ApproachGpsPanel.Create((RectTransform)root.transform, font);
		}
		Vector2 size = ((RectTransform)root.transform).rect.size;
		if (gpsViewport != size || Time.unscaledTime >= nextGpsPosition)
		{
			gpsViewport = size;
			nextGpsPosition = Time.unscaledTime + 0.14f;
			gpsPositioned = PlaceFlightCard(guidance, size, approachGps.rectTransform, ApproachGpsPanel.Size, dockLeft: true);
		}
		if (approachGps.gameObject.activeSelf != gpsPositioned)
		{
			approachGps.gameObject.SetActive(gpsPositioned);
		}
		if (gpsPositioned)
		{
			ChartApproach next = guidance.FlightGpsApproach(out var legStart, out var suspended);
			approachGps.Show(next, legStart, plane.transform.position, HudProjection.Heading(plane.Forward), suspended);
		}
	}

	internal void TickLandingRating(ArrivalGuidance guidance, LandingResult result)
	{
		if (!root || group.alpha <= 0.01f || result == null)
		{
			if ((bool)landingCard && landingCard.gameObject.activeSelf)
			{
				landingCard.gameObject.SetActive(value: false);
			}
			displayedLanding = null;
			return;
		}
		if (!landingCard)
		{
			landingCard = LandingRatingCard.Create((RectTransform)root.transform, font);
		}
		Vector2 size = ((RectTransform)root.transform).rect.size;
		if (result != displayedLanding || size != landingViewport || Time.unscaledTime >= nextLandingPosition)
		{
			landingViewport = size;
			displayedLanding = result;
			nextLandingPosition = Time.unscaledTime + 0.25f;
			landingPositioned = PlaceFlightCard(guidance, size, landingCard.rectTransform, LandingRatingCard.Size(result), dockLeft: false);
		}
		if (landingCard.gameObject.activeSelf != landingPositioned)
		{
			landingCard.gameObject.SetActive(landingPositioned);
		}
		if (landingPositioned)
		{
			landingCard.Show(result);
		}
	}

	private bool PlaceFlightCard(ArrivalGuidance guidance, Vector2 viewport, RectTransform card, Vector2 dimensions, bool dockLeft)
	{
		occupiedHud.Clear();
		foreach (Transform item in root.transform)
		{
			if (item is RectTransform rectTransform && !(rectTransform == card) && (!(rectTransform.rect.width >= viewport.x * 0.92f) || !(rectTransform.rect.height >= viewport.y * 0.92f)))
			{
				Reserve(rectTransform);
			}
		}
		guidance?.ReserveGpsSpace(canvas, occupiedHud);
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		if ((bool)nativeFlightUi && (bool)nativeFlightUi.Buttons)
		{
			foreach (Transform item2 in nativeFlightUi.Buttons.transform)
			{
				Reserve(item2 as RectTransform);
			}
		}
		NativeHudLayout.ReserveAirportToolbar(canvas, occupiedHud);
		FlightWarningManager instance = Singleton<FlightWarningManager>.Instance;
		FlightWarning flightWarning = (instance ? instance.flightWarning : null);
		if ((bool)flightWarning)
		{
			Reserve(flightWarning.background ? flightWarning.background.rectTransform : (flightWarning.transform as RectTransform));
		}
		if (NativeHudLayout.CompassBounds(canvas, out var bounds))
		{
			occupiedHud.Add(bounds);
		}
		if (NativeHudLayout.SpeedBounds(canvas, out var bounds2, out var _))
		{
			occupiedHud.Add(bounds2);
		}
		if (NativeHudLayout.AltitudeMarker(canvas, out var tape, out var _))
		{
			occupiedHud.Add(tape);
		}
		float num = (FlightTelemetry.Finite(UiScale) ? Mathf.Clamp(UiScale, 0.85f, 1.15f) : 1f);
		Vector2 size = dimensions * num;
		float preferredCenter = (dockLeft ? (size.x * 0.5f + 20f) : (viewport.x * 0.5f));
		if (!ApproachHudPlacement.FindNear(viewport, size, occupiedHud, preferredCenter, out var position))
		{
			return false;
		}
		Place(card, position + new Vector2(size.x * 0.5f, (0f - size.y) * 0.5f), dimensions, num);
		return true;
		void Reserve(RectTransform item)
		{
			if (NativeHudLayout.Bounds(canvas, item, out var bounds3))
			{
				occupiedHud.Add(bounds3);
			}
		}
	}

	private void UpdateCompass(HudLayout layout, FlyingUIController native, bool wide, bool compassVisible, Rect stock, Vector2 viewport, float azimuth, GpsFix fix, string target, float scale, bool editing)
	{
		RectTransform plate = compassTape.Plate;
		if (wide)
		{
			float num = Mathf.Min(viewport.x * 0.56f, 850f * scale);
			float num2 = 74f * scale;
			float num3 = viewport.y - 14f;
			RectTransform item = (((bool)native && (bool)native.HUD) ? (native.HUD.transform.Find("Notifications/Key Prompt") as RectTransform) : null);
			if (NativeHudLayout.Bounds(canvas, item, out var bounds) && bounds.yMin > viewport.y * 0.78f && bounds.xMin < viewport.x * 0.5f + num * 0.5f && bounds.xMax > viewport.x * 0.5f - num * 0.5f)
			{
				num3 = Mathf.Min(num3, bounds.yMin - 10f);
			}
			if (NativeHudLayout.BaseToolbarVisible)
			{
				num3 = Mathf.Min(num3, viewport.y - 96f * scale);
			}
			Place(plate, new Vector2(viewport.x * 0.5f, num3 - num2 * 0.5f), new Vector2(num / scale, 74f), scale);
			ApplyElement(layout, "native.compass", plate, available: true, defaultVisible: true);
			if (plate.gameObject.activeSelf)
			{
				compassTape.Set(azimuth, fix, target);
				if (!editing)
				{
					NativeHudLayout.ClearFlightWarning(canvas, plate);
				}
			}
		}
		else if (plate.gameObject.activeSelf)
		{
			plate.gameObject.SetActive(value: false);
		}
		bool flag = compassVisible && fix.BearingValid && FlightTelemetry.Finite(azimuth);
		if (stockDiamond.gameObject.activeSelf != flag)
		{
			stockDiamond.gameObject.SetActive(flag);
		}
		if (flag)
		{
			float num4 = FlightCompass.RelativeBearing(azimuth, fix.Bearing);
			float f = num4 * (MathF.PI / 180f);
			Vector2 center = stock.center + new Vector2(Mathf.Sin(f) * stock.width * 0.41f, Mathf.Cos(f) * stock.height * 0.41f);
			Place(stockDiamond.rectTransform, center, Vector2.one * 18f);
			stockDiamondInk.color = FlightCompass.DiamondColor(num4);
		}
	}

	private void UpdateGps(GpsFix fix, string target, FlightReadings readings, float navigationWidth, float height)
	{
		gpsTab.offsetMin = new Vector2(navigationWidth + 2f, 0f);
		string text = (fix.IsWaypoint ? "Waypoint" : "Objective");
		gpsBearing.text = (fix.BearingValid ? ((target ?? ("To " + text)) + "  " + HudProjection.RoundedHeading(fix.Bearing).ToString("000") + "°") : (target ?? ("At " + text)));
		string text2 = "";
		if (fix.BearingValid && (readings.TrackValid || readings.Attitude.HeadingValid))
		{
			float num = Mathf.DeltaAngle(readings.TrackValid ? readings.Track : readings.Attitude.Heading, fix.Bearing);
			int num2 = Mathf.RoundToInt(Mathf.Abs(num));
			if (num2 > 2)
			{
				text2 = num2 + "° " + ((num < 0f) ? "left" : "right");
			}
			else
			{
				text2 = (readings.TrackValid ? "On course" : "Ahead");
			}
		}
		gpsGuidance.text = ((text2.Length == 0) ? fix.RangeText : (text2 + "  ·  " + fix.RangeText));
		Fit(gpsBearing, height * 0.37f);
		Fit(gpsGuidance, height * 0.32f);
	}

	private void ApplyReadings(HudLayout layout, bool speedAvailable, bool tapeAvailable, bool compassAvailable, bool detailed)
	{
		ApplyElement(layout, "mod.attitude", gauge.Rect, speedAvailable, detailed);
		ApplyElement(layout, "mod.air", airspeed.rectTransform, speedAvailable, detailed);
		ApplyElement(layout, "mod.altitude", altitudeFlag, tapeAvailable, detailed);
		ApplyElement(layout, "mod.vs", rateCap, speedAvailable, detailed);
		ApplyElement(layout, "mod.navigation", navigationTab, compassAvailable, detailed);
	}

	private static void ApplyElement(HudLayout layout, string id, RectTransform rect, bool available, bool defaultVisible)
	{
		if (layout != null)
		{
			layout.ApplyMod(id, rect, available, defaultVisible);
		}
		else
		{
			rect.gameObject.SetActive(available & defaultVisible);
		}
	}

	private void CreateInstruments()
	{
		gauge = new LayeredAttitudeIndicator(root.transform, font);
		navigationTab = Tab("Compass tab", "Navigation", out navigation);
		gpsTab = InstrumentUi.Rect(navigationTab, "GPS", Vector2.zero, Vector2.one);
		gpsTab.anchorMin = Vector2.zero;
		gpsTab.anchorMax = Vector2.one;
		RectTransform rectTransform = gpsTab;
		Vector2 offsetMin = (gpsTab.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		InstrumentTab instrumentTab = gpsTab.gameObject.AddComponent<InstrumentTab>();
		instrumentTab.color = new Color32(45, 72, 77, byte.MaxValue);
		instrumentTab.raycastTarget = false;
		gpsBearing = GpsLine("GPS bearing", 0.48f, 1f);
		gpsGuidance = GpsLine("GPS guidance", 0f, 0.5f);
		gpsTab.gameObject.SetActive(value: false);
		airspeed = InstrumentUi.Text(root.transform, font, "Airspeed", Vector2.zero, Vector2.one, 16f);
		altitudeFlag = Tab("Exact altitude cap", "Altitude", out altitude);
		altitudeFlag.GetComponent<InstrumentTab>().color = new Color32(238, 166, 68, byte.MaxValue);
		altitude.color = InstrumentUi.Ink;
		altitude.fontStyle = FontStyles.Bold;
		rateCap = Tab("Speed dial rate cap", "Vertical speed", out rate);
		rate.fontStyle = FontStyles.Bold;
	}

	private TMP_Text GpsLine(string name, float bottom, float top)
	{
		TMP_Text tMP_Text = InstrumentUi.Text(gpsTab, font, name, Vector2.zero, Vector2.one, 16f);
		RectTransform rectTransform = tMP_Text.rectTransform;
		rectTransform.anchorMin = new Vector2(0f, bottom);
		rectTransform.anchorMax = new Vector2(1f, top);
		rectTransform.offsetMin = new Vector2(3f, 0f);
		rectTransform.offsetMax = new Vector2(-3f, 0f);
		tMP_Text.color = new Color32(246, 251, 250, byte.MaxValue);
		return tMP_Text;
	}

	private RectTransform Tab(string name, string textName, out TMP_Text text)
	{
		RectTransform rectTransform = InstrumentUi.Rect(root.transform, name, Vector2.zero, Vector2.one);
		InstrumentTab instrumentTab = rectTransform.gameObject.AddComponent<InstrumentTab>();
		instrumentTab.color = new Color32(65, 68, 71, byte.MaxValue);
		instrumentTab.raycastTarget = false;
		text = InstrumentUi.Text(rectTransform, font, textName, Vector2.zero, Vector2.one, 16f);
		RectTransform rectTransform2 = text.rectTransform;
		rectTransform2.anchorMin = Vector2.zero;
		rectTransform2.anchorMax = Vector2.one;
		rectTransform2.offsetMin = new Vector2(2f, 0f);
		rectTransform2.offsetMax = new Vector2(-2f, 0f);
		text.color = new Color32(249, 248, 240, byte.MaxValue);
		return rectTransform;
	}

	private static void Fit(TMP_Text text, float size)
	{
		text.enableAutoSizing = true;
		text.fontSizeMin = size * 0.62f;
		text.fontSizeMax = size;
		text.fontSize = size;
	}

	private static void Place(RectTransform rect, Vector2 center, Vector2 size, float scale = 1f)
	{
		Vector2 anchorMin = (rect.anchorMax = Vector2.zero);
		rect.anchorMin = anchorMin;
		rect.pivot = Vector2.one * 0.5f;
		rect.sizeDelta = size;
		rect.anchoredPosition = center;
		rect.localScale = Vector3.one * scale;
	}

	public void Dispose()
	{
		gauge?.Dispose();
		gauge = null;
		if ((bool)root)
		{
			UnityEngine.Object.Destroy(root);
		}
		approachGps = null;
		gpsOpen = false;
		gpsPositioned = false;
		nextGpsPosition = 0f;
		landingCard = null;
		displayedLanding = null;
		landingPositioned = false;
		root = null;
		canvas = null;
		group = null;
	}
}
