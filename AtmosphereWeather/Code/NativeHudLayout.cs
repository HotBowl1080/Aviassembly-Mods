using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class NativeHudLayout
{
	private static FlyingUIController flightUi;

	private static HeightDial heightDial;

	private static Compass compass;

	private static RectTransform tapeFace;

	private static PlaneHUD planeHud;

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

	internal static bool Bounds(Canvas canvas, RectTransform item, out Rect bounds)
	{
		bounds = default;
		if (!item || !item.gameObject.activeInHierarchy)
		{
			return false;
		}
		item.GetWorldCorners(corners);
		return ProjectCorners(canvas, item, out bounds);
	}

	private static bool ProjectCorners(Canvas canvas, RectTransform item, out Rect bounds)
	{
		bounds = default;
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

	public static bool CompassBounds(Canvas canvas, out Rect bounds)
	{
		Canvas nativeCanvas = NativeCanvas;
		if ((bool)nativeCanvas && (!compass || !compass.transform.IsChildOf(nativeCanvas.transform)))
		{
			compass = nativeCanvas.GetComponentInChildren<Compass>(includeInactive: true);
		}
		return Bounds(canvas, ((bool)nativeCanvas && (bool)compass) ? ((RectTransform)compass.transform) : null, out bounds);
	}

	public static bool AltitudeTape(Canvas canvas, out Rect tape)
	{
		tape = default;
		if (!heightDial || !heightDial.isActiveAndEnabled)
		{
			return false;
		}
		if (!tapeFace || !tapeFace.IsChildOf(heightDial.transform))
		{
			tapeFace = heightDial.transform.Find("Image") as RectTransform;
			planeHud = null;
		}
		if (!tapeFace)
		{
			return false;
		}
		if (!planeHud)
		{
			planeHud = Object.FindFirstObjectByType<PlaneHUD>();
		}
		if ((bool)planeHud && (bool)planeHud.meters && tapeFace.IsChildOf(planeHud.meters.transform))
		{
			Vector3 localScale = planeHud.meters.transform.localScale;
			if (localScale.x <= 0.01f || localScale.y <= 0.01f || ((bool)planeHud.moneyIndicator && planeHud.moneyIndicator.activeInHierarchy))
			{
				return false;
			}
		}
		return Bounds(canvas, tapeFace, out tape);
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
