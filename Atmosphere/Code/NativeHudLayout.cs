using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public static class NativeHudLayout
{
	private static FlyingUIController flightUi;

	private static HeightDial heightDial;

	private static Compass compass;

	private static SpeedDial speedDial;

	private static RectTransform ring;

	private static RectTransform tapeFace;

	private static RectTransform tapeMarker;

	private static RectTransform flapLever;

	private static readonly Vector3[] corners = new Vector3[4];

	private static AirportInspector airportInspector;

	private static CanvasGroup airportHud;

	private static readonly FieldInfo airportButtons = AccessTools.Field(typeof(AirportInspector), "buttonsEnabled");

	public static FlyingUIController NativeFlightUi
	{
		get
		{
			if (!flightUi || !flightUi.gameObject.activeInHierarchy)
			{
				flightUi = Object.FindFirstObjectByType<FlyingUIController>();
			}
			return flightUi;
		}
	}

	public static bool BaseToolbarVisible
	{
		get
		{
			FlyingUIController nativeFlightUi = NativeFlightUi;
			CanvasGroup canvasGroup = (nativeFlightUi ? nativeFlightUi.HUD : null);
			if (airportHud != canvasGroup || !airportInspector || (!canvasGroup && !airportInspector.gameObject.activeInHierarchy))
			{
				airportHud = canvasGroup;
				Canvas canvas = (canvasGroup ? canvasGroup.GetComponentInParent<Canvas>() : null);
				airportInspector = (canvas ? canvas.rootCanvas.GetComponentInChildren<AirportInspector>(includeInactive: true) : Object.FindFirstObjectByType<AirportInspector>());
			}
			if ((bool)airportInspector && airportInspector.gameObject.activeInHierarchy)
			{
				if (!(airportButtons != null) || !(bool)airportButtons.GetValue(airportInspector))
				{
					if ((bool)airportInspector.airportNameBackground)
					{
						return airportInspector.airportNameBackground.gameObject.activeInHierarchy;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}

	public static float HeightUnitsPerWorldUnit
	{
		get
		{
			FlyingUIController nativeFlightUi = NativeFlightUi;
			if (!nativeFlightUi || !nativeFlightUi.HUD)
			{
				return float.NaN;
			}
			Canvas componentInParent = nativeFlightUi.HUD.GetComponentInParent<Canvas>();
			if (!componentInParent)
			{
				return float.NaN;
			}
			Canvas rootCanvas = componentInParent.rootCanvas;
			if (!heightDial || !heightDial.transform.IsChildOf(rootCanvas.transform))
			{
				heightDial = rootCanvas.GetComponentInChildren<HeightDial>(includeInactive: true);
			}
			if (!heightDial || heightDial.increments <= 0 || !FlightTelemetry.Finite(heightDial.wrapHeight) || !(heightDial.wrapHeight > 0f))
			{
				return float.NaN;
			}
			return (float)heightDial.increments / heightDial.wrapHeight;
		}
	}

	private static Canvas NativeCanvas
	{
		get
		{
			if (!NativeFlightUi || !NativeFlightUi.HUD)
			{
				return null;
			}
			return NativeFlightUi.HUD.GetComponentInParent<Canvas>()?.rootCanvas;
		}
	}

	public static float AirLabelOffset
	{
		get
		{
			if (!speedDial || speedDial.maxSpeed <= 0f)
			{
				return 0f;
			}
			float num = Mathf.Clamp01(speedDial.speed / speedDial.maxSpeed);
			float num2 = Mathf.Clamp01((num - 0.85f) / 0.15f);
			float num3 = Mathf.Clamp01((0.12f - num) / 0.12f);
			return 0.12f * num2 - 0.05f * num3;
		}
	}

	internal static void ReserveAirportToolbar(Canvas canvas, List<Rect> occupied)
	{
		_ = BaseToolbarVisible;
		if ((bool)airportInspector)
		{
			Reserve(airportInspector.cargobutton);
			Reserve(airportInspector.editPlaneButton);
			Reserve(airportInspector.fillWater);
			Reserve(airportInspector.researchButton);
			if ((bool)airportInspector.refuelButton)
			{
				Reserve(airportInspector.refuelButton.gameObject);
			}
			if ((bool)airportInspector.airportNameBackground)
			{
				Reserve(airportInspector.airportNameBackground.gameObject);
			}
		}
		void Reserve(GameObject item)
		{
			if ((bool)item && Bounds(canvas, item.transform as RectTransform, out var bounds))
			{
				occupied.Add(bounds);
			}
		}
	}

	internal static bool Bounds(Canvas canvas, RectTransform item, out Rect bounds)
	{
		bounds = default;
		if (!item || !item.gameObject.activeInHierarchy)
		{
			return false;
		}
		Canvas componentInParent = item.GetComponentInParent<Canvas>();
		if (!componentInParent)
		{
			return false;
		}
		Canvas rootCanvas = componentInParent.rootCanvas;
		if (!rootCanvas.isActiveAndEnabled)
		{
			return false;
		}
		RectTransform rectTransform = (RectTransform)canvas.transform;
		Camera cam = ((rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : rootCanvas.worldCamera);
		Camera cam2 = ((canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera);
		item.GetWorldCorners(corners);
		Vector2 vector = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
		Vector2 lhs = -vector;
		Vector3[] array = corners;
		foreach (Vector3 worldPoint in array)
		{
			Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(cam, worldPoint);
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, cam2, out var localPoint))
			{
				return false;
			}
			localPoint -= rectTransform.rect.min;
			vector = Vector2.Min(vector, localPoint);
			lhs = Vector2.Max(lhs, localPoint);
		}
		bounds = Rect.MinMaxRect(vector.x, vector.y, lhs.x, lhs.y);
		if (bounds.width > 0f)
		{
			return bounds.height > 0f;
		}
		return false;
	}

	internal static void ClearFlightWarning(Canvas canvas, RectTransform item)
	{
		FlightWarningManager instance = Singleton<FlightWarningManager>.Instance;
		FlightWarning flightWarning = (instance ? instance.flightWarning : null);
		if ((bool)flightWarning && flightWarning.gameObject.activeInHierarchy && item.gameObject.activeSelf)
		{
			RectTransform item2 = (flightWarning.background ? flightWarning.background.rectTransform : (flightWarning.transform as RectTransform));
			if (Bounds(canvas, item2, out var bounds) && Bounds(canvas, item, out var bounds2) && bounds2.Overlaps(bounds))
			{
				float height = ((RectTransform)canvas.transform).rect.height;
				float num = bounds.yMin - 8f - bounds2.yMax;
				float num2 = bounds.yMax + 8f - bounds2.yMin;
				item.anchoredPosition += Vector2.up * ((bounds2.yMin + num >= 4f || bounds2.yMax + num2 > height - 4f) ? num : num2);
			}
		}
	}

	public static bool CompassBounds(Canvas canvas, out Rect bounds)
	{
		Canvas nativeCanvas = NativeCanvas;
		if ((bool)nativeCanvas && (!compass || !compass.transform.IsChildOf(nativeCanvas.transform)))
		{
			compass = nativeCanvas.GetComponentInChildren<Compass>(includeInactive: true);
		}
		return Bounds(canvas, ((bool)nativeCanvas && (bool)compass) ? ((RectTransform)compass.transform) : null, out bounds);
	}

	public static bool SpeedBounds(Canvas canvas, out Rect bounds, out float leftLimit)
	{
		Canvas nativeCanvas = NativeCanvas;
		if ((bool)nativeCanvas && (!speedDial || !speedDial.transform.IsChildOf(nativeCanvas.transform)))
		{
			speedDial = nativeCanvas.GetComponentInChildren<SpeedDial>(includeInactive: true);
			ring = (speedDial ? (speedDial.transform.Find("Background (1)") as RectTransform) : null);
			flapLever = null;
		}
		leftLimit = 0f;
		if (!Bounds(canvas, nativeCanvas ? ring : null, out bounds))
		{
			return false;
		}
		float num = bounds.width * (27f / 1024f);
		bounds = Rect.MinMaxRect(bounds.xMin + num, bounds.yMin + num, bounds.xMax - num, bounds.yMax - num);
		leftLimit = bounds.xMin;
		if (!flapLever)
		{
			flapLever = speedDial.transform.Find("Flap lever") as RectTransform;
		}
		if (Bounds(canvas, flapLever, out var bounds2) && bounds2.yMax > bounds.yMin && bounds2.yMin < bounds.yMax && bounds2.xMin < bounds.xMin && bounds2.xMax >= bounds.xMin - bounds.width * 0.35f)
		{
			leftLimit = Mathf.Min(leftLimit, bounds2.xMin);
		}
		return true;
	}

	public static bool AltitudeMarker(Canvas canvas, out Rect tape, out Vector2 center)
	{
		center = Vector2.zero;
		if ((bool)heightDial && (!tapeFace || !tapeFace.IsChildOf(heightDial.transform)))
		{
			tapeFace = heightDial.transform.Find("Image") as RectTransform;
			tapeMarker = null;
			Image[] componentsInChildren = heightDial.GetComponentsInChildren<Image>(includeInactive: true);
			foreach (Image image in componentsInChildren)
			{
				Color color = image.color;
				if (image.name == "Image (2)" && color.r > 0.85f && color.g > 0.4f && color.g < 0.8f && color.b < 0.4f)
				{
					tapeMarker = image.rectTransform;
					break;
				}
			}
		}
		if (!Bounds(canvas, tapeFace, out tape) || !Bounds(canvas, tapeMarker, out var bounds))
		{
			return false;
		}
		center = bounds.center;
		return true;
	}

	public static Vector2 GetWeatherOrigin(Canvas canvas)
	{
		Vector2 result = new Vector2(20f, -20f);
		Rect rect = ((RectTransform)canvas.transform).rect;
		if (BaseToolbarVisible && (bool)airportInspector && Bounds(canvas, airportInspector.airportNameBackground, out var bounds))
		{
			result.y = Mathf.Min(result.y, bounds.yMin - rect.height - 12f);
		}
		if (CompassBounds(canvas, out var bounds2) && bounds2.xMin <= rect.width * 0.22f && bounds2.yMax >= rect.height * 0.88f && bounds2.yMin >= rect.height * 0.7f)
		{
			result.y = Mathf.Min(result.y, bounds2.yMin - rect.height - 12f);
		}
		return result;
	}

	public static float GetMenuHeight(Canvas canvas, float scale)
	{
		return Mathf.Max(255f, (((RectTransform)canvas.transform).rect.height * 0.72f + GetWeatherOrigin(canvas).y) / scale);
	}
}
