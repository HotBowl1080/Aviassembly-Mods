using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class WeatherMenu : IDisposable
{
	private readonly Plugin plugin;

	private readonly Harmony harmony;

	private readonly List<Selectable> controls = new List<Selectable>();

	private GameObject root;

	private GameObject previousSelection;

	private GameObject lastSelection;

	private WeatherMenuBlocker blocker;

	private RectTransform face;

	private RectTransform viewport;

	private RectTransform content;

	private RectTransform footer;

	private RectTransform scrollbarRect;

	private TMP_Text selection;

	private TMP_Text active;

	private TMP_Text activeWind;

	private TMP_Text activeGust;

	private TMP_Text directionChoice;

	private TMP_Text details;

	private TMP_Text automatic;

	private TMP_Text applyConsequence;

	private TMP_Text atmosphereDetails;

	private RectTransform clockFace;

	private RectTransform presetFace;

	private Button presetButton;

	private TMP_Text[] presetOptions;

	private TMP_Text clockReadout;

	private TMP_Text clockRate;

	private TMP_Text lockLabel;

	private Button timeButton;

	private WeatherSymbol symbol;

	private WindArrow windArrow;

	private HudLayoutEditor editor;

	private GameMode openedMode;

	private int backFrame = -1;

	private int layoutExitFrame = -1;

	private int closedFrame = -1;

	private bool previousCursorVisible;

	private bool previousVirtualVisible;

	private CursorLockMode previousCursorLock;

	private string previousScheme;

	private MouseInput cursorOwner;

	private bool selectionChanged;

	private bool pendingInstruments;

	private float pendingTransition;

	private float pendingIntensity;

	private float pendingVolume;

	private TMP_Text instruments;

	private static PlaneContainer parkedPlane;

	private static int airportFrame = -1;

	private static RectTransform raisedMeters;

	private static float meterLift;

	private static readonly Vector3[] moneyCorners = new Vector3[4];

	internal bool OwnsTextFocus => editor?.EditingText ?? false;

	public bool IsEditingLayout => editor != null;

	public bool PendingInstruments => pendingInstruments;

	public bool PendingAutomatic { get; private set; }

	public WeatherKind PendingKind { get; private set; }

	public float PendingDirection { get; private set; }

	public int PendingVariation { get; private set; }

	private bool WeatherChangePending
	{
		get
		{
			if (PendingAutomatic == plugin.Automatic.Value)
			{
				if (!PendingAutomatic)
				{
					return selectionChanged;
				}
				return false;
			}
			return true;
		}
	}

	public bool IsOpen
	{
		get
		{
			if (root != null)
			{
				return root.activeSelf;
			}
			return false;
		}
	}

	public Canvas Canvas
	{
		get
		{
			if (!(root == null))
			{
				return root.GetComponent<Canvas>();
			}
			return null;
		}
	}

	private static bool SliderSelected
	{
		get
		{
			if ((bool)EventSystem.current && (bool)EventSystem.current.currentSelectedGameObject)
			{
				return EventSystem.current.currentSelectedGameObject.GetComponent<Slider>();
			}
			return false;
		}
	}

	private bool BlocksFlight
	{
		get
		{
			if (!IsOpen)
			{
				return closedFrame == Time.frameCount;
			}
			return true;
		}
	}

	private bool Allowed
	{
		get
		{
			if (Plugin.WeatherMenuContextAllowed)
			{
				if (!(Singleton<InputManager>.Instance?.currentInputBlocker == null))
				{
					return Singleton<InputManager>.Instance.currentInputBlocker == blocker;
				}
				return true;
			}
			return false;
		}
	}

	private static bool PreviewParkedInstruments
	{
		get
		{
			if (Plugin.PreviewOverAirport && airportFrame == Time.frameCount && (bool)parkedPlane && parkedPlane == Singleton<PlaneContainer>.Instance)
			{
				return Plugin.InFlight;
			}
			return false;
		}
	}

	public WeatherMenu(Plugin owner)
	{
		plugin = owner;
		harmony = new Harmony("rylan.aviassembly.atmosphere.menu");
		harmony.Patch(AccessTools.Method(typeof(InputManager), "Update"), null, new HarmonyMethod(typeof(WeatherMenu), "SuppressFlightInput"));
		harmony.Patch(AccessTools.Method(typeof(PlaneController), "ApplyMouseSteering"), new HarmonyMethod(typeof(WeatherMenu), "AllowMouseSteering"));
		harmony.Patch(AccessTools.Method(typeof(MenuDialog), "Update"), new HarmonyMethod(typeof(WeatherMenu), "AllowNativePause"));
		harmony.Patch(AccessTools.Method(typeof(MouseInput), "Update"), null, new HarmonyMethod(typeof(WeatherMenu), "KeepCursorVisible"));
		harmony.Patch(AccessTools.Method(typeof(AirportInspector), "SetEnabled"), new HarmonyMethod(typeof(WeatherMenu), "ObserveAirportPresentation"));
		harmony.Patch(AccessTools.Method(typeof(AirportMoneyIndicator), "SetEnable"), new HarmonyMethod(typeof(WeatherMenu), "ChooseAirportPresentation"));
		harmony.Patch(AccessTools.Method(typeof(PlaneHUD), "LateUpdate"), null, new HarmonyMethod(typeof(WeatherMenu), "ShowParkedMeters"));
		Type[] array = new Type[10]
		{
			typeof(PartPlacer),
			typeof(PartPainter),
			typeof(DecalPlacer),
			typeof(GizmoRaycaster),
			typeof(BuildingCamera),
			typeof(ProceduralGizmoManager),
			typeof(ProceduralAxisScaleGizmo),
			typeof(ProceduralScaleGizmos),
			typeof(ProceduralSizeGizmo),
			typeof(RotationGizmo)
		};
		foreach (Type type in array)
		{
			MethodInfo methodInfo = AccessTools.DeclaredMethod(type, "Update") ?? AccessTools.DeclaredMethod(type, "LateUpdate");
			if (methodInfo != null)
			{
				harmony.Patch(methodInfo, new HarmonyMethod(typeof(WeatherMenu), "AllowConstructionInput"));
			}
		}
	}

	private static void ObserveAirportPresentation(ref bool __0)
	{
		airportFrame = Time.frameCount;
		parkedPlane = (__0 ? Singleton<PlaneContainer>.Instance : null);
		if (__0 && PreviewParkedInstruments)
		{
			__0 = false;
		}
	}

	private static void ChooseAirportPresentation(ref bool __0)
	{
		if (__0 && PreviewParkedInstruments)
		{
			__0 = false;
		}
	}

	private static void ShowParkedMeters(PlaneHUD __instance)
	{
		bool flag = Plugin.ParkedGaugesRequested && Plugin.InFlight && (bool)parkedPlane && parkedPlane == Singleton<PlaneContainer>.Instance && airportFrame == Time.frameCount;
		RectTransform rectTransform = (__instance.meters ? (__instance.meters.transform as RectTransform) : null);
		if (!rectTransform || !flag)
		{
			ReleaseMeterLift();
			return;
		}
		rectTransform.localScale = Vector3.one;
		if (raisedMeters != rectTransform)
		{
			ReleaseMeterLift();
		}
		float num = 0f;
		RectTransform rectTransform2 = (((bool)__instance.moneyIndicator && __instance.moneyIndicator.activeInHierarchy) ? (__instance.moneyIndicator.transform as RectTransform) : null);
		RectTransform rectTransform3 = rectTransform.parent as RectTransform;
		if ((bool)rectTransform2 && (bool)rectTransform3)
		{
			rectTransform2.GetWorldCorners(moneyCorners);
			num = Mathf.Max(0f, rectTransform3.InverseTransformPoint(moneyCorners[1]).y - rectTransform3.rect.yMin + 5f);
		}
		if (!Mathf.Approximately(num, meterLift))
		{
			rectTransform.anchoredPosition += Vector2.up * (num - meterLift);
		}
		raisedMeters = rectTransform;
		meterLift = num;
	}

	private static void ReleaseMeterLift()
	{
		if ((bool)raisedMeters && meterLift != 0f)
		{
			raisedMeters.anchoredPosition -= Vector2.up * meterLift;
		}
		raisedMeters = null;
		meterLift = 0f;
	}

	private static bool AllowConstructionInput()
	{
		if (GameManager.gameMode == GameMode.Building)
		{
			Plugin instance = Plugin.Instance;
			if ((object)instance == null)
			{
				return true;
			}
			return instance.Menu?.BlocksFlight != true;
		}
		return true;
	}

	private static bool AllowMouseSteering()
	{
		Plugin instance = Plugin.Instance;
		if ((object)instance == null)
		{
			return true;
		}
		return instance.Menu?.BlocksFlight != true;
	}

	private static bool AllowNativePause()
	{
		WeatherMenu weatherMenu = Plugin.Instance?.Menu;
		if (weatherMenu == null)
		{
			return true;
		}
		if (weatherMenu.IsOpen)
		{
			Keyboard current = Keyboard.current;
			if (current == null || !current.escapeKey.wasPressedThisFrame)
			{
				Gamepad current2 = Gamepad.current;
				if (current2 == null || !current2.startButton.wasPressedThisFrame)
				{
					goto IL_0055;
				}
			}
			weatherMenu.Back();
		}
		goto IL_0055;
		IL_0055:
		return !weatherMenu.BlocksFlight;
	}

	private static void SuppressFlightInput(InputManager __instance)
	{
		Plugin instance = Plugin.Instance;
		if ((object)instance != null && instance.Menu?.BlocksFlight == true)
		{
			__instance.pitchInput = (__instance.rollInput = (__instance.yawInput = (__instance.throttleInput = 0f)));
			__instance.wheelRetraction = false;
		}
	}

	private static void KeepCursorVisible(MouseInput __instance)
	{
		Plugin instance = Plugin.Instance;
		if ((object)instance != null && instance.Menu?.IsOpen == true)
		{
			string text = (__instance.playerInput ? __instance.playerInput.currentControlScheme : "keyboard");
			bool flag = text == "gamepad" || text == "joystick";
			if ((bool)__instance.virtualCursorTransform)
			{
				__instance.virtualCursorTransform.gameObject.SetActive(flag);
			}
			Cursor.visible = !flag;
			Cursor.lockState = CursorLockMode.None;
		}
	}

	public void Tick()
	{
		Keyboard current = Keyboard.current;
		if (!IsOpen)
		{
			if (current != null && current[plugin.EffectiveMenuKey].wasPressedThisFrame)
			{
				Open();
			}
			else if (plugin.TestShortcut.Value && current != null && current.f9Key.wasPressedThisFrame && Plugin.GameplayInputAllowed)
			{
				plugin.NextWeather(test: true);
			}
			return;
		}
		if (!Allowed || GameManager.gameMode != openedMode)
		{
			Close();
			return;
		}
		if (layoutExitFrame == Time.frameCount || backFrame == Time.frameCount)
		{
			return;
		}
		if ((bool)clockFace && clockFace.gameObject.activeSelf)
		{
			if (current == null || !current.escapeKey.wasPressedThisFrame)
			{
				Gamepad current2 = Gamepad.current;
				if (current2 == null || !current2.startButton.wasPressedThisFrame)
				{
					if (current != null && current[plugin.EffectiveMenuKey].wasPressedThisFrame)
					{
						Close();
					}
					else
					{
						RefreshClock();
					}
					return;
				}
			}
			Back();
			return;
		}
		if ((bool)presetFace && presetFace.gameObject.activeSelf)
		{
			if (current == null || !current.escapeKey.wasPressedThisFrame)
			{
				Gamepad current3 = Gamepad.current;
				if (current3 == null || !current3.startButton.wasPressedThisFrame)
				{
					if (current != null && current[plugin.EffectiveMenuKey].wasPressedThisFrame)
					{
						Close();
					}
					else
					{
						PositionPresets();
					}
					return;
				}
			}
			Back();
			return;
		}
		if (IsEditingLayout)
		{
			if (GameManager.gameMode == GameMode.Building)
			{
				plugin.Layout.PrepareHangarPreview();
			}
			if (current == null || !current.escapeKey.wasPressedThisFrame)
			{
				Gamepad current4 = Gamepad.current;
				if (current4 == null || !current4.startButton.wasPressedThisFrame)
				{
					if (!OwnsTextFocus && current != null && current[plugin.EffectiveMenuKey].wasPressedThisFrame)
					{
						FinishLayout(save: false);
					}
					else
					{
						editor.Tick();
					}
					goto IL_0215;
				}
			}
			Back();
			goto IL_0215;
		}
		if (current != null)
		{
			if (current[plugin.EffectiveMenuKey].wasPressedThisFrame || current.escapeKey.wasPressedThisFrame)
			{
				Close();
				return;
			}
			if (!SliderSelected && current.leftArrowKey.wasPressedThisFrame)
			{
				SelectPreset(AtmosphereModel.Cycle(PendingKind, -1));
			}
			if (!SliderSelected && current.rightArrowKey.wasPressedThisFrame)
			{
				SelectPreset(AtmosphereModel.Cycle(PendingKind, 1));
			}
			if (current.rKey.wasPressedThisFrame)
			{
				Randomize();
			}
			if (current.aKey.wasPressedThisFrame)
			{
				SetPendingAutomatic(!PendingAutomatic);
			}
		}
		if (IsOpen)
		{
			GameObject gameObject = (EventSystem.current ? EventSystem.current.currentSelectedGameObject : null);
			if ((bool)EventSystem.current && (!gameObject || !gameObject.transform.IsChildOf(root.transform)))
			{
				EventSystem.current.SetSelectedGameObject(automatic.GetComponentInParent<Button>().gameObject);
			}
			Refresh();
			EnsureSelectionVisible();
			if ((bool)Singleton<InputManager>.Instance)
			{
				SuppressFlightInput(Singleton<InputManager>.Instance);
			}
		}
		return;
		IL_0215:
		if ((bool)Singleton<InputManager>.Instance)
		{
			SuppressFlightInput(Singleton<InputManager>.Instance);
		}
	}

	private void OpenLayout(TMP_FontAsset font)
	{
		if (editor == null && IsOpen)
		{
			plugin.Layout.Begin();
			if (GameManager.gameMode == GameMode.Building)
			{
				plugin.Layout.PrepareHangarPreview();
			}
			face.gameObject.SetActive(value: false);
			editor = new HudLayoutEditor((RectTransform)root.transform, font, plugin.Layout, FinishLayout);
		}
	}

	private void FinishLayout(bool save)
	{
		if (editor != null)
		{
			editor.Dispose();
			editor = null;
			plugin.Layout.Finish(save);
			layoutExitFrame = Time.frameCount;
			face.gameObject.SetActive(value: true);
			Transform transform = face.Find("Customize UI");
			if ((bool)EventSystem.current && (bool)transform)
			{
				EventSystem.current.SetSelectedGameObject(transform.gameObject);
			}
			Refresh();
		}
	}

	private void Back()
	{
		if (layoutExitFrame == Time.frameCount || backFrame == Time.frameCount)
		{
			return;
		}
		backFrame = Time.frameCount;
		if ((bool)clockFace && clockFace.gameObject.activeSelf)
		{
			CloseClock();
		}
		else if ((bool)presetFace && presetFace.gameObject.activeSelf)
		{
			ClosePresets();
		}
		else if (!IsEditingLayout || !editor.ConsumeBack())
		{
			if (IsEditingLayout)
			{
				FinishLayout(save: false);
			}
			else
			{
				Close();
			}
		}
	}

	private void EnsureSelectionVisible()
	{
		GameObject gameObject = (EventSystem.current ? EventSystem.current.currentSelectedGameObject : null);
		if (gameObject == lastSelection)
		{
			return;
		}
		lastSelection = gameObject;
		if (!gameObject || !gameObject.transform.IsChildOf(content))
		{
			return;
		}
		RectTransform rectTransform = gameObject.transform as RectTransform;
		if (!rectTransform)
		{
			return;
		}
		Vector3[] array = new Vector3[4];
		rectTransform.GetWorldCorners(array);
		float y = viewport.InverseTransformPoint(array[0]).y;
		float y2 = viewport.InverseTransformPoint(array[1]).y;
		if ((bool)gameObject.GetComponent<Slider>())
		{
			RectTransform rectTransform2 = content.Find(gameObject.name + " value") as RectTransform;
			if ((bool)rectTransform2)
			{
				rectTransform2.GetWorldCorners(array);
				y2 = viewport.InverseTransformPoint(array[1]).y;
			}
		}
		float num;
		if (y < viewport.rect.yMin)
		{
			num = viewport.rect.yMin - y;
		}
		else
		{
			num = ((y2 > viewport.rect.yMax) ? (viewport.rect.yMax - y2) : 0f);
		}
		Vector2 anchoredPosition = content.anchoredPosition;
		anchoredPosition.y = Mathf.Clamp(anchoredPosition.y + num, 0f, Mathf.Max(0f, content.rect.height - viewport.rect.height));
		content.anchoredPosition = anchoredPosition;
	}

	public void Open()
	{
		InstrumentTestView testView = plugin.TestView;
		if (testView != null && testView.PlayerActive)
		{
			plugin.TestView.Close();
		}
		else
		{
			if (IsOpen || closedFrame == Time.frameCount || !Allowed || !Singleton<InputManager>.Instance)
			{
				return;
			}
			TMP_FontAsset font = null;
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
				return;
			}
			openedMode = GameManager.gameMode;
			pendingInstruments = plugin.ShowFlightInstruments.Value;
			pendingTransition = plugin.Transition.Value;
			pendingIntensity = plugin.Intensity.Value;
			pendingVolume = plugin.EffectsVolume.Value;
			PendingKind = plugin.Model.TargetKind;
			PendingDirection = plugin.Model.TargetWindDirection;
			PendingVariation = plugin.Model.TargetVariation;
			PendingAutomatic = plugin.Automatic.Value;
			selectionChanged = false;
			previousCursorVisible = Cursor.visible;
			previousCursorLock = Cursor.lockState;
			cursorOwner = Singleton<MouseInput>.Instance;
			previousScheme = (((bool)cursorOwner && (bool)cursorOwner.playerInput) ? cursorOwner.playerInput.currentControlScheme : null);
			previousVirtualVisible = (bool)cursorOwner && (bool)cursorOwner.virtualCursorTransform && cursorOwner.virtualCursorTransform.gameObject.activeSelf;
			previousSelection = (EventSystem.current ? EventSystem.current.currentSelectedGameObject : null);
			root = new GameObject("Weather keyboard menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(WeatherMenuBlocker));
			Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			Canvas.sortingOrder = 20;
			CanvasScaler component = root.GetComponent<CanvasScaler>();
			component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component.referenceResolution = new Vector2(1920f, 1080f);
			component.matchWidthOrHeight = 1f;
			blocker = root.GetComponent<WeatherMenuBlocker>();
			blocker.Claim();
			SuppressFlightInput(Singleton<InputManager>.Instance);
			RectTransform rectTransform = InstrumentUi.Rect(root.transform, "Weather input shield", Vector2.zero, Vector2.zero);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			rectTransform.gameObject.AddComponent<Image>().color = Color.clear;
			face = InstrumentUi.Face(root.transform, "Weather menu face", Vector2.zero, new Vector2(370f, 580f));
			RectTransform rectTransform2 = face;
			offsetMin = (face.anchorMax = new Vector2(0f, 1f));
			rectTransform2.anchorMin = offsetMin;
			face.pivot = new Vector2(0f, 1f);
			face.GetComponent<InstrumentFace>().raycastTarget = true;
			InstrumentUi.Text(face, font, "Weather menu title", new Vector2(-45f, -30f), new Vector2(240f, 38f), 27f, "Weather");
			Button(face, font, "Close weather menu", "×", new Vector2(148f, -30f), new Vector2(40f, 38f), Close);
			instruments = Button(face, font, "Flight instruments", "", new Vector2(-87f, -76f), new Vector2(160f, 38f), () =>
			{
				pendingInstruments = !pendingInstruments;
				Refresh();
			});
			if (openedMode == GameMode.Flying)
			{
				Button(face, font, "Instrument-only flight", "Fly instruments only", new Vector2(84f, -76f), new Vector2(166f, 38f), () =>
				{
					Close();
					plugin.TestView.RequestInstrumentFlight();
				});
			}
			else
			{
				RectTransform rectTransform3 = (RectTransform)instruments.GetComponentInParent<Button>().transform;
				rectTransform3.anchoredPosition = new Vector2(0f, -76f);
				rectTransform3.sizeDelta = new Vector2(334f, 38f);
			}
			Button(face, font, "Customize UI", "Customize UI", new Vector2(-87f, -120f), new Vector2(160f, 36f), () =>
			{
				OpenLayout(font);
			});
			timeButton = Button(face, font, "Time of day", "Time of day", new Vector2(84f, -120f), new Vector2(166f, 36f), () =>
			{
				OpenClock(font);
			}).GetComponentInParent<Button>();
			viewport = InstrumentUi.Rect(face, "Weather scroll viewport", new Vector2(0f, -148f), new Vector2(342f, 420f));
			viewport.pivot = new Vector2(0.5f, 1f);
			viewport.gameObject.AddComponent<RectMask2D>();
			Image image = viewport.gameObject.AddComponent<Image>();
			image.color = Color.clear;
			image.raycastTarget = true;
			content = InstrumentUi.Rect(viewport, "Weather scroll content", Vector2.zero, new Vector2(342f, 982f));
			content.pivot = new Vector2(0.5f, 1f);
			ScrollRect scrollRect = viewport.gameObject.AddComponent<ScrollRect>();
			scrollRect.viewport = viewport;
			scrollRect.content = content;
			scrollRect.horizontal = false;
			scrollRect.vertical = true;
			scrollRect.movementType = ScrollRect.MovementType.Clamped;
			scrollRect.scrollSensitivity = 35f;
			scrollbarRect = InstrumentUi.Rect(face, "Weather scrollbar", new Vector2(178f, -148f), new Vector2(8f, 420f));
			scrollbarRect.pivot = new Vector2(0.5f, 1f);
			scrollbarRect.gameObject.AddComponent<Image>().color = new Color32(167, 169, 173, byte.MaxValue);
			RectTransform rectTransform4 = InstrumentUi.Rect(scrollbarRect, "Scroll handle", Vector2.zero, Vector2.zero);
			rectTransform4.anchorMin = Vector2.zero;
			rectTransform4.anchorMax = Vector2.one;
			offsetMin = (rectTransform4.offsetMax = Vector2.zero);
			rectTransform4.offsetMin = offsetMin;
			Image image2 = rectTransform4.gameObject.AddComponent<Image>();
			image2.color = new Color32(86, 90, 94, byte.MaxValue);
			Scrollbar scrollbar = scrollbarRect.gameObject.AddComponent<Scrollbar>();
			scrollbar.handleRect = rectTransform4;
			scrollbar.targetGraphic = image2;
			scrollbar.direction = Scrollbar.Direction.BottomToTop;
			scrollbar.navigation = new Navigation
			{
				mode = Navigation.Mode.None
			};
			scrollRect.verticalScrollbar = scrollbar;
			scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			active = Text(content, font, "Active conditions", -14f, 26f, 20f);
			active.enableAutoSizing = true;
			active.fontSizeMin = 15f;
			active.fontSizeMax = 20f;
			windArrow = WindArrow.Create(content, "Menu wind arrow", new Vector2(-85f, -43f), 20f);
			activeWind = InstrumentUi.Text(content, font, "Menu wind speed", new Vector2(16f, -43f), new Vector2(185f, 26f), 20f);
			activeGust = Text(content, font, "Active gusts", -70f, 24f, 18f);
			automatic = Button(content, font, "Automatic weather", "", new Vector2(0f, -110f), new Vector2(334f, 44f), () =>
			{
				SetPendingAutomatic(!PendingAutomatic);
			});
			InstrumentUi.Text(content, font, "Choose weather label", new Vector2(0f, -153f), new Vector2(334f, 30f), 21f, "Choose weather");
			Button(content, font, "Previous weather", "<", new Vector2(-147f, -194f), new Vector2(38f, 40f), () =>
			{
				SelectPreset(AtmosphereModel.Cycle(PendingKind, -1));
			});
			selection = Button(content, font, "Choose weather preset", "", new Vector2(0f, -194f), new Vector2(252f, 44f), () =>
			{
				OpenPresets(font);
			});
			selection.name = "Selected weather";
			selection.rectTransform.anchoredPosition = new Vector2(7f, -22f);
			selection.rectTransform.sizeDelta = new Vector2(170f, 40f);
			presetButton = selection.GetComponentInParent<Button>();
			Transform transform = presetButton.targetGraphic.transform;
			RectTransform rectTransform5 = InstrumentUi.Rect(transform, "Weather menu symbol", new Vector2(-101f, -22f), new Vector2(34f, 34f));
			symbol = rectTransform5.gameObject.AddComponent<WeatherSymbol>();
			symbol.raycastTarget = false;
			ApproachCaret approachCaret = InstrumentUi.Rect(transform, "Weather preset dropdown", new Vector2(104f, -22f), new Vector2(13f, 10f)).gameObject.AddComponent<ApproachCaret>();
			approachCaret.color = InstrumentUi.Ink;
			approachCaret.raycastTarget = false;
			Button(content, font, "Next weather", ">", new Vector2(147f, -194f), new Vector2(38f, 40f), () =>
			{
				SelectPreset(AtmosphereModel.Cycle(PendingKind, 1));
			});
			InstrumentUi.Text(content, font, "Pending summary label", new Vector2(0f, -239f), new Vector2(334f, 30f), 21f, "Pending conditions");
			details = Text(content, font, "Pending condition summary", -329f, 144f, 20f);
			details.textWrappingMode = TextWrappingModes.Normal;
			directionChoice = Button(content, font, "Wind toward", "", new Vector2(-80f, -435f), new Vector2(174f, 42f), CycleWindDirection);
			Button(content, font, "Random weather", "Randomize [R]", new Vector2(89f, -435f), new Vector2(156f, 42f), Randomize);
			atmosphereDetails = Text(content, font, "Atmosphere details", -508f, 100f, 17f);
			TuningSlider(content, font, "Automatic transition", 582f, 30f, 600f, pendingTransition, " s", whole: true, (float v) =>
			{
				pendingTransition = v;
			});
			TuningSlider(content, font, "Weather intensity", 652f, 0f, 1.5f, pendingIntensity, "×", whole: false, (float v) =>
			{
				pendingIntensity = v;
			});
			TuningSlider(content, font, "Weather volume", 722f, 0f, 1f, pendingVolume, "%", whole: false, (float v) =>
			{
				pendingVolume = v;
			});
			TMP_Text tMP_Text2 = Text(content, font, "Flight instruments guide", -862f, 186f, 17f);
			tMP_Text2.textWrappingMode = TextWrappingModes.Normal;
			tMP_Text2.text = (plugin.GaugesShortcutEnabled ? (Plugin.CompactKeyLabel(plugin.GaugesKey.Value) + " toggles gauges. ") : "") + "AIR: airspeed. VS: climb/descent in units/s. Wind arrow: up is nose in flight, north in hangar.\n\nGPS: left/right from track (nose if stopped). Clear your pin to follow the objective.";
			footer = InstrumentUi.Rect(face, "Weather menu actions", Vector2.zero, new Vector2(342f, 120f));
			RectTransform rectTransform6 = footer;
			offsetMin = (footer.anchorMax = new Vector2(0.5f, 0f));
			rectTransform6.anchorMin = offsetMin;
			footer.pivot = new Vector2(0.5f, 0f);
			footer.anchoredPosition = new Vector2(0f, 10f);
			applyConsequence = InstrumentUi.Text(footer, font, "Apply consequence", new Vector2(0f, -16f), new Vector2(334f, 28f), 19f);
			Button(footer, font, "Cancel weather", "Cancel", new Vector2(-88f, -58f), new Vector2(164f, 42f), Close);
			Button(footer, font, "Apply weather", "Apply", new Vector2(88f, -58f), new Vector2(164f, 42f), Apply);
			for (int num = 0; num < controls.Count; num++)
			{
				Navigation navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit
				};
				Selectable selectOnUp = (navigation.selectOnLeft = controls[(num + controls.Count - 1) % controls.Count]);
				navigation.selectOnUp = selectOnUp;
				selectOnUp = (navigation.selectOnRight = controls[(num + 1) % controls.Count]);
				navigation.selectOnDown = selectOnUp;
				if (controls[num] is Slider)
				{
					navigation.selectOnLeft = null;
					navigation.selectOnRight = null;
				}
				controls[num].navigation = navigation;
			}
			if ((bool)cursorOwner)
			{
				KeepCursorVisible(cursorOwner);
			}
			else
			{
				Cursor.visible = true;
				Cursor.lockState = CursorLockMode.None;
			}
			if ((bool)EventSystem.current)
			{
				EventSystem.current.SetSelectedGameObject(automatic.GetComponentInParent<Button>().gameObject);
			}
			lastSelection = null;
			Refresh();
		}
	}

	private void OpenPresets(TMP_FontAsset font)
	{
		if (!presetFace)
		{
			int count = controls.Count;
			presetFace = InstrumentUi.Face(root.transform, "Weather presets", Vector2.zero, new Vector2(370f, 290f));
			RectTransform rectTransform = presetFace;
			RectTransform rectTransform2 = presetFace;
			Vector2 vector = (presetFace.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			presetFace.GetComponent<InstrumentFace>().raycastTarget = true;
			Text(presetFace, font, "Preset list title", -28f, 34f, 25f).text = "Choose weather";
			WeatherKind[] array = (WeatherKind[])Enum.GetValues(typeof(WeatherKind));
			presetOptions = new TMP_Text[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				WeatherKind kind = array[i];
				TMP_Text tMP_Text = Button(presetFace, font, "Weather preset " + kind, FlightHud.WeatherName(kind), new Vector2((i % 2 == 0) ? (-85) : 85, -70 - 46 * (i / 2)), new Vector2(163f, 40f), () =>
				{
					SelectPreset(kind);
					ClosePresets();
				});
				presetOptions[i] = tMP_Text;
			}
			Button(presetFace, font, "Weather presets back", "Back", new Vector2(0f, -258f), new Vector2(163f, 38f), ClosePresets);
			for (int num = count; num < controls.Count; num++)
			{
				Navigation navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit
				};
				Selectable selectOnDown = (navigation.selectOnRight = controls[(num + 1 < controls.Count) ? (num + 1) : count]);
				navigation.selectOnDown = selectOnDown;
				selectOnDown = (navigation.selectOnLeft = controls[(num > count) ? (num - 1) : (controls.Count - 1)]);
				navigation.selectOnUp = selectOnDown;
				controls[num].navigation = navigation;
			}
		}
		for (int num2 = 0; num2 < presetOptions.Length; num2++)
		{
			TMP_Text obj = presetOptions[num2];
			bool flag = !PendingAutomatic && num2 == (int)PendingKind;
			InstrumentFace componentInParent = obj.GetComponentInParent<InstrumentFace>(includeInactive: true);
			componentInParent.Fill = (flag ? new Color?(new Color32(53, 77, 92, byte.MaxValue)) : ((Color?)null));
			componentInParent.SetVerticesDirty();
			obj.color = (flag ? Color.white : InstrumentUi.Ink);
		}
		face.gameObject.SetActive(value: false);
		presetFace.gameObject.SetActive(value: true);
		PositionPresets();
		if ((bool)EventSystem.current)
		{
			EventSystem.current.SetSelectedGameObject(presetOptions[(int)((!PendingAutomatic) ? PendingKind : WeatherKind.Clear)].GetComponentInParent<Button>().gameObject);
		}
	}

	private void PositionPresets()
	{
		RefreshMenuPosition();
		presetFace.anchoredPosition = face.anchoredPosition;
		presetFace.localScale = Vector3.one * Mathf.Min(face.localScale.x, face.rect.height * face.localScale.x / presetFace.rect.height);
	}

	private void ClosePresets()
	{
		presetFace.gameObject.SetActive(value: false);
		face.gameObject.SetActive(value: true);
		Refresh();
		if ((bool)EventSystem.current)
		{
			EventSystem.current.SetSelectedGameObject(presetButton.gameObject);
		}
	}

	private void OpenClock(TMP_FontAsset font)
	{
		if (!clockFace)
		{
			int count = controls.Count;
			clockFace = InstrumentUi.Face(root.transform, "Daylight settings", Vector2.zero, new Vector2(370f, 322f));
			RectTransform rectTransform = clockFace;
			RectTransform rectTransform2 = clockFace;
			Vector2 vector = (clockFace.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			clockFace.GetComponent<InstrumentFace>().raycastTarget = true;
			Text(clockFace, font, "Clock title", -25f, 34f, 25f).text = "Time of day";
			clockReadout = Text(clockFace, font, "Local clock", -71f, 42f, 32f);
			Button(clockFace, font, "Earlier", " −1 h", new Vector2(-117f, -71f), new Vector2(79f, 34f), () =>
			{
				plugin.Clock.SetMinutes(plugin.Clock.Minutes - 60f);
			});
			Button(clockFace, font, "Later", "+1 h", new Vector2(117f, -71f), new Vector2(79f, 34f), () =>
			{
				plugin.Clock.SetMinutes(plugin.Clock.Minutes + 60f);
			});
			string[] array = new string[4] { "Dawn", "Noon", "Dusk", "Midnight" };
			int[] array2 = new int[4] { 360, 720, 1080, 0 };
			for (int num = 0; num < 4; num++)
			{
				int value = array2[num];
				Button(clockFace, font, array[num], array[num], new Vector2(-126 + 84 * num, -120f), new Vector2(82f, 34f), () =>
				{
					plugin.Clock.SetMinutes(value);
				});
			}
			clockRate = Text(clockFace, font, "Cycle duration", -165f, 35f, 18f);
			Button(clockFace, font, "Slower clock", "Slower", new Vector2(-86f, -202f), new Vector2(160f, 34f), () =>
			{
				plugin.Clock.ChangeRate(-1);
			});
			Button(clockFace, font, "Faster clock", "Faster", new Vector2(86f, -202f), new Vector2(160f, 34f), () =>
			{
				plugin.Clock.ChangeRate(1);
			});
			lockLabel = Button(clockFace, font, "Lock clock", "Lock time", new Vector2(0f, -248f), new Vector2(334f, 38f), () =>
			{
				plugin.Clock.ToggleLock();
			});
			Button(clockFace, font, "Clock back", "Done", new Vector2(0f, -296f), new Vector2(164f, 36f), CloseClock);
			for (int num2 = count; num2 < controls.Count; num2++)
			{
				Navigation navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit
				};
				Selectable selectOnDown = (navigation.selectOnRight = controls[(num2 + 1 < controls.Count) ? (num2 + 1) : count]);
				navigation.selectOnDown = selectOnDown;
				selectOnDown = (navigation.selectOnLeft = controls[(num2 > count) ? (num2 - 1) : (controls.Count - 1)]);
				navigation.selectOnUp = selectOnDown;
				controls[num2].navigation = navigation;
			}
		}
		face.gameObject.SetActive(value: false);
		clockFace.gameObject.SetActive(value: true);
		RefreshClock();
		if ((bool)EventSystem.current)
		{
			EventSystem.current.SetSelectedGameObject(lockLabel.GetComponentInParent<Button>().gameObject);
		}
	}

	private void RefreshClock()
	{
		clockFace.localScale = face.localScale;
		clockFace.anchoredPosition = face.anchoredPosition;
		DayClock clock = plugin.Clock;
		clockReadout.text = clock.Display;
		clockRate.text = clock.Rate.ToString("0.##") + "×    " + (24f / clock.Rate).ToString("0.#") + " min per day";
		lockLabel.text = (clock.Locked ? "Unlock time" : "Lock time");
		lockLabel.GetComponentInParent<InstrumentFace>().SetToggle(clock.Locked);
	}

	private void CloseClock()
	{
		clockFace.gameObject.SetActive(value: false);
		face.gameObject.SetActive(value: true);
		Refresh();
		if ((bool)EventSystem.current)
		{
			EventSystem.current.SetSelectedGameObject(timeButton.gameObject);
		}
	}

	private static TMP_Text Text(Transform parent, TMP_FontAsset font, string name, float y, float height, float size)
	{
		return InstrumentUi.Text(parent, font, name, new Vector2(0f, y), new Vector2(334f, height), size);
	}

	private TMP_Text Button(Transform parent, TMP_FontAsset font, string name, string caption, Vector2 position, Vector2 size, UnityAction action)
	{
		InstrumentButton instrumentButton = InstrumentButton.Create(InstrumentUi.Rect(parent, name, position, size));
		controls.Add(instrumentButton);
		ColorBlock colors = instrumentButton.colors;
		colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f);
		colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
		instrumentButton.colors = colors;
		instrumentButton.onClick.AddListener(action);
		TMP_Text tMP_Text = InstrumentUi.Text(instrumentButton.targetGraphic.rectTransform, font, name + " label", new Vector2(0f, (0f - size.y) / 2f), size - new Vector2(12f, 4f), 21f, caption);
		tMP_Text.enableAutoSizing = true;
		tMP_Text.fontSizeMin = 14f;
		tMP_Text.fontSizeMax = 21f;
		return tMP_Text;
	}

	private void TuningSlider(RectTransform parent, TMP_FontAsset font, string name, float y, float min, float max, float initial, string unit, bool whole, UnityAction<float> changed)
	{
		TMP_Text label = InstrumentUi.Text(parent, font, name + " value", new Vector2(0f, 0f - y), new Vector2(330f, 26f), 19f);
		RectTransform rectTransform = InstrumentUi.Face(parent, name, new Vector2(0f, 0f - y - 31f), new Vector2(300f, 18f), inset: true);
		rectTransform.GetComponent<InstrumentFace>().raycastTarget = true;
		RectTransform rectTransform2 = InstrumentUi.Rect(rectTransform, "Travel", Vector2.zero, Vector2.zero);
		rectTransform2.anchorMin = Vector2.zero;
		rectTransform2.anchorMax = Vector2.one;
		rectTransform2.offsetMin = new Vector2(10f, 0f);
		rectTransform2.offsetMax = new Vector2(-10f, 0f);
		RectTransform rectTransform3 = InstrumentUi.Face(rectTransform2, "Handle", Vector2.zero, new Vector2(22f, 25f));
		Slider slider = rectTransform.gameObject.AddComponent<Slider>();
		slider.targetGraphic = rectTransform3.GetComponent<InstrumentFace>();
		slider.handleRect = rectTransform3;
		slider.minValue = min;
		slider.maxValue = max;
		slider.wholeNumbers = whole;
		slider.SetValueWithoutNotify(initial);
		UnityAction<float> unityAction = (float value) =>
		{
			float num = ((unit == "%") ? (value * 100f) : value);
			label.text = name + "   " + num.ToString((whole || unit == "%") ? "0" : "0.00") + unit;
		};
		unityAction(initial);
		slider.onValueChanged.AddListener(unityAction);
		slider.onValueChanged.AddListener(changed);
		controls.Add(slider);
	}

	public void SelectPreset(WeatherKind kind)
	{
		PendingKind = kind;
		PendingVariation = 0;
		PendingAutomatic = false;
		selectionChanged = true;
		Refresh();
	}

	public void SetPendingAutomatic(bool value)
	{
		PendingAutomatic = value;
		Refresh();
	}

	private void CycleWindDirection()
	{
		PendingDirection = Mathf.Repeat((Mathf.RoundToInt(PendingDirection / 45f) + 1) * 45, 360f);
		PendingAutomatic = false;
		selectionChanged = true;
		Refresh();
	}

	public void Randomize()
	{
		plugin.Model.PreviewRandom(out var kind, out var direction, out var variation);
		PendingKind = kind;
		PendingDirection = direction;
		PendingVariation = variation;
		PendingAutomatic = false;
		selectionChanged = true;
		Refresh();
	}

	public void Apply()
	{
		if (!IsOpen)
		{
			return;
		}
		plugin.ShowFlightInstruments.Value = pendingInstruments;
		plugin.Transition.Value = pendingTransition;
		plugin.Model.TransitionSeconds = pendingTransition;
		plugin.Intensity.Value = pendingIntensity;
		plugin.EffectsVolume.Value = pendingVolume;
		if (WeatherChangePending)
		{
			if (PendingAutomatic)
			{
				plugin.SetAutomatic(value: true);
			}
			else
			{
				plugin.ChoosePattern(PendingKind, PendingDirection, PendingVariation);
			}
		}
		Close();
	}

	private void RefreshMenuPosition()
	{
		float num = Mathf.Clamp(plugin.HudScale.Value, 0.85f, 1.25f);
		face.localScale = Vector3.one * num;
		Vector2 weatherOrigin = NativeHudLayout.GetWeatherOrigin(Canvas);
		weatherOrigin.y = Mathf.Max(-160f, weatherOrigin.y);
		face.anchoredPosition = weatherOrigin;
		float num2 = Mathf.Min(700f, NativeHudLayout.GetMenuHeight(Canvas, num));
		face.sizeDelta = new Vector2(370f, num2);
		viewport.sizeDelta = new Vector2(342f, Mathf.Max(30f, num2 - 282f));
		scrollbarRect.sizeDelta = new Vector2(8f, viewport.sizeDelta.y);
	}

	public void Refresh()
	{
		if (IsOpen && face.gameObject.activeSelf)
		{
			if (!selectionChanged)
			{
				PendingKind = plugin.Model.TargetKind;
				PendingDirection = plugin.Model.TargetWindDirection;
				PendingVariation = plugin.Model.TargetVariation;
			}
			RefreshMenuPosition();
			TMP_Text tMP_Text = applyConsequence;
			string text;
			if (WeatherChangePending)
			{
				text = (PendingAutomatic ? "Apply resumes automatic weather" : "Apply sets weather immediately");
			}
			else
			{
				text = "Apply saves settings";
			}
			tMP_Text.text = text;
			instruments.text = "Extra gauges  " + (pendingInstruments ? "On" : "Off");
			instruments.GetComponentInParent<InstrumentFace>().SetToggle(pendingInstruments);
			PlaneContainer planeContainer = (Plugin.InFlight ? Singleton<PlaneContainer>.Instance : null);
			Vector3 wind = (planeContainer ? WeatherReadout.LocalWind(planeContainer, plugin.Model) : (plugin.Model.State.Wind * plugin.Model.EffectiveIntensity));
			active.text = "Active · " + WeatherReadout.Active(plugin.Model);
			windArrow.Set(wind, WeatherReadout.ArrowReference(planeContainer));
			string text2 = (planeContainer ? "Wind " : "Forecast ");
			activeWind.text = text2 + ((wind.sqrMagnitude < 0.25f) ? "calm" : (WeatherReadout.Speed(wind) + " toward " + WeatherReadout.Toward(wind)));
			activeGust.text = (planeContainer ? WeatherReadout.Gust(plugin.Model.State, plugin.Model.EffectiveIntensity, TerrainField.Clearance(planeContainer.transform.position)) : WeatherReadout.Gust(plugin.Model.State, plugin.Model.EffectiveIntensity));
			if (WetRunwayPhysics.Ready)
			{
				TMP_Text tMP_Text2 = activeGust;
				tMP_Text2.text = tMP_Text2.text + ((activeGust.text.Length > 0) ? "   ·   " : "") + "Runway " + WetRunwayPhysics.Condition.ToLowerInvariant();
			}
			automatic.text = "Automatic weather · " + (PendingAutomatic ? "On" : "Off") + " [A]";
			automatic.GetComponentInParent<InstrumentFace>().SetToggle(PendingAutomatic);
			selection.text = (PendingAutomatic ? "Automatic schedule" : FlightHud.WeatherName(PendingKind));
			symbol.Set(PendingKind);
			directionChoice.text = "Wind toward " + WeatherReadout.CompassPoint(PendingDirection) + "  ›";
			WeatherState state = AtmosphereModel.Pattern(PendingKind, PendingDirection, PendingVariation);
			bool flag = state.LowCloud * pendingIntensity > 0.25f;
			string text3;
			if (flag)
			{
				text3 = "Low cloud and fog";
			}
			else if (state.Cloud > 0.65f)
			{
				text3 = "Overcast";
			}
			else
			{
				text3 = ((state.Cloud > 0.12f) ? "Partly cloudy" : "Clear");
			}
			string text4;
			if (flag)
			{
				text4 = "Heavy rain";
			}
			else
			{
				text4 = ((state.Rain * pendingIntensity > 0.08f) ? "Light rain" : "Dry");
			}
			details.text = "Clouds · " + text3 + "\nPrecipitation · " + text4 + "\n" + WeatherReadout.Wind(state, pendingIntensity) + "\n" + WeatherReadout.Gust(state, pendingIntensity);
			if (flag)
			{
				TMP_Text tMP_Text3 = details;
				tMP_Text3.text = tMP_Text3.text + "\nTurbulence · " + ((state.Turbulence * pendingIntensity > 2f) ? "Strong" : "Moderate");
			}
			if (PendingAutomatic)
			{
				details.text = WeatherReadout.Schedule(plugin.Model);
			}
			if ((bool)planeContainer)
			{
				AirSample airSample = plugin.Model.Sample(planeContainer.transform.position);
				FlightReadings flightReadings = FlightTelemetry.Sample(planeContainer, plugin.Model);
				string text5 = (flightReadings.AirspeedValid ? (flightReadings.Airspeed.ToString("0.0") + " kt") : "—");
				string text6 = (flightReadings.MotionValid ? (flightReadings.GroundSpeed.ToString("0.0") + " kt") : "—");
				string text7 = LayeredAttitudeIndicator.ExactAttitude(flightReadings.Attitude).Replace("\n", "   ");
				atmosphereDetails.text = "Air density " + Mathf.RoundToInt(airSample.DensityRatio * 100f) + "% · " + Mathf.RoundToInt(airSample.TemperatureKelvin - 273.15f) + "°C\nAirspeed " + text5 + " · Ground " + text6 + "\n" + text7 + "\nTerrain warnings: " + (plugin.Advisories.Terrain.Available ? "available" : "data unavailable");
			}
			else
			{
				atmosphereDetails.text = "Hangar setup\nFlight readings and drag handles appear at the aircraft.";
			}
			Transform transform = footer.Find("Close hint");
			if (!transform)
			{
				InstrumentUi.Text(footer, active.font, "Close hint", new Vector2(0f, -99f), new Vector2(334f, 30f), 18f, plugin.MenuShortcutLabel + " or Esc to close");
			}
			else
			{
				transform.GetComponent<TMP_Text>().text = plugin.MenuShortcutLabel + " or Esc to close";
			}
		}
	}

	public void Close()
	{
		if (!root)
		{
			return;
		}
		if (editor != null)
		{
			editor.Dispose();
			editor = null;
			plugin.Layout.Finish(save: false);
		}
		closedFrame = Time.frameCount;
		bool num = (bool)Singleton<InputManager>.Instance && Singleton<InputManager>.Instance.currentInputBlocker == blocker;
		if ((bool)blocker)
		{
			blocker.Release();
		}
		if (num)
		{
			if ((((bool)cursorOwner && (bool)cursorOwner.playerInput) ? cursorOwner.playerInput.currentControlScheme : null) == previousScheme)
			{
				Cursor.visible = previousCursorVisible;
				Cursor.lockState = previousCursorLock;
				if ((bool)cursorOwner && (bool)cursorOwner.virtualCursorTransform)
				{
					cursorOwner.virtualCursorTransform.gameObject.SetActive(previousVirtualVisible);
				}
			}
			if ((bool)EventSystem.current)
			{
				EventSystem.current.SetSelectedGameObject(previousSelection);
			}
		}
		root.SetActive(value: false);
		UnityEngine.Object.Destroy(root);
		root = null;
		clockFace = null;
		presetFace = null;
		presetButton = null;
		presetOptions = null;
		blocker = null;
		cursorOwner = null;
		controls.Clear();
	}

	public void Dispose()
	{
		Close();
		ReleaseMeterLift();
		parkedPlane = null;
		airportFrame = -1;
		harmony.UnpatchSelf();
	}
}
