using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class SandboxMapView
{
	private struct ChartBounds
	{
		private Vector2 low;

		private Vector2 high;

		internal bool HasPoints { get; private set; }

		internal Vector2 Center => (low + high) * 0.5f;

		internal float Span => Mathf.Max(high.x - low.x, high.y - low.y);

		internal void Include(Vector2 point)
		{
			low = (HasPoints ? Vector2.Min(low, point) : point);
			high = (HasPoints ? Vector2.Max(high, point) : point);
			HasPoints = true;
		}

		internal void IncludeAirports(IEnumerable<Airport> airports)
		{
			if (airports == null)
			{
				return;
			}
			foreach (Airport airport in airports)
			{
				if (airport != null)
				{
					Include(ToMap(airport.position));
				}
			}
		}
	}

	private static readonly AccessTools.FieldRef<Map, float> target = AccessTools.FieldRefAccess<Map, float>("targetZoom");

	private static readonly AccessTools.FieldRef<Map, float> speed = AccessTools.FieldRefAccess<Map, float>("zoomVelocity");

	private static readonly FieldInfo windows = AccessTools.Field(typeof(FlyingUIController), "windowData");

	private static readonly FieldInfo windowAlpha = AccessTools.Field(AccessTools.Inner(typeof(FlyingUIController), "WindowData"), "targetAlpha");

	private static Map owner;

	private static bool visible;

	private static bool fog;

	private static bool focusApproach;

	private static bool preferPreview;

	private static bool showingApproach;

	private static Airport focus;

	private static MapIslandTabs tabs;

	private static MapApproachOverlay routeOverlay;

	private static ContinentData shownIsland;

	private static Vector2 offset;

	private static float maxZoom;

	private static float zoom;

	private static float wanted;

	private static float velocity;

	private static bool Sandbox
	{
		get
		{
			if ((bool)Singleton<GameManager>.Instance && Singleton<GameManager>.Instance.gameModeData != null)
			{
				return Singleton<GameManager>.Instance.gameModeData.creativeMode;
			}
			return false;
		}
	}

	private static ChartApproach CurrentApproach => (Plugin.Instance?.guidance?.MapApproach(preferPreview)).GetValueOrDefault();

	internal static void Opening(Map __instance)
	{
		if ((bool)__instance)
		{
			FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
			if (!nativeFlightUi || !(nativeFlightUi.map == __instance) || WantsMap(nativeFlightUi))
			{
				Begin(__instance);
				OpenView(__instance);
				visible = true;
			}
		}
	}

	internal static void BeforeMap(Map __instance)
	{
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		if (!nativeFlightUi || nativeFlightUi.map != __instance || !nativeFlightUi.Map)
		{
			return;
		}
		Begin(__instance);
		bool flag = WantsMap(nativeFlightUi);
		if (flag)
		{
			if (!visible)
			{
				OpenView(__instance);
			}
			if (!tabs && (bool)__instance.mapTransform && (bool)Plugin.Instance?.Hud?.Font)
			{
				tabs = MapIslandTabs.Create(__instance);
				tabs.Select(shownIsland, showingApproach);
			}
			if ((bool)tabs)
			{
				tabs.Refresh(CurrentApproach.End != null);
			}
		}
		if ((bool)tabs && tabs.gameObject.activeSelf != flag)
		{
			tabs.gameObject.SetActive(flag);
		}
		visible = flag;
	}

	internal static void Toggled(FlyingUIController __instance, CanvasGroup __0)
	{
		if (!(__0 != __instance.Map) && (bool)__instance.map && !__instance.lockUI)
		{
			if (WantsMap(__instance))
			{
				Opening(__instance.map);
			}
			else if (owner == __instance.map)
			{
				visible = false;
			}
		}
	}

	internal static void AfterMap(Map map)
	{
		if (owner != map)
		{
			return;
		}
		ChartApproach currentApproach = CurrentApproach;
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		bool flag = visible && currentApproach.End != null && (bool)instance && (bool)map.topParent && (bool)map.mapTransform;
		if (flag && !routeOverlay && (bool)Plugin.Instance?.Hud?.Font)
		{
			routeOverlay = MapApproachOverlay.Create(map, Plugin.Instance.Hud.Font);
		}
		if (!routeOverlay)
		{
			return;
		}
		if (routeOverlay.gameObject.activeSelf != flag)
		{
			routeOverlay.gameObject.SetActive(flag);
		}
		if (flag)
		{
			if (routeOverlay.transform.GetSiblingIndex() != 0)
			{
				routeOverlay.transform.SetAsFirstSibling();
			}
			routeOverlay.Show(currentApproach, instance.transform.position);
		}
	}

	private static bool WantsMap(FlyingUIController ui)
	{
		if (!ui.Map)
		{
			return false;
		}
		object obj = ((IDictionary)windows.GetValue(ui))?[ui.Map];
		if (obj != null)
		{
			return (float)windowAlpha.GetValue(obj) > 0.5f;
		}
		return false;
	}

	private static void Begin(Map map)
	{
		if (!map)
		{
			return;
		}
		if (owner == map)
		{
			map.useFogOfWar = !Sandbox && fog;
			return;
		}
		Release();
		owner = map;
		fog = map.useFogOfWar;
		maxZoom = map.maxZoom;
		zoom = map.zoom;
		wanted = target(map);
		velocity = speed(map);
		offset = map.offset;
		if (Sandbox)
		{
			map.useFogOfWar = false;
		}
	}

	private static void OpenView(Map map)
	{
		preferPreview = focusApproach;
		ChartBounds chartBounds = WorldBounds();
		if (chartBounds.HasPoints)
		{
			map.maxZoom = Mathf.Max(maxZoom, chartBounds.Span * 1.08f);
		}
		ChartApproach currentApproach = CurrentApproach;
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (focus == null && currentApproach.End != null)
		{
			FitRoute(map, currentApproach, instance, !focusApproach);
			return;
		}
		if (focus != null)
		{
			ContinentManager instance2 = Singleton<ContinentManager>.Instance;
			ContinentData land = ((!instance2) ? null : instance2.continents?.Find((ContinentData item) => item != null && item.airports?.Contains(focus) == true));
			Center(map, ToMap(focus.position), Mathf.Min(4000f, map.maxZoom));
			SelectIsland(land);
			return;
		}
		Vector3 vector = (instance ? instance.transform.position : Vector3.zero);
		vector.y = 0f;
		ContinentManager instance3 = Singleton<ContinentManager>.Instance;
		ContinentData continentData = (((bool)instance && (bool)instance3) ? instance3.GetClosestContinent(vector) : null);
		if (continentData == null)
		{
			Center(map, ToMap(vector), 4000f);
			SelectIsland(null);
		}
		else
		{
			FitIsland(map, continentData, (continentData.GetDistanceFromContinent(vector) < 300f) ? new Vector3?(vector) : ((Vector3?)null));
		}
	}

	internal static void FitApproach(Map map)
	{
		ChartApproach currentApproach = CurrentApproach;
		if (currentApproach.End != null)
		{
			FitRoute(map, currentApproach, Singleton<PlaneContainer>.Instance, includeAircraft: true);
		}
	}

	private static void FitRoute(Map map, ChartApproach route, PlaneContainer plane, bool includeAircraft)
	{
		ChartBounds chartBounds = default;
		Vector2 vector = ToMap(route.End.Threshold);
		chartBounds.Include(vector);
		if (route.End.IsRunway && !route.Climb)
		{
			chartBounds.Include(ToMap(route.End.Threshold + route.End.Forward * route.End.Size.y));
		}
		if (route.HasPath)
		{
			chartBounds.Include(ToMap(route.Finish));
			for (int i = route.First; i < route.Path.Count; i++)
			{
				chartBounds.Include(ToMap(route.Path[i].Point));
			}
		}
		else if (route.AirportBearing && route.End.IsRunway)
		{
			chartBounds.Include(ToMap(route.End.Threshold - route.End.Forward * LandingIntercept.StartRange));
		}
		if ((bool)plane)
		{
			Vector2 vector2 = ToMap(plane.transform.position);
			if ((includeAircraft && (route.HasPath || route.AirportBearing)) || (route.Connector != null && (vector2 - vector).sqrMagnitude < LandingIntercept.ReleaseRange * LandingIntercept.ReleaseRange))
			{
				chartBounds.Include(vector2);
				if (route.Connector != null)
				{
					foreach (Vector3 item in route.Connector)
					{
						chartBounds.Include(ToMap(item));
					}
				}
			}
		}
		Center(map, chartBounds.Center, Mathf.Max(2300f, chartBounds.Span * 1.28f));
		SelectIsland(null, approach: true);
	}

	internal static void FitWorld(Map map)
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		ChartBounds chartBounds = WorldBounds();
		float span = (chartBounds.HasPoints ? Mathf.Max(1000f, chartBounds.Span * 1.08f) : Mathf.Max(1000f, maxZoom));
		Vector2 center;
		if (chartBounds.HasPoints)
		{
			center = chartBounds.Center;
		}
		else
		{
			center = (instance ? ToMap(instance.transform.position) : Vector2.zero);
		}
		Center(map, center, span);
		SelectIsland(null);
	}

	private static ChartBounds WorldBounds()
	{
		ChartBounds result = default;
		ContinentManager instance = Singleton<ContinentManager>.Instance;
		if ((bool)instance && instance.continents != null)
		{
			foreach (ContinentData continent in instance.continents)
			{
				if (continent != null && (bool)continent.continentType && !(continent.continentType.radius <= 0f))
				{
					Vector2 vector = ToMap(continent.origin);
					Vector2 vector2 = Vector2.one * continent.continentType.radius;
					result.Include(vector - vector2);
					result.Include(vector + vector2);
				}
			}
		}
		AirportManager instance2 = Singleton<AirportManager>.Instance;
		if ((bool)instance2)
		{
			result.IncludeAirports(instance2.airports);
		}
		return result;
	}

	internal static void FitIsland(Map map, ContinentData land, Vector3? player = null)
	{
		ChartBounds chartBounds = default;
		chartBounds.IncludeAirports(land.airports);
		if (!chartBounds.HasPoints)
		{
			Vector2 vector = ToMap(land.origin);
			Vector2 vector2 = Vector2.one * (land.continentType ? land.continentType.radius : 0f);
			chartBounds.Include(vector - vector2);
			chartBounds.Include(vector + vector2);
		}
		if (player.HasValue)
		{
			chartBounds.Include(ToMap(player.Value));
		}
		Center(map, chartBounds.Center, Mathf.Max(4000f, chartBounds.Span * 1.22f));
		SelectIsland(land);
	}

	private static void SelectIsland(ContinentData land, bool approach = false)
	{
		shownIsland = land;
		showingApproach = approach;
		if ((bool)tabs)
		{
			tabs.Select(land, approach);
		}
	}

	private static void Center(Map map, Vector2 center, float span)
	{
		map.maxZoom = Mathf.Max(map.maxZoom, span);
		map.zoom = (target(map) = span);
		speed(map) = 0f;
		map.offset = -center / span;
	}

	private static Vector2 ToMap(Vector3 point)
	{
		return new Vector2(point.x, point.z);
	}

	internal static bool ShowAirport(Airport airport)
	{
		if (airport == null)
		{
			return false;
		}
		return Show(airport, approach: false);
	}

	internal static bool ShowApproach()
	{
		return Show(null, approach: true);
	}

	private static bool Show(Airport airport, bool approach)
	{
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		if (!nativeFlightUi || !nativeFlightUi.map || !nativeFlightUi.Map || nativeFlightUi.lockUI)
		{
			return false;
		}
		Begin(nativeFlightUi.map);
		focus = airport;
		focusApproach = approach;
		try
		{
			nativeFlightUi.OpenWindow(nativeFlightUi.Map, enableBlackBackground: false);
			nativeFlightUi.map.OpenMap();
		}
		finally
		{
			focus = null;
			focusApproach = false;
		}
		return true;
	}

	internal static void Release()
	{
		if ((bool)tabs)
		{
			tabs.gameObject.SetActive(value: false);
			Object.Destroy(tabs.gameObject);
		}
		tabs = null;
		if ((bool)routeOverlay)
		{
			routeOverlay.gameObject.SetActive(value: false);
			Object.Destroy(routeOverlay.gameObject);
		}
		routeOverlay = null;
		if ((bool)owner)
		{
			owner.useFogOfWar = fog;
			owner.maxZoom = maxZoom;
			owner.zoom = zoom;
			target(owner) = wanted;
			speed(owner) = velocity;
			owner.offset = offset;
		}
		owner = null;
		visible = false;
		focus = null;
		focusApproach = (preferPreview = (showingApproach = false));
		shownIsland = null;
	}
}
