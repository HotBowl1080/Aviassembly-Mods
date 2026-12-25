using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class InstrumentTestView : IDisposable
{
	private struct RemovedBuffer
	{
		public Camera Camera;

		public CameraEvent Event;

		public CommandBuffer Buffer;
	}

	private struct CameraState
	{
		public CameraClearFlags Flags;

		public Color Background;
	}

	private readonly Plugin plugin;

	private GameObject badgeRoot;

	private Canvas badge;

	private bool active;

	private bool playerRequested;

	private GameObject playerCover;

	private readonly Dictionary<Renderer, bool> renderers = new Dictionary<Renderer, bool>();

	private readonly Dictionary<Camera, CameraState> cameras = new Dictionary<Camera, CameraState>();

	private readonly Dictionary<Behaviour, bool> effects = new Dictionary<Behaviour, bool>();

	private readonly List<RemovedBuffer> buffers = new List<RemovedBuffer>();

	private static readonly FieldInfo bufferPointer = AccessTools.Field(typeof(CommandBuffer), "m_Ptr");

	private InstrumentArtwork artwork;

	private PlaneContainer aircraft;

	private Camera ownerCamera;

	private int activeScene;

	private int aircraftScene;

	public bool Active
	{
		get
		{
			if (!active)
			{
				return PlayerActive;
			}
			return true;
		}
	}

	internal bool WantsPlayerFlight
	{
		get
		{
			if (!playerRequested)
			{
				return PlayerActive;
			}
			return true;
		}
	}

	public bool PlayerActive => playerCover != null;

	public Canvas BadgeCanvas => badge;

	public bool BindingEnabled
	{
		get
		{
			if (plugin.InstrumentTestShortcut.Value)
			{
				return plugin.EffectiveMenuKey != Key.F10;
			}
			return false;
		}
	}

	private static IntPtr BufferPointer(CommandBuffer buffer)
	{
		if (buffer == null || !(bufferPointer != null))
		{
			return IntPtr.Zero;
		}
		return (IntPtr)bufferPointer.GetValue(buffer);
	}

	private static bool SameBuffer(CommandBuffer a, CommandBuffer b)
	{
		IntPtr intPtr = BufferPointer(a);
		if (intPtr != IntPtr.Zero)
		{
			return intPtr == BufferPointer(b);
		}
		return false;
	}

	public void RequestInstrumentFlight()
	{
		playerRequested = true;
	}

	public InstrumentTestView(Plugin owner)
	{
		plugin = owner;
		SceneManager.activeSceneChanged += SceneChanged;
		SceneManager.sceneUnloaded += SceneUnloaded;
	}

	private void SceneChanged(Scene before, Scene after)
	{
		Close();
	}

	private void SceneUnloaded(Scene scene)
	{
		if (Active && (scene.handle == activeScene || scene.handle == aircraftScene))
		{
			Close();
		}
	}

	public void Tick(Camera camera, Canvas flightHud)
	{
		CanvasGroup canvasGroup = (flightHud ? flightHud.GetComponent<CanvasGroup>() : null);
		if (!FlightPhysics.Ready || !Plugin.GameplayInputAllowed || plugin.Menu.IsOpen || !camera || !camera.isActiveAndEnabled || (bool)camera.targetTexture || !flightHud || !flightHud.isActiveAndEnabled || ((bool)canvasGroup && (!(canvasGroup.alpha > 0.95f) || !canvasGroup.interactable)))
		{
			Close();
		}
		else if (Active && (aircraft != Singleton<PlaneContainer>.Instance || ownerCamera != camera || activeScene != SceneManager.GetActiveScene().handle || aircraftScene != aircraft.gameObject.scene.handle))
		{
			Close();
		}
		else if (playerRequested)
		{
			playerRequested = false;
			OpenPlayerCover(camera);
		}
		else
		{
			if (PlayerActive)
			{
				return;
			}
			if (!BindingEnabled)
			{
				if (active)
				{
					Close();
				}
				return;
			}
			Keyboard current = Keyboard.current;
			if (current != null && current.f10Key.wasPressedThisFrame)
			{
				if (Active)
				{
					Close();
				}
				else
				{
					Open(camera);
				}
			}
			if (Active)
			{
				try
				{
					HideScene();
					SetBadgeOrdering();
				}
				catch
				{
					Close();
				}
			}
		}
	}

	private void OpenPlayerCover(Camera camera)
	{
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		Canvas canvas = ((!nativeFlightUi || !nativeFlightUi.HUD) ? null : nativeFlightUi.HUD.GetComponentInParent<Canvas>()?.rootCanvas);
		if ((bool)canvas && canvas.renderMode != RenderMode.WorldSpace)
		{
			playerCover = new GameObject("Instrument flight backdrop", typeof(RectTransform), typeof(Canvas));
			Canvas component = playerCover.GetComponent<Canvas>();
			component.renderMode = canvas.renderMode;
			component.worldCamera = canvas.worldCamera;
			component.planeDistance = canvas.planeDistance;
			component.targetDisplay = canvas.targetDisplay;
			component.sortingLayerID = canvas.sortingLayerID;
			component.sortingOrder = canvas.sortingOrder - 1;
			playerCover.layer = canvas.gameObject.layer;
			RectTransform rectTransform = InstrumentUi.Rect(playerCover.transform, "Covered outside view", Vector2.zero, Vector2.zero);
			rectTransform.gameObject.layer = canvas.gameObject.layer;
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			Image image = rectTransform.gameObject.AddComponent<Image>();
			image.color = new Color32(25, 31, 38, byte.MaxValue);
			image.raycastTarget = false;
			aircraft = Singleton<PlaneContainer>.Instance;
			ownerCamera = camera;
			activeScene = SceneManager.GetActiveScene().handle;
			aircraftScene = aircraft.gameObject.scene.handle;
		}
	}

	private bool Open(Camera camera)
	{
		try
		{
			return Create(camera);
		}
		catch
		{
			Close();
			return false;
		}
	}

	private bool Create(Camera camera)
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
		aircraft = Singleton<PlaneContainer>.Instance;
		ownerCamera = camera;
		activeScene = SceneManager.GetActiveScene().handle;
		aircraftScene = aircraft.gameObject.scene.handle;
		badgeRoot = new GameObject("Instrument test visible status", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
		badge = badgeRoot.GetComponent<Canvas>();
		badge.renderMode = RenderMode.ScreenSpaceOverlay;
		badge.targetDisplay = camera.targetDisplay;
		CanvasScaler component = badgeRoot.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component.referenceResolution = new Vector2(1280f, 720f);
		component.matchWidthOrHeight = 1f;
		artwork = new InstrumentArtwork();
		Image image = artwork.Image(badgeRoot.transform, "Instrument test badge", "status_neutral_blank", new Vector2Int(960, 160), new Vector2(420f, 70f), new Vector4(172f, 24f, 24f, 24f));
		image.pixelsPerUnitMultiplier = 2.2857144f;
		RectTransform rectTransform = image.rectTransform;
		Vector2 anchorMin = (image.rectTransform.anchorMax = new Vector2(0.5f, 0.55f));
		rectTransform.anchorMin = anchorMin;
		InstrumentUi.Text(image.transform, tMP_FontAsset, "Test mode marker", new Vector2(-174f, -35f), new Vector2(64f, 44f), 19f, "TEST").color = Color.white;
		InstrumentUi.Text(image.transform, tMP_FontAsset, "Test mode instruction", new Vector2(34f, -35f), new Vector2(320f, 56f), 19f, "<b>Outside view hidden</b>\nF10 restores the scene").color = Color.white;
		active = true;
		HideScene();
		SetBadgeOrdering();
		return true;
	}

	private void HideScene()
	{
		Renderer[] array = Resources.FindObjectsOfTypeAll<Renderer>();
		foreach (Renderer renderer in array)
		{
			if ((bool)renderer && renderer.gameObject.scene.IsValid() && renderer.gameObject.activeInHierarchy && renderer.enabled && !renderer.GetComponentInParent<Canvas>())
			{
				if (!renderers.ContainsKey(renderer))
				{
					renderers.Add(renderer, renderer.enabled);
				}
				renderer.enabled = false;
			}
		}
		Camera[] array2 = Resources.FindObjectsOfTypeAll<Camera>();
		foreach (Camera camera in array2)
		{
			if (!camera || !camera.gameObject.scene.IsValid() || !camera.isActiveAndEnabled || camera.targetDisplay != ownerCamera.targetDisplay || (bool)camera.targetTexture)
			{
				continue;
			}
			CommandBuffer commandBuffer = null;
			MonoBehaviour[] components = camera.GetComponents<MonoBehaviour>();
			foreach (MonoBehaviour monoBehaviour in components)
			{
				if (!monoBehaviour)
				{
					continue;
				}
				bool flag = monoBehaviour is CloudMaster || monoBehaviour is Fog || monoBehaviour is HighlightRenderer || monoBehaviour is LowCloudFogPass || monoBehaviour is LowCloudDeckPass;
				if (monoBehaviour is HighlightRenderer)
				{
					commandBuffer = (CommandBuffer)AccessTools.Field(typeof(HighlightRenderer), "commandBuffer").GetValue(monoBehaviour);
				}
				if (!monoBehaviour.enabled)
				{
					continue;
				}
				if (!flag && AccessTools.Method(monoBehaviour.GetType(), "OnRenderImage") != null)
				{
					throw new InvalidOperationException("Unsupported camera image effect");
				}
				if (flag)
				{
					if (!effects.ContainsKey(monoBehaviour))
					{
						effects.Add(monoBehaviour, monoBehaviour.enabled);
					}
					monoBehaviour.enabled = false;
				}
			}
			foreach (CameraEvent value in Enum.GetValues(typeof(CameraEvent)))
			{
				CommandBuffer[] commandBuffers = camera.GetCommandBuffers(value);
				foreach (CommandBuffer commandBuffer2 in commandBuffers)
				{
					if (!SameBuffer(commandBuffer2, commandBuffer))
					{
						throw new InvalidOperationException("Unsupported camera command buffer");
					}
					camera.RemoveCommandBuffer(value, commandBuffer2);
					buffers.Add(new RemovedBuffer
					{
						Camera = camera,
						Event = value,
						Buffer = commandBuffer
					});
				}
			}
			if (!(camera != ownerCamera) || camera.clearFlags == CameraClearFlags.Skybox || camera.clearFlags == CameraClearFlags.Color || cameras.ContainsKey(camera))
			{
				if (!cameras.ContainsKey(camera))
				{
					cameras.Add(camera, new CameraState
					{
						Flags = camera.clearFlags,
						Background = camera.backgroundColor
					});
				}
				camera.clearFlags = CameraClearFlags.Color;
				camera.backgroundColor = Color.black;
			}
		}
	}

	private void SetBadgeOrdering()
	{
		SortingLayer[] layers = SortingLayer.layers;
		SortingLayer sortingLayer = layers[0];
		SortingLayer[] array = layers;
		for (int i = 0; i < array.Length; i++)
		{
			SortingLayer sortingLayer2 = array[i];
			if (sortingLayer2.value > sortingLayer.value)
			{
				sortingLayer = sortingLayer2;
			}
		}
		badge.sortingLayerID = sortingLayer.id;
		badge.sortingOrder = 32767;
	}

	public void Close()
	{
		playerRequested = false;
		if ((bool)playerCover)
		{
			playerCover.SetActive(value: false);
			UnityEngine.Object.Destroy(playerCover);
			playerCover = null;
		}
		active = false;
		foreach (KeyValuePair<Renderer, bool> renderer in renderers)
		{
			if ((bool)renderer.Key)
			{
				renderer.Key.enabled = renderer.Value;
			}
		}
		renderers.Clear();
		foreach (KeyValuePair<Camera, CameraState> camera in cameras)
		{
			if ((bool)camera.Key)
			{
				camera.Key.clearFlags = camera.Value.Flags;
				camera.Key.backgroundColor = camera.Value.Background;
			}
		}
		cameras.Clear();
		foreach (KeyValuePair<Behaviour, bool> effect in effects)
		{
			if ((bool)effect.Key)
			{
				effect.Key.enabled = effect.Value;
			}
		}
		effects.Clear();
		foreach (RemovedBuffer buffer in buffers)
		{
			if (!buffer.Camera || !(BufferPointer(buffer.Buffer) != IntPtr.Zero))
			{
				continue;
			}
			bool flag = false;
			CommandBuffer[] commandBuffers = buffer.Camera.GetCommandBuffers(buffer.Event);
			foreach (CommandBuffer a in commandBuffers)
			{
				flag |= SameBuffer(a, buffer.Buffer);
			}
			if (!flag)
			{
				try
				{
					buffer.Camera.AddCommandBuffer(buffer.Event, buffer.Buffer);
				}
				catch (Exception)
				{
				}
			}
		}
		buffers.Clear();
		if ((bool)badgeRoot)
		{
			badgeRoot.SetActive(value: false);
			UnityEngine.Object.Destroy(badgeRoot);
		}
		artwork?.Dispose();
		artwork = null;
		badgeRoot = null;
		badge = null;
		aircraft = null;
		ownerCamera = null;
	}

	public void Dispose()
	{
		Close();
		SceneManager.activeSceneChanged -= SceneChanged;
		SceneManager.sceneUnloaded -= SceneUnloaded;
	}
}
