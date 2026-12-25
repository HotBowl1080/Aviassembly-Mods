using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class NativeEditableHud : IDisposable
{
	internal sealed class Target
	{
		private sealed class VisibilityGate
		{
			public readonly CanvasGroup Group;

			private readonly bool owned;

			private float alpha;

			private bool blocksRaycasts;

			private bool interactable;

			public VisibilityGate(CanvasGroup group, bool owned)
			{
				Group = group;
				this.owned = owned;
				alpha = group.alpha;
				blocksRaycasts = group.blocksRaycasts;
				interactable = group.interactable;
			}

			public void Hide()
			{
				if (Group.alpha != 0f)
				{
					alpha = Group.alpha;
					Group.alpha = 0f;
				}
				if (Group.blocksRaycasts)
				{
					blocksRaycasts = true;
					Group.blocksRaycasts = false;
				}
				if (Group.interactable)
				{
					interactable = true;
					Group.interactable = false;
				}
			}

			public void Release()
			{
				if ((bool)Group)
				{
					if (Group.alpha == 0f)
					{
						Group.alpha = alpha;
					}
					if (!Group.blocksRaycasts)
					{
						Group.blocksRaycasts = blocksRaycasts;
					}
					if (!Group.interactable)
					{
						Group.interactable = interactable;
					}
					if (owned)
					{
						UnityEngine.Object.Destroy(Group);
					}
				}
			}
		}

		private readonly List<VisibilityGate> visibilityGates = new List<VisibilityGate>();

		private readonly List<Graphic> graphics = new List<Graphic>();

		private readonly Vector3[] corners = new Vector3[4];

		private readonly Target parentTarget;

		private readonly bool measureGraphics;

		private readonly Dictionary<RectTransform, Target> peers;

		private readonly List<RectTransform> removedPeers;

		private RectTransform face;

		private float faceInset;

		private bool excludeFlaps;

		private Vector2 requestedOffset;

		private bool requestedHidden;

		private Vector3 originalPosition;

		private Vector3 lastPosition;

		private bool moved;

		private bool peersCustomized;

		public string Id { get; }

		public string Name { get; }

		public RectTransform Rect { get; private set; }

		public bool CanMove => true;

		internal Vector2 AppliedOffset { get; private set; }

		public bool CanHide => true;

		public bool Available
		{
			get
			{
				if ((bool)Rect && Rect.gameObject.activeInHierarchy)
				{
					return ScreenBounds.width > 0f;
				}
				return false;
			}
		}

		internal bool HasOverride
		{
			get
			{
				if (!requestedHidden)
				{
					return requestedOffset != Vector2.zero;
				}
				return true;
			}
		}

		public Rect ScreenBounds
		{
			get
			{
				if (!Rect || !Rect.gameObject.activeInHierarchy)
				{
					return default;
				}
				Canvas componentInParent = Rect.GetComponentInParent<Canvas>();
				if (!componentInParent || !componentInParent.rootCanvas.isActiveAndEnabled)
				{
					return default;
				}
				Camera camera = CanvasCamera(componentInParent);
				if (measureGraphics)
				{
					Rect result = default;
					bool flag = false;
					Rect.GetComponentsInChildren(includeInactive: false, graphics);
					foreach (Graphic graphic in graphics)
					{
						if (graphic.isActiveAndEnabled && !(graphic.color.a < 0.01f))
						{
							Rect rect = Project(graphic.rectTransform, camera);
							if (!(rect.width <= 0f) && !(rect.height <= 0f))
							{
								result = (flag ? UnityEngine.Rect.MinMaxRect(Mathf.Min(result.xMin, rect.xMin), Mathf.Min(result.yMin, rect.yMin), Mathf.Max(result.xMax, rect.xMax), Mathf.Max(result.yMax, rect.yMax)) : rect);
								flag = true;
							}
						}
					}
					graphics.Clear();
					if (!flag)
					{
						return default;
					}
					return result;
				}
				Rect rect2 = Project(face ? face : Rect, camera);
				Vector2 vector = rect2.size * faceInset;
				return UnityEngine.Rect.MinMaxRect(rect2.xMin + vector.x, rect2.yMin + vector.y, rect2.xMax - vector.x, rect2.yMax - vector.y);
			}
		}

		internal Target(string id, string name, bool measureGraphics = false, Target parentTarget = null, bool group = false)
		{
			Id = "native." + id;
			Name = name;
			this.measureGraphics = measureGraphics;
			this.parentTarget = parentTarget;
			if (group)
			{
				peers = new Dictionary<RectTransform, Target>();
				removedPeers = new List<RectTransform>();
			}
		}

		internal void Bind(RectTransform rect, RectTransform housing = null, float inset = 0f, bool keepFlaps = false)
		{
			if (!(Rect == rect) || !(face == housing))
			{
				RestorePresentation();
				Rect = rect;
				face = housing;
				faceInset = inset;
				excludeFlaps = keepFlaps;
			}
		}

		internal void BindGroup(HashSet<RectTransform> items)
		{
			RectTransform rectTransform = (((bool)Rect && items.Contains(Rect)) ? Rect : null);
			if (!rectTransform)
			{
				using HashSet<RectTransform>.Enumerator enumerator = items.GetEnumerator();
				if (enumerator.MoveNext())
				{
					rectTransform = enumerator.Current;
				}
			}
			removedPeers.Clear();
			foreach (KeyValuePair<RectTransform, Target> peer in peers)
			{
				if (peer.Key == rectTransform || !items.Contains(peer.Key))
				{
					removedPeers.Add(peer.Key);
				}
			}
			foreach (RectTransform removedPeer in removedPeers)
			{
				peers[removedPeer].Restore();
				peers.Remove(removedPeer);
			}
			Bind(rectTransform);
			foreach (RectTransform item in items)
			{
				if (!(item == rectTransform) && !peers.ContainsKey(item))
				{
					Target target = new Target(Id, Name, measureGraphics);
					target.Bind(item);
					peers.Add(item, target);
				}
			}
		}

		private Rect Project(RectTransform rect, Camera camera)
		{
			rect.GetWorldCorners(corners);
			Vector2 lhs2;
			Vector2 lhs = (lhs2 = RectTransformUtility.WorldToScreenPoint(camera, corners[0]));
			for (int i = 1; i < corners.Length; i++)
			{
				Vector2 rhs = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
				lhs2 = Vector2.Min(lhs2, rhs);
				lhs = Vector2.Max(lhs, rhs);
			}
			return UnityEngine.Rect.MinMaxRect(lhs2.x, lhs2.y, lhs.x, lhs.y);
		}

		private static Camera CanvasCamera(Canvas canvas)
		{
			Canvas rootCanvas = canvas.rootCanvas;
			if (rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
			{
				return rootCanvas.worldCamera;
			}
			return null;
		}

		public void Set(Vector2 normalizedScreenOffset, bool hidden)
		{
			requestedOffset = ((FlightTelemetry.Finite(normalizedScreenOffset.x) && FlightTelemetry.Finite(normalizedScreenOffset.y)) ? normalizedScreenOffset : Vector2.zero);
			requestedHidden = hidden;
			Apply();
		}

		internal void Apply()
		{
			ApplyPresentation();
			if (peers == null)
			{
				return;
			}
			bool flag = requestedOffset != Vector2.zero || requestedHidden;
			if (flag)
			{
				foreach (Target value in peers.Values)
				{
					value.Set(requestedOffset, requestedHidden);
				}
			}
			else if (peersCustomized)
			{
				foreach (Target value2 in peers.Values)
				{
					value2.Restore();
				}
			}
			peersCustomized = flag;
		}

		private void ApplyPresentation()
		{
			AppliedOffset = Vector2.zero;
			if (!Rect || !Rect.gameObject.activeInHierarchy)
			{
				RestorePresentation();
				return;
			}
			if (requestedHidden)
			{
				Hide();
			}
			else
			{
				ReleaseVisibility();
			}
			Vector2 vector = parentTarget?.OwnScreenOffset() ?? Vector2.zero;
			if (requestedOffset == Vector2.zero && vector == Vector2.zero)
			{
				RestorePosition();
				return;
			}
			RectTransform rectTransform = Rect.parent as RectTransform;
			Canvas componentInParent = Rect.GetComponentInParent<Canvas>();
			if (!rectTransform || !componentInParent)
			{
				RestorePosition();
				return;
			}
			Camera camera = CanvasCamera(componentInParent);
			Vector3 localPosition = Rect.localPosition;
			Vector3 vector2 = Baseline(localPosition);
			Vector2 vector3 = ScreenPoint(rectTransform, vector2, camera) - ScreenPoint(rectTransform, localPosition, camera);
			Vector2 vector4 = Vector2.Scale(requestedOffset, new Vector2(Screen.width, Screen.height));
			if (requestedOffset != Vector2.zero)
			{
				Rect screenBounds = ScreenBounds;
				screenBounds.position += vector3 - vector;
				if (screenBounds.width > 0f && screenBounds.height > 0f)
				{
					vector4 = new Vector2(Limit(vector4.x, screenBounds.xMin, screenBounds.xMax, Screen.width), Limit(vector4.y, screenBounds.yMin, screenBounds.yMax, Screen.height));
				}
			}
			Vector2 vector5 = vector4 - vector;
			Vector2 vector6 = ScreenPoint(rectTransform, vector2, camera);
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, vector6, camera, out var localPoint) || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, vector6 + vector5, camera, out var localPoint2))
			{
				RestorePosition();
				return;
			}
			originalPosition = vector2;
			lastPosition = vector2 + (Vector3)(localPoint2 - localPoint);
			moved = (lastPosition - vector2).sqrMagnitude > 1E-08f;
			if ((lastPosition - localPosition).sqrMagnitude > 1E-08f)
			{
				Rect.localPosition = lastPosition;
			}
			AppliedOffset = vector4;
		}

		private static float Limit(float requested, float minimum, float maximum, float extent)
		{
			if (!(maximum - minimum <= extent - 8f))
			{
				return (extent - minimum - maximum) * 0.5f;
			}
			return Mathf.Clamp(requested, 4f - minimum, extent - 4f - maximum);
		}

		private static Vector2 ScreenPoint(RectTransform parent, Vector3 local, Camera camera)
		{
			return RectTransformUtility.WorldToScreenPoint(camera, parent.TransformPoint(local));
		}

		private Vector3 Baseline(Vector3 current)
		{
			if (!moved)
			{
				return current;
			}
			if (Mathf.Abs(current.x - lastPosition.x) <= 0.001f)
			{
				current.x = originalPosition.x;
			}
			if (Mathf.Abs(current.y - lastPosition.y) <= 0.001f)
			{
				current.y = originalPosition.y;
			}
			return current;
		}

		private Vector2 OwnScreenOffset()
		{
			if (!Rect || !moved)
			{
				return Vector2.zero;
			}
			RectTransform rectTransform = Rect.parent as RectTransform;
			Canvas componentInParent = Rect.GetComponentInParent<Canvas>();
			if (!rectTransform || !componentInParent)
			{
				return Vector2.zero;
			}
			Vector3 localPosition = Rect.localPosition;
			Camera camera = CanvasCamera(componentInParent);
			return ScreenPoint(rectTransform, localPosition, camera) - ScreenPoint(rectTransform, Baseline(localPosition), camera);
		}

		private void RestorePosition()
		{
			if (!moved)
			{
				return;
			}
			if ((bool)Rect)
			{
				Vector3 localPosition = Rect.localPosition;
				Vector3 vector = Baseline(localPosition);
				if ((localPosition - vector).sqrMagnitude > 1E-08f)
				{
					Rect.localPosition = vector;
				}
			}
			moved = false;
		}

		private void Hide()
		{
			for (int num = visibilityGates.Count - 1; num >= 0; num--)
			{
				if (!visibilityGates[num].Group)
				{
					visibilityGates.RemoveAt(num);
				}
			}
			if (!excludeFlaps)
			{
				Gate(Rect);
				return;
			}
			for (int i = 0; i < Rect.childCount; i++)
			{
				Transform child = Rect.GetChild(i);
				if (!(child.name == "Flap lever"))
				{
					Gate(child);
				}
			}
		}

		private void Gate(Transform item)
		{
			foreach (VisibilityGate visibilityGate2 in visibilityGates)
			{
				if ((bool)visibilityGate2.Group && visibilityGate2.Group.transform == item)
				{
					visibilityGate2.Hide();
					return;
				}
			}
			CanvasGroup canvasGroup = item.GetComponent<CanvasGroup>();
			if ((bool)canvasGroup && !item.GetComponent<Graphic>() && !item.GetComponent<Selectable>() && item.childCount > 0)
			{
				for (int i = 0; i < item.childCount; i++)
				{
					if (item.GetChild(i) is RectTransform item2)
					{
						Gate(item2);
					}
				}
				return;
			}
			bool flag = !canvasGroup;
			if (flag)
			{
				canvasGroup = item.gameObject.AddComponent<CanvasGroup>();
			}
			if ((bool)canvasGroup)
			{
				VisibilityGate visibilityGate = new VisibilityGate(canvasGroup, flag);
				visibilityGate.Hide();
				visibilityGates.Add(visibilityGate);
			}
		}

		private void ReleaseVisibility()
		{
			foreach (VisibilityGate visibilityGate in visibilityGates)
			{
				visibilityGate.Release();
			}
			visibilityGates.Clear();
		}

		private void RestorePresentation()
		{
			RestorePosition();
			ReleaseVisibility();
		}

		internal void Restore()
		{
			requestedOffset = Vector2.zero;
			requestedHidden = false;
			RestorePresentation();
			if (peers == null)
			{
				return;
			}
			foreach (Target value in peers.Values)
			{
				value.Restore();
			}
			peersCustomized = false;
		}
	}

	private static readonly AccessTools.FieldRef<AiportHighlighterManager, HighlightInstance> waypointInstance = AccessTools.FieldRefAccess<AiportHighlighterManager, HighlightInstance>("waypointInstance");

	private static readonly AccessTools.FieldRef<AiportHighlighterManager, Dictionary<HighlightInstance, AirportHighlighter>> activeHighlighters = AccessTools.FieldRefAccess<AiportHighlighterManager, Dictionary<HighlightInstance, AirportHighlighter>>("activeHighlighters");

	private static readonly AccessTools.FieldRef<QuestFeedbackManager, HighlightInstance> questInstance = AccessTools.FieldRefAccess<QuestFeedbackManager, HighlightInstance>("questMarker");

	private readonly Dictionary<string, Target> byId = new Dictionary<string, Target>();

	private readonly List<Target> targets = new List<Target>();

	private readonly List<RectTransform> search = new List<RectTransform>();

	private readonly HashSet<RectTransform> throttleBars = new HashSet<RectTransform>();

	private readonly HashSet<RectTransform> renderedAirports = new HashSet<RectTransform>();

	private readonly Target speed;

	private readonly Target flaps;

	private readonly Target throttle;

	private readonly Target waypoint;

	private readonly Target quest;

	private readonly Target airportMarkers;

	private FlyingUIController boundUi;

	private Canvas nativeRoot;

	private Transform throttleParent;

	private AiportHighlighterManager markerManager;

	private QuestFeedbackManager questManager;

	private AirportManager airportManager;

	private int nextManagerLookup;

	private bool rendering;

	public IEnumerable<Target> Targets => targets;

	public NativeEditableHud()
	{
		speed = Register("speed", "Speedometer");
		flaps = Register("flaps", "Flaps lever", graphics: false, speed);
		Register("altitude", "Altitude tape");
		Register("compass", "Compass");
		Register("fuel", "Fuel bar", graphics: true);
		throttle = Register("throttle", "Throttle bars", graphics: true, null, group: true);
		Register("electricity", "Battery bar", graphics: true);
		Register("map", "Map button");
		Register("camera", "Camera button");
		Register("airport", "Airport button");
		Register("return", "Return button");
		Register("flightWarning", "Flight notifications", graphics: true);
		Register("keyPrompt", "Control prompts", graphics: true);
		Register("cargoWarning", "Cargo warning", graphics: true);
		Register("expiration", "Cargo timer", graphics: true);
		Register("firefighting", "Fire and water status", graphics: true);
		Register("questStatus", "Quest status", graphics: true);
		Register("currency", "Currency and scrap", graphics: true);
		Register("race", "Race status", graphics: true);
		waypoint = Register("waypoint", "World waypoint", graphics: true);
		quest = Register("quest", "World quest marker", graphics: true);
		airportMarkers = Register("airportMarkers", "World airport markers", graphics: true, null, group: true);
	}

	private Target Register(string id, string name, bool graphics = false, Target parent = null, bool group = false)
	{
		Target target = new Target(id, name, graphics, parent, group);
		byId.Add(id, target);
		targets.Add(target);
		return target;
	}

	public void Refresh(bool refreshDynamic)
	{
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		if (!nativeFlightUi || !nativeFlightUi.HUD)
		{
			Unbind();
			return;
		}
		Canvas componentInParent = nativeFlightUi.HUD.GetComponentInParent<Canvas>();
		if (!componentInParent)
		{
			Unbind();
			return;
		}
		Canvas rootCanvas = componentInParent.rootCanvas;
		if (nativeFlightUi != boundUi || rootCanvas != nativeRoot)
		{
			Unbind();
			boundUi = nativeFlightUi;
			nativeRoot = rootCanvas;
			BindStatic();
		}
		if (refreshDynamic)
		{
			BindFlaps();
			BindThrottleBars();
			BindWorldMarkers();
		}
		if (!rendering)
		{
			Canvas.willRenderCanvases += Apply;
			rendering = true;
		}
	}

	private void BindStatic()
	{
		SpeedDial componentInChildren = nativeRoot.GetComponentInChildren<SpeedDial>(includeInactive: true);
		HeightDial componentInChildren2 = nativeRoot.GetComponentInChildren<HeightDial>(includeInactive: true);
		Compass componentInChildren3 = nativeRoot.GetComponentInChildren<Compass>(includeInactive: true);
		RectTransform rectTransform = (componentInChildren ? (componentInChildren.transform as RectTransform) : null);
		speed.Bind(rectTransform, rectTransform ? (rectTransform.Find("Background (1)") as RectTransform) : null, 27f / 1024f, keepFlaps: true);
		RectTransform rectTransform2 = (componentInChildren2 ? (componentInChildren2.transform as RectTransform) : null);
		byId["altitude"].Bind(rectTransform2, rectTransform2 ? (rectTransform2.Find("Image") as RectTransform) : null);
		byId["compass"].Bind(componentInChildren3 ? (componentInChildren3.transform as RectTransform) : null);
		Transform transform = boundUi.HUD.transform;
		ThottleUI componentInChildren4 = transform.GetComponentInChildren<ThottleUI>(includeInactive: true);
		throttleParent = (((bool)componentInChildren4 && (bool)componentInChildren4.uiParent) ? componentInChildren4.uiParent : Find(transform, "ThrottleUI"));
		byId["fuel"].Bind(Find(transform, "Fuel"));
		byId["electricity"].Bind(Find(transform, "Electricity"));
		byId["flightWarning"].Bind(transform.Find("Notifications/Notification") as RectTransform);
		byId["keyPrompt"].Bind(transform.Find("Notifications/Key Prompt") as RectTransform);
		Transform transform2 = (boundUi.Buttons ? boundUi.Buttons.transform : null);
		if ((bool)transform2)
		{
			byId["map"].Bind(Find(transform2, "MapButton"));
			byId["camera"].Bind(Find(transform2, "CameraButton"));
			byId["airport"].Bind(Find(transform2, "AirportButton"));
			byId["return"].Bind(Find(transform2, "SwitchSceneButton"));
		}
		Transform transform3 = (((bool)rectTransform && (bool)rectTransform.parent) ? rectTransform.parent.parent : null);
		if ((bool)transform3)
		{
			byId["cargoWarning"].Bind(Find(transform3, "Cargo Warning"));
			byId["expiration"].Bind(Find(transform3, "Expiration"));
			byId["firefighting"].Bind(Find(transform3, "Firefighting"));
			byId["questStatus"].Bind(Find(transform3, "Quest Feedabck"));
			byId["currency"].Bind(Find(transform3, "Money Indicator"));
			byId["race"].Bind(Find(transform3, "RaceUI"));
		}
	}

	private RectTransform Find(Transform root, string name)
	{
		RectTransform rectTransform = root.Find(name) as RectTransform;
		if ((bool)rectTransform)
		{
			return rectTransform;
		}
		root.GetComponentsInChildren(includeInactive: true, search);
		RectTransform result = null;
		foreach (RectTransform item in search)
		{
			if (item.name == name)
			{
				result = item;
				break;
			}
		}
		search.Clear();
		return result;
	}

	private void BindThrottleBars()
	{
		throttleBars.Clear();
		if ((bool)throttleParent)
		{
			for (int i = 0; i < throttleParent.childCount; i++)
			{
				RectTransform rectTransform = throttleParent.GetChild(i) as RectTransform;
				if ((bool)rectTransform && (bool)rectTransform.GetComponentInChildren<ThrottleUIElement>(includeInactive: true))
				{
					throttleBars.Add(rectTransform);
				}
			}
		}
		throttle.BindGroup(throttleBars);
	}

	private void BindFlaps()
	{
		flaps.Bind(speed.Rect ? (speed.Rect.Find("Flap lever") as RectTransform) : null);
	}

	private void BindWorldMarkers()
	{
		if ((!markerManager || !questManager || !airportManager) && Time.frameCount >= nextManagerLookup)
		{
			if (!markerManager)
			{
				markerManager = UnityEngine.Object.FindFirstObjectByType<AiportHighlighterManager>();
			}
			if (!questManager)
			{
				questManager = UnityEngine.Object.FindFirstObjectByType<QuestFeedbackManager>();
			}
			if (!airportManager)
			{
				airportManager = UnityEngine.Object.FindFirstObjectByType<AirportManager>();
			}
			nextManagerLookup = Time.frameCount + 60;
		}
		Dictionary<HighlightInstance, AirportHighlighter> dictionary = (markerManager ? activeHighlighters(markerManager) : null);
		waypoint.Bind(WorldRect(dictionary, markerManager ? waypointInstance(markerManager) : null));
		quest.Bind(WorldRect(dictionary, questManager ? questInstance(questManager) : null));
		renderedAirports.Clear();
		GameObject gameObject = (airportManager ? airportManager.airportHighlighterPrefab : null);
		if ((bool)gameObject && dictionary != null)
		{
			foreach (KeyValuePair<HighlightInstance, AirportHighlighter> item2 in dictionary)
			{
				if (item2.Key.prefab == gameObject && (bool)item2.Value && item2.Value.isActiveAndEnabled && item2.Value.transform is RectTransform item)
				{
					renderedAirports.Add(item);
				}
			}
		}
		airportMarkers.BindGroup(renderedAirports);
	}

	private static RectTransform WorldRect(Dictionary<HighlightInstance, AirportHighlighter> markers, HighlightInstance key)
	{
		if (key == null || markers == null || !markers.TryGetValue(key, out var value) || !value)
		{
			return null;
		}
		return value.transform as RectTransform;
	}

	private void Apply()
	{
		if (speed.HasOverride || flaps.HasOverride)
		{
			BindFlaps();
		}
		if (throttle.HasOverride)
		{
			BindThrottleBars();
		}
		if (waypoint.HasOverride || quest.HasOverride || airportMarkers.HasOverride)
		{
			BindWorldMarkers();
		}
		foreach (Target target in targets)
		{
			target.Apply();
		}
	}

	public void Restore()
	{
		if (rendering)
		{
			Canvas.willRenderCanvases -= Apply;
			rendering = false;
		}
		foreach (Target target in targets)
		{
			target.Restore();
		}
	}

	private void Unbind()
	{
		Restore();
		foreach (Target target in targets)
		{
			target.Bind(null);
		}
		boundUi = null;
		nativeRoot = null;
		throttleParent = null;
		markerManager = null;
		questManager = null;
		airportManager = null;
		nextManagerLookup = 0;
		throttleBars.Clear();
		throttle.BindGroup(throttleBars);
		renderedAirports.Clear();
		airportMarkers.BindGroup(renderedAirports);
	}

	public void Dispose()
	{
		Unbind();
	}
}
