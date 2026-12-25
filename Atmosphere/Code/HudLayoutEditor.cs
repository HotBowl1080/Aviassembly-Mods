using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class HudLayoutEditor : IDisposable
{
	private sealed class View
	{
		public string Id;

		public string Name;

		public Rect Bounds;

		public Vector2 AppliedOffset;

		public bool Available;

		public bool Visible;

		public bool CanMove;

		public bool CanHide;

		public HudLayoutHandle Handle;

		public RectTransform Row;

		public InstrumentButton Pick;

		public InstrumentButton Toggle;

		public TMP_Text PickText;

		public TMP_Text ToggleText;

		public VisibilityEye Eye;
	}

	private struct SnapAxis
	{
		private float distance;

		public float Shift;

		public float Line;

		public bool Matched;

		public SnapAxis(float tolerance)
		{
			distance = tolerance;
			Shift = (Line = 0f);
			Matched = false;
		}

		public void Match(float anchor, float target)
		{
			float num = target - anchor;
			if (!(Mathf.Abs(num) >= distance))
			{
				distance = Mathf.Abs(num);
				Shift = num;
				Line = target;
				Matched = true;
			}
		}

		public void Align(float min, float max, float otherMin, float otherMax, float gap)
		{
			Match(min, otherMin);
			Match(max, otherMax);
			Match((min + max) * 0.5f, (otherMin + otherMax) * 0.5f);
			Match(min, otherMax + gap);
			Match(max, otherMin - gap);
		}
	}

	private enum PresetForm
	{
		Browse,
		Name,
		ConfirmDelete
	}

	private const float Margin = 12f;

	private const float ToolbarHeight = 80f;

	private const float RowHeight = 36f;

	private static readonly Color32 Selected = new Color32(byte.MaxValue, 202, 108, byte.MaxValue);

	private static readonly Color32 Movable = new Color32(130, 213, byte.MaxValue, 220);

	private static readonly Color32 Fixed = new Color32(211, 221, 229, 156);

	private readonly RectTransform root;

	private readonly RectTransform handles;

	private readonly RectTransform nativeHandles;

	private readonly RectTransform modHandles;

	private readonly RectTransform raisedHandles;

	private readonly RectTransform toolbar;

	private readonly RectTransform shelf;

	private readonly RectTransform xGuide;

	private readonly RectTransform yGuide;

	private readonly Canvas canvas;

	private readonly TMP_FontAsset font;

	private readonly HudLayout layout;

	private readonly Action<bool> finish;

	private readonly Dictionary<string, View> all = new Dictionary<string, View>();

	private readonly List<View> items = new List<View>();

	private readonly List<View> shelfItems = new List<View>();

	private readonly List<InstrumentButton> toolbarButtons = new List<InstrumentButton>();

	private readonly List<Selectable> navigation = new List<Selectable>();

	private readonly TMP_Text status;

	private readonly TMP_Text shelfPage;

	private readonly TMP_Text equipmentLabel;

	private readonly TMP_Text moveLabel;

	private readonly TMP_Text compassStyle;

	private readonly InstrumentButton previousPage;

	private readonly InstrumentButton nextPage;

	private readonly InstrumentButton equipmentFilter;

	private readonly GameObject previousSelection;

	private string selection;

	private string dragging;

	private Vector2 dragOrigin;

	private Vector2 dragOffset;

	private Rect dragBounds;

	private int page;

	private bool toolbarAtTop = true;

	private bool shelfOpen;

	private bool showAllEquipment;

	private bool finished;

	private const int PresetsPerPage = 4;

	private readonly InstrumentButton[] presetRows = new InstrumentButton[6];

	private readonly TMP_Text[] presetLabels = new TMP_Text[6];

	private readonly string[] presetNames = new string[6];

	private RectTransform presetShelf;

	private RectTransform presetList;

	private RectTransform presetDialog;

	private InstrumentButton newPreset;

	private InstrumentButton updatePreset;

	private InstrumentButton deletePreset;

	private InstrumentButton previousPresets;

	private InstrumentButton nextPresets;

	private InstrumentButton backPreset;

	private InstrumentButton createPreset;

	private InstrumentButton confirmDelete;

	private TMP_Text presetPrompt;

	private TMP_Text presetPageLabel;

	private TMP_InputField presetName;

	private PresetForm presetForm;

	private string formMessage;

	private int presetPage;

	internal bool EditingText
	{
		get
		{
			if (presetShelf.gameObject.activeSelf)
			{
				return presetForm == PresetForm.Name;
			}
			return false;
		}
	}

	internal HudLayoutEditor(RectTransform owner, TMP_FontAsset font, HudLayout layout, Action<bool> finish)
	{
		HudLayoutEditor hudLayoutEditor = this;
		this.font = font;
		this.layout = layout;
		this.finish = finish;
		EventSystem current = EventSystem.current;
		previousSelection = (current ? current.currentSelectedGameObject : null);
		canvas = owner.GetComponentInParent<Canvas>()?.rootCanvas;
		root = Layer(owner, "HUD layout editor");
		root.gameObject.AddComponent<Image>().color = Color.clear;
		handles = Layer(root, "HUD move handles");
		xGuide = Guide("Vertical snap guide");
		yGuide = Guide("Horizontal snap guide");
		nativeHandles = Layer(handles, "Native instrument handles");
		modHandles = Layer(handles, "Mod reading handles");
		raisedHandles = Layer(handles, "Selected element handle");
		toolbar = InstrumentUi.Face(root, "Layout toolbar", Vector2.zero, new Vector2(620f, 80f));
		toolbar.GetComponent<InstrumentFace>().raycastTarget = true;
		status = InstrumentUi.Text(toolbar, font, "Layout status", new Vector2(0f, -19f), new Vector2(594f, 26f), 18f);
		status.enableAutoSizing = true;
		status.fontSizeMin = 13f;
		status.fontSizeMax = 18f;
		AddToolbarButton("Elements", "Elements", ToggleShelf);
		AddToolbarButton("Presets", "Presets", TogglePresets);
		moveLabel = AddToolbarButton("Move toolbar", "Move to bottom", () =>
		{
			hudLayoutEditor.toolbarAtTop = !hudLayoutEditor.toolbarAtTop;
			hudLayoutEditor.Tick();
		});
		compassStyle = AddToolbarButton("Compass style", "Wide compass", () =>
		{
			layout.ToggleCompassStyle();
			hudLayoutEditor.ClearSelection();
			hudLayoutEditor.Tick();
		});
		AddToolbarButton("Reset layout", "Reset", () =>
		{
			layout.Reset();
			hudLayoutEditor.ClosePresetForm();
			hudLayoutEditor.ClearSelection();
			hudLayoutEditor.dragging = null;
		});
		AddToolbarButton("Cancel layout", "Cancel", () =>
		{
			hudLayoutEditor.Complete(save: false);
		}, new Color32(229, 171, 168, byte.MaxValue));
		AddToolbarButton("Save layout", "Save", () =>
		{
			hudLayoutEditor.Complete(save: true);
		}, new Color32(167, 210, 176, byte.MaxValue));
		shelf = InstrumentUi.Face(root, "Layout elements shelf", Vector2.zero, new Vector2(620f, 300f));
		shelf.GetComponent<InstrumentFace>().raycastTarget = true;
		shelfPage = InstrumentUi.Text(shelf, font, "Elements page", new Vector2(0f, -19f), new Vector2(255f, 26f), 18f, "HUD elements");
		shelfPage.enableAutoSizing = true;
		shelfPage.fontSizeMin = 12f;
		shelfPage.fontSizeMax = 18f;
		previousPage = Button(shelf, "Previous elements", "‹", () =>
		{
			hudLayoutEditor.page = Mathf.Max(0, hudLayoutEditor.page - 1);
		}, out var text);
		nextPage = Button(shelf, "Next elements", "›", () =>
		{
			hudLayoutEditor.page++;
		}, out text);
		equipmentFilter = Button(shelf, "Equipment filter", "Show all", () =>
		{
			hudLayoutEditor.showAllEquipment = !hudLayoutEditor.showAllEquipment;
			hudLayoutEditor.page = 0;
		}, out equipmentLabel);
		shelf.gameObject.SetActive(value: false);
		CreatePresetShelf();
		Tick();
	}

	internal void Tick()
	{
		if (!root || finished)
		{
			return;
		}
		items.Clear();
		foreach (HudLayout.Widget item in layout.Items)
		{
			if (!all.TryGetValue(item.Id, out var value))
			{
				value = CreateView(item.Id);
				all.Add(item.Id, value);
			}
			value.Name = item.Name;
			value.Bounds = item.Bounds;
			value.AppliedOffset = item.AppliedOffset;
			value.Available = item.Available;
			value.Visible = item.Visible;
			value.CanMove = item.CanMove;
			value.CanHide = item.CanHide;
			items.Add(value);
		}
		foreach (View value2 in all.Values)
		{
			UpdateView(value2, items.Contains(value2));
		}
		navigation.Clear();
		foreach (InstrumentButton toolbarButton in toolbarButtons)
		{
			navigation.Add(toolbarButton);
		}
		UpdateToolbar();
		if (shelfOpen)
		{
			UpdateShelf();
		}
		if (presetShelf.gameObject.activeSelf)
		{
			UpdatePresets();
		}
		ConnectNavigation();
	}

	private View CreateView(string id)
	{
		View view = new View
		{
			Id = id
		};
		RectTransform rectTransform = InstrumentUi.Rect(DefaultLayer(id), "Move " + id, Vector2.zero, Vector2.one);
		view.Handle = rectTransform.gameObject.AddComponent<HudLayoutHandle>();
		view.Handle.Initialize(this, id);
		view.Row = InstrumentUi.Rect(shelf, "Element " + id, Vector2.zero, Vector2.one);
		view.Pick = Button(view.Row, "Select " + id, "", () =>
		{
			Select(id, raise: true);
		}, out view.PickText);
		view.Toggle = Button(view.Row, "Toggle " + id, "", () =>
		{
			Select(id, raise: true);
			layout.Toggle(id);
		}, out view.ToggleText);
		RectTransform rectTransform2 = InstrumentUi.Rect(view.Toggle.targetGraphic.rectTransform, "Visibility eye", Vector2.zero, new Vector2(23f, 19f));
		Vector2 anchorMin = (rectTransform2.anchorMax = Vector2.one * 0.5f);
		rectTransform2.anchorMin = anchorMin;
		view.Eye = rectTransform2.gameObject.AddComponent<VisibilityEye>();
		view.Eye.raycastTarget = false;
		return view;
	}

	private void UpdateView(View view, bool present)
	{
		HudLayoutHandle handle = view.Handle;
		bool flag = present && view.Available && view.Visible && view.Bounds.width > 0f && view.Bounds.height > 0f;
		if (handle.gameObject.activeSelf != flag)
		{
			handle.gameObject.SetActive(flag);
		}
		if (!present)
		{
			view.Row.gameObject.SetActive(value: false);
		}
		if (flag)
		{
			Camera cam = (((bool)canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null);
			RectTransformUtility.ScreenPointToLocalPointInRectangle(handles, view.Bounds.min, cam, out var localPoint);
			RectTransformUtility.ScreenPointToLocalPointInRectangle(handles, view.Bounds.max, cam, out var localPoint2);
			Vector2 point = (localPoint + localPoint2) * 0.5f;
			Vector2 size = Vector2.Max(Vector2.one * 22f, localPoint2 - localPoint + Vector2.one * 6f);
			Place(handle.rectTransform, new Vector2(0.5f, 0.5f), point, size);
			Color32 color;
			if (selection == view.Id)
			{
				color = Selected;
			}
			else
			{
				color = (view.CanMove ? Movable : Fixed);
			}
			handle.color = color;
		}
	}

	private void UpdateToolbar()
	{
		float num = Mathf.Max(238f, Mathf.Min(744f, root.rect.width - 24f));
		Vector2 anchor = new Vector2(0.5f, toolbarAtTop ? 1 : 0);
		float num2 = 52f;
		Place(toolbar, anchor, new Vector2(0f, toolbarAtTop ? (0f - num2) : num2), new Vector2(num, 80f));
		Vector2 anchor2 = new Vector2(0.5f, 1f);
		status.rectTransform.sizeDelta = new Vector2(num - 22f, 26f);
		moveLabel.text = (toolbarAtTop ? "Move to bottom" : "Move to top");
		compassStyle.text = (layout.WideCompass ? "Wide compass" : "Stock compass");
		float num3 = (num - 18f) / ((float)toolbarButtons.Count + 0.45f);
		float num4 = (18f - num) * 0.5f;
		for (int i = 0; i < toolbarButtons.Count; i++)
		{
			InstrumentButton instrumentButton = toolbarButtons[i];
			float num5 = ((i == 2) ? (num3 * 1.45f) : num3);
			Place((RectTransform)instrumentButton.transform, anchor2, new Vector2(num4 + num5 * 0.5f, -51f), new Vector2(num5 - 5f, 33f));
			num4 += num5;
		}
		string text = "Edit HUD   •   Drag a highlighted element";
		if (selection != null && all.TryGetValue(selection, out var value))
		{
			string text2;
			if (value.Available)
			{
				if (value.Visible)
				{
					text2 = (value.CanMove ? "Drag to snap   ·   Shift for free placement" : "Fixed position");
				}
				else
				{
					text2 = "Hidden";
				}
			}
			else
			{
				text2 = (value.Visible ? "Shown when available" : "Hidden when available");
			}
			text = value.Name + "   •   " + text2;
		}
		if (presetShelf.gameObject.activeSelf)
		{
			text = (string.IsNullOrEmpty(layout.SelectedPreset) ? "Layout preview   ·   Save to apply" : (layout.SelectedPreset + (layout.PresetModified ? "   ·   Edited" : "   ·   Save to apply")));
		}
		status.richText = false;
		if (status.text != text)
		{
			status.text = text;
		}
	}

	private void UpdateShelf()
	{
		float num = Mathf.Max(81f, root.rect.height - 80f - 36f);
		float num2 = Mathf.Max(212f, Mathf.Min(620f, root.rect.width - 24f));
		int num3 = Mathf.Clamp(Mathf.FloorToInt(num2 / 175f), 1, 3);
		int num4 = Mathf.Max(1, Mathf.Min(10, Mathf.FloorToInt((num - 42f) / 36f)));
		int num5 = num3 * num4;
		int num6 = 0;
		foreach (View item in items)
		{
			if (item.Available)
			{
				num6++;
			}
		}
		bool flag = num6 > 0 && num6 < items.Count;
		bool flag2 = showAllEquipment || !flag;
		shelfItems.Clear();
		foreach (View item2 in items)
		{
			if (item2.Available | flag2)
			{
				shelfItems.Add(item2);
			}
			else if (item2.Row.gameObject.activeSelf)
			{
				item2.Row.gameObject.SetActive(value: false);
			}
		}
		int num7 = Mathf.Max(1, Mathf.CeilToInt((float)shelfItems.Count / (float)num5));
		page = Mathf.Clamp(page, 0, num7 - 1);
		int num8 = Mathf.Min(shelfItems.Count - page * num5, num5);
		float num9 = 42f + (float)Mathf.Max(1, Mathf.CeilToInt((float)num8 / (float)num3)) * 36f;
		Vector2 anchor = new Vector2(0.5f, 1f);
		Vector2 anchor2 = new Vector2(0.5f, toolbarAtTop ? 1 : 0);
		float num10 = 104f + num9 * 0.5f;
		Place(shelf, anchor2, new Vector2(0f, toolbarAtTop ? (0f - num10) : num10), new Vector2(num2, num9));
		float num11 = (flag ? Mathf.Min(135f, num2 * 0.32f) : 0f);
		float num12 = num2 - num11 - 24f;
		float num13 = (0f - num11) * 0.5f;
		Place((RectTransform)previousPage.transform, anchor, new Vector2((0f - num2) * 0.5f + 30f, -19f), new Vector2(38f, 27f));
		Place((RectTransform)nextPage.transform, anchor, new Vector2(num13 + num12 * 0.5f - 18f, -19f), new Vector2(38f, 27f));
		equipmentFilter.gameObject.SetActive(flag);
		if (flag)
		{
			Place((RectTransform)equipmentFilter.transform, anchor, new Vector2(num2 * 0.5f - num11 * 0.5f - 7f, -19f), new Vector2(num11, 27f));
			equipmentLabel.text = (showAllEquipment ? "Available only" : ("Show all " + items.Count));
			navigation.Add(equipmentFilter);
		}
		previousPage.gameObject.SetActive(num7 > 1);
		nextPage.gameObject.SetActive(num7 > 1);
		previousPage.interactable = page > 0;
		nextPage.interactable = page + 1 < num7;
		shelfPage.text = ((num7 > 1) ? ("HUD elements   " + (page + 1) + "/" + num7) : "HUD elements");
		Place(shelfPage.rectTransform, anchor, new Vector2(num13, -19f), new Vector2(num12 - (float)((num7 > 1) ? 84 : 0), 26f));
		if (previousPage.isActiveAndEnabled && previousPage.IsInteractable())
		{
			navigation.Add(previousPage);
		}
		if (nextPage.isActiveAndEnabled && nextPage.IsInteractable())
		{
			navigation.Add(nextPage);
		}
		int num14 = shelfItems.FindIndex((View view2) => view2.Id == "native.flaps");
		float num15 = (num2 - 16f) / (float)num3;
		for (int num16 = 0; num16 < shelfItems.Count; num16++)
		{
			int index;
			if (num14 < 0)
			{
				index = num16;
			}
			else if (num16 != 0)
			{
				index = ((num16 <= num14) ? (num16 - 1) : num16);
			}
			else
			{
				index = num14;
			}
			int num17 = num16 - page * num5;
			View view = shelfItems[index];
			bool flag3 = num17 >= 0 && num17 < num8;
			view.Row.gameObject.SetActive(flag3);
			if (flag3)
			{
				float x = (0f - num2) * 0.5f + 8f + ((float)(num17 % num3) + 0.5f) * num15;
				float y = -42f - ((float)(num17 / num3) + 0.5f) * 36f;
				Place(view.Row, anchor, new Vector2(x, y), new Vector2(num15 - 5f, 32f));
				float num18 = 42f;
				float x2 = view.Row.sizeDelta.x;
				Place((RectTransform)view.Pick.transform, Vector2.one * 0.5f, new Vector2((0f - num18) * 0.5f, 0f), new Vector2(x2 - num18 - 3f, 31f));
				Place((RectTransform)view.Toggle.transform, Vector2.one * 0.5f, new Vector2((x2 - num18) * 0.5f, 0f), new Vector2(num18, 31f));
				TMP_Text pickText = view.PickText;
				string name = view.Name;
				string text;
				if (view.Available)
				{
					text = (view.Visible ? "" : "\n<size=72%>Hidden</size>");
				}
				else
				{
					text = "\n<size=72%>Unavailable</size>";
				}
				pickText.text = name + text;
				view.ToggleText.text = (view.CanHide ? "" : "Fixed");
				view.Eye.enabled = view.CanHide;
				view.Eye.SetVisible(view.Visible);
				view.Toggle.interactable = view.CanHide;
				if (view.CanHide)
				{
					((InstrumentFace)view.Toggle.targetGraphic).SetToggle(view.Visible);
				}
				navigation.Add(view.Pick);
				if (view.CanHide)
				{
					navigation.Add(view.Toggle);
				}
				InstrumentFace instrumentFace = (InstrumentFace)view.Pick.targetGraphic;
				Color? color = ((selection == view.Id) ? new Color?(Selected) : ((Color?)null));
				if (instrumentFace.Fill != color)
				{
					instrumentFace.Fill = color;
					instrumentFace.SetVerticesDirty();
				}
			}
		}
	}

	private void ConnectNavigation()
	{
		for (int i = 0; i < navigation.Count; i++)
		{
			Selectable selectable = navigation[(i + navigation.Count - 1) % navigation.Count];
			Selectable selectable2 = navigation[(i + 1) % navigation.Count];
			navigation[i].navigation = new Navigation
			{
				mode = Navigation.Mode.Explicit,
				selectOnLeft = selectable,
				selectOnUp = selectable,
				selectOnRight = selectable2,
				selectOnDown = selectable2
			};
		}
		EventSystem current = EventSystem.current;
		if ((bool)current)
		{
			GameObject currentSelectedGameObject = current.currentSelectedGameObject;
			if (!currentSelectedGameObject || !currentSelectedGameObject.activeInHierarchy || !currentSelectedGameObject.transform.IsChildOf(root))
			{
				current.SetSelectedGameObject(toolbarButtons[0].gameObject);
			}
		}
	}

	private void ToggleShelf()
	{
		HidePresets();
		shelfOpen = !shelfOpen;
		if (shelfOpen)
		{
			page = 0;
			showAllEquipment = false;
		}
		shelf.gameObject.SetActive(shelfOpen);
		if (shelfOpen)
		{
			Tick();
		}
	}

	internal bool ConsumeBack()
	{
		if (presetShelf.gameObject.activeSelf && presetForm != PresetForm.Browse)
		{
			ClosePresetForm();
			if ((bool)EventSystem.current)
			{
				EventSystem.current.SetSelectedGameObject(toolbarButtons[1].gameObject);
			}
			return true;
		}
		if (presetShelf.gameObject.activeSelf)
		{
			HidePresets();
			return true;
		}
		if (shelfOpen)
		{
			ToggleShelf();
			return true;
		}
		return false;
	}

	private RectTransform DefaultLayer(string id)
	{
		if (!id.StartsWith("native.", StringComparison.Ordinal))
		{
			return modHandles;
		}
		return nativeHandles;
	}

	private void ClearSelection()
	{
		if (selection != null && all.TryGetValue(selection, out var value))
		{
			value.Handle.transform.SetParent(DefaultLayer(selection), worldPositionStays: false);
		}
		selection = null;
	}

	internal void Select(string id, bool raise = false)
	{
		if (all.TryGetValue(id, out var value))
		{
			if (selection != id)
			{
				ClearSelection();
			}
			selection = id;
			if (raise)
			{
				value.Handle.transform.SetParent(raisedHandles, worldPositionStays: false);
			}
			value.Handle.transform.SetAsLastSibling();
		}
	}

	internal void BeginDrag(string id, Vector2 point)
	{
		Select(id);
		if (all.TryGetValue(id, out var value) && value.CanMove)
		{
			dragging = id;
			dragOrigin = point;
			dragBounds = value.Bounds;
			dragOffset = Normalize(value.AppliedOffset);
		}
	}

	internal void Drag(string id, Vector2 point)
	{
		if (finished || dragging != id)
		{
			return;
		}
		Rect rect = dragBounds;
		rect.position += point - dragOrigin;
		Rect safeArea = Screen.safeArea;
		float scaleFactor = canvas.scaleFactor;
		float num = Mathf.Max(4f, 8f * scaleFactor);
		SnapAxis snap = new SnapAxis(6f * scaleFactor);
		SnapAxis snap2 = new SnapAxis(6f * scaleFactor);
		Keyboard current = Keyboard.current;
		if (current == null || !current.shiftKey.isPressed)
		{
			snap.Match(rect.xMin, safeArea.xMin + num);
			snap.Match(rect.xMax, safeArea.xMax - num);
			snap.Match(rect.center.x, safeArea.center.x);
			snap2.Match(rect.yMin, safeArea.yMin + num);
			snap2.Match(rect.yMax, safeArea.yMax - num);
			snap2.Match(rect.center.y, safeArea.center.y);
			foreach (View item in items)
			{
				if (!(id == item.Id) && item.Available && item.Visible && item.Handle.isActiveAndEnabled && !Follows(item.Id, id))
				{
					Rect bounds = item.Bounds;
					float num2 = 48f * scaleFactor;
					if (rect.yMin <= bounds.yMax + num2 && rect.yMax >= bounds.yMin - num2)
					{
						snap.Align(rect.xMin, rect.xMax, bounds.xMin, bounds.xMax, num);
					}
					if (rect.xMin <= bounds.xMax + num2 && rect.xMax >= bounds.xMin - num2)
					{
						snap2.Align(rect.yMin, rect.yMax, bounds.yMin, bounds.yMax, num);
					}
				}
			}
		}
		rect.position += new Vector2(snap.Shift, snap2.Shift);
		Vector2 vector = new Vector2(Contain(rect.xMin, rect.width, safeArea.xMin, safeArea.xMax), Contain(rect.yMin, rect.height, safeArea.yMin, safeArea.yMax));
		DrawGuide(xGuide, snap, Mathf.Approximately(rect.xMin, vector.x), vertical: true);
		DrawGuide(yGuide, snap2, Mathf.Approximately(rect.yMin, vector.y), vertical: false);
		layout.Move(id, dragOffset + Normalize(vector - dragBounds.min));
	}

	private static bool Follows(string candidate, string moving)
	{
		if ((!(moving == "native.speed") || (!(candidate == "mod.air") && !(candidate == "mod.attitude"))) && (!(moving == "native.altitude") || (!(candidate == "mod.altitude") && !(candidate == "mod.vs"))))
		{
			if (moving == "native.compass")
			{
				switch (candidate)
				{
				case "mod.navigation":
				case "mod.weather":
				case "mod.advisory":
					goto IL_00a0;
				}
			}
			if (moving == "native.flaps")
			{
				return candidate == "mod.attitude";
			}
			return false;
		}
		goto IL_00a0;
		IL_00a0:
		return true;
	}

	private static float Contain(float position, float size, float min, float max)
	{
		if (!(size > max - min))
		{
			return Mathf.Clamp(position, min, max - size);
		}
		return (min + max - size) * 0.5f;
	}

	private RectTransform Guide(string name)
	{
		RectTransform rectTransform = InstrumentUi.Rect(handles, name, Vector2.zero, Vector2.one);
		Image image = rectTransform.gameObject.AddComponent<Image>();
		image.color = new Color32(byte.MaxValue, 205, 116, 160);
		image.raycastTarget = false;
		rectTransform.gameObject.SetActive(value: false);
		return rectTransform;
	}

	private void DrawGuide(RectTransform guide, SnapAxis snap, bool inside, bool vertical)
	{
		bool flag = snap.Matched & inside;
		if (guide.gameObject.activeSelf != flag)
		{
			guide.gameObject.SetActive(flag);
		}
		if (guide.gameObject.activeSelf)
		{
			Camera cam = ((canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera);
			RectTransformUtility.ScreenPointToLocalPointInRectangle(handles, new Vector2(snap.Line, snap.Line), cam, out var localPoint);
			Place(guide, Vector2.one * 0.5f, vertical ? new Vector2(localPoint.x, 0f) : new Vector2(0f, localPoint.y), vertical ? new Vector2(1f, handles.rect.height) : new Vector2(handles.rect.width, 1f));
		}
	}

	internal void EndDrag(string id)
	{
		if (!(dragging != id))
		{
			dragging = null;
			xGuide.gameObject.SetActive(value: false);
			yGuide.gameObject.SetActive(value: false);
		}
	}

	private static Vector2 Normalize(Vector2 point)
	{
		return new Vector2(point.x / (float)Mathf.Max(1, Screen.width), point.y / (float)Mathf.Max(1, Screen.height));
	}

	private void Complete(bool save)
	{
		if (finished)
		{
			return;
		}
		if (save && EditingText)
		{
			CreateNamedPreset();
			if (EditingText)
			{
				return;
			}
		}
		finished = true;
		finish(save);
	}

	private TMP_Text AddToolbarButton(string name, string caption, Action click, Color? fill = null)
	{
		InstrumentButton instrumentButton = Button(toolbar, name, caption, click, out var text);
		toolbarButtons.Add(instrumentButton);
		if (fill.HasValue)
		{
			((InstrumentFace)instrumentButton.targetGraphic).Fill = fill;
		}
		return text;
	}

	private InstrumentButton Button(RectTransform parent, string name, string caption, Action click, out TMP_Text text)
	{
		InstrumentButton instrumentButton = InstrumentButton.Create(InstrumentUi.Rect(parent, name, Vector2.zero, new Vector2(110f, 32f)));
		instrumentButton.onClick.AddListener(() =>
		{
			click();
		});
		text = InstrumentUi.Text(instrumentButton.targetGraphic.rectTransform, font, name + " label", Vector2.zero, Vector2.one, 17f, caption);
		RectTransform rectTransform = text.rectTransform;
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		rectTransform.offsetMin = new Vector2(4f, 1f);
		rectTransform.offsetMax = new Vector2(-4f, -1f);
		text.enableAutoSizing = true;
		text.fontSizeMin = 11f;
		text.fontSizeMax = 17f;
		return instrumentButton;
	}

	private static RectTransform Layer(Transform parent, string name)
	{
		RectTransform rectTransform = InstrumentUi.Rect(parent, name, Vector2.zero, Vector2.zero);
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		return rectTransform;
	}

	private static void Place(RectTransform rect, Vector2 anchor, Vector2 point, Vector2 size)
	{
		Vector2 anchorMin = (rect.anchorMax = anchor);
		rect.anchorMin = anchorMin;
		rect.anchoredPosition = point;
		rect.sizeDelta = size;
	}

	public void Dispose()
	{
		finished = true;
		if ((bool)root)
		{
			EventSystem current = EventSystem.current;
			if ((bool)current && (bool)current.currentSelectedGameObject && current.currentSelectedGameObject.transform.IsChildOf(root))
			{
				current.SetSelectedGameObject(previousSelection);
			}
			root.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(root.gameObject);
		}
	}

	private void CreatePresetShelf()
	{
		presetShelf = InstrumentUi.Face(root, "Layout presets shelf", Vector2.zero, new Vector2(438f, 115f));
		presetShelf.gameObject.SetActive(value: false);
		presetShelf.GetComponent<InstrumentFace>().raycastTarget = true;
		presetList = Layer(presetShelf, "Preset list");
		presetDialog = Layer(presetShelf, "Preset form");
		for (int i = 0; i < presetRows.Length; i++)
		{
			int slot = i;
			presetRows[i] = Button(presetList, "Load preset slot", "", () =>
			{
				ChoosePreset(presetNames[slot]);
			}, out presetLabels[i]);
			presetLabels[i].richText = false;
		}
		previousPresets = Button(presetList, "Previous presets", "‹", () =>
		{
			presetPage--;
		}, out var text);
		nextPresets = Button(presetList, "Next presets", "›", () =>
		{
			presetPage++;
		}, out text);
		presetPageLabel = InstrumentUi.Text(presetList, font, "Preset page", Vector2.zero, new Vector2(105f, 26f), 16f);
		newPreset = Button(presetList, "New preset", "Save as…", BeginName, out text);
		updatePreset = Button(presetList, "Update preset", "Update", UpdatePreset, out text);
		deletePreset = Button(presetList, "Delete preset", "Delete…", () =>
		{
			OpenPresetForm(PresetForm.ConfirmDelete);
		}, out text);
		presetPrompt = InstrumentUi.Text(presetDialog, font, "Preset prompt", new Vector2(0f, -22f), new Vector2(400f, 30f), 19f);
		presetPrompt.richText = false;
		presetPrompt.enableAutoSizing = true;
		presetPrompt.fontSizeMin = 13f;
		presetPrompt.fontSizeMax = 19f;
		presetName = CreateNameField();
		backPreset = Button(presetDialog, "Back to presets", "Back", ClosePresetForm, out text);
		createPreset = Button(presetDialog, "Create preset", "Create", CreateNamedPreset, out text);
		confirmDelete = Button(presetDialog, "Confirm delete preset", "Delete", DeleteNamedPreset, out text);
		ClosePresetForm();
	}

	private TMP_InputField CreateNameField()
	{
		RectTransform rectTransform = InstrumentUi.Face(presetDialog, "Preset name", new Vector2(0f, -58f), new Vector2(405f, 35f), inset: true);
		InstrumentFace component = rectTransform.GetComponent<InstrumentFace>();
		component.raycastTarget = true;
		RectTransform rectTransform2 = Layer(rectTransform, "Name viewport");
		rectTransform2.offsetMin = new Vector2(9f, 3f);
		rectTransform2.offsetMax = new Vector2(-9f, -3f);
		rectTransform2.gameObject.AddComponent<RectMask2D>();
		TMP_Text tMP_Text = InstrumentUi.Text(rectTransform2, font, "Name text", Vector2.zero, Vector2.one, 18f);
		tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
		tMP_Text.color = Color.white;
		tMP_Text.richText = false;
		RectTransform rectTransform3 = tMP_Text.rectTransform;
		rectTransform3.anchorMin = Vector2.zero;
		rectTransform3.anchorMax = Vector2.one;
		Vector2 offsetMin = (rectTransform3.offsetMax = Vector2.zero);
		rectTransform3.offsetMin = offsetMin;
		TMP_InputField input = rectTransform.gameObject.AddComponent<TMP_InputField>();
		input.targetGraphic = component;
		input.textViewport = rectTransform2;
		input.textComponent = tMP_Text;
		input.fontAsset = font;
		input.lineType = TMP_InputField.LineType.SingleLine;
		input.characterLimit = 32;
		input.richText = false;
		input.customCaretColor = true;
		input.caretColor = Color.white;
		input.onSubmit.AddListener((string _) =>
		{
			if (EditingText && !input.wasCanceled)
			{
				CreateNamedPreset();
			}
		});
		return input;
	}

	private void TogglePresets()
	{
		if (presetShelf.gameObject.activeSelf)
		{
			HidePresets();
			return;
		}
		shelfOpen = false;
		shelf.gameObject.SetActive(value: false);
		presetPage = PageOf(layout.SelectedPreset);
		ClosePresetForm();
		presetShelf.gameObject.SetActive(value: true);
		Tick();
	}

	private void HidePresets()
	{
		if ((bool)presetShelf && presetShelf.gameObject.activeSelf)
		{
			ClosePresetForm();
			presetShelf.gameObject.SetActive(value: false);
		}
	}

	private int PageOf(string name)
	{
		for (int i = 0; i < layout.CustomPresets.Count; i++)
		{
			if (string.Equals(layout.CustomPresets[i], name, StringComparison.OrdinalIgnoreCase))
			{
				return i / 4;
			}
		}
		return 0;
	}

	private void ChoosePreset(string name)
	{
		if (layout.LoadPreset(name))
		{
			ClearSelection();
			dragging = null;
			formMessage = null;
		}
	}

	private void BeginName()
	{
		OpenPresetForm(PresetForm.Name);
		presetName.SetTextWithoutNotify("");
		EventSystem.current?.SetSelectedGameObject(presetName.gameObject);
		presetName.ActivateInputField();
	}

	private void OpenPresetForm(PresetForm form)
	{
		presetForm = form;
		formMessage = null;
		bool flag = form == PresetForm.Name;
		presetList.gameObject.SetActive(value: false);
		presetDialog.gameObject.SetActive(value: true);
		presetName.gameObject.SetActive(flag);
		createPreset.gameObject.SetActive(flag);
		confirmDelete.gameObject.SetActive(!flag);
		if (!flag)
		{
			EventSystem.current?.SetSelectedGameObject(backPreset.gameObject);
		}
	}

	private void ClosePresetForm()
	{
		presetForm = PresetForm.Browse;
		if (presetName.isFocused)
		{
			presetName.DeactivateInputField();
		}
		presetDialog.gameObject.SetActive(value: false);
		presetList.gameObject.SetActive(value: true);
		formMessage = null;
	}

	private void CreateNamedPreset()
	{
		if (presetForm == PresetForm.Name)
		{
			string text = layout.SavePreset(presetName.text, replace: false);
			if (text != null)
			{
				formMessage = text;
				return;
			}
			presetPage = PageOf(layout.SelectedPreset);
			ClosePresetForm();
			EventSystem.current?.SetSelectedGameObject(newPreset.gameObject);
		}
	}

	private void UpdatePreset()
	{
		formMessage = layout.SavePreset(layout.SelectedPreset, replace: true);
	}

	private void DeleteNamedPreset()
	{
		if (presetForm == PresetForm.ConfirmDelete)
		{
			layout.DeletePreset(layout.SelectedPreset);
			ClosePresetForm();
			EventSystem.current?.SetSelectedGameObject(newPreset.gameObject);
		}
	}

	private void UpdatePresets()
	{
		float num = Mathf.Clamp(root.rect.width - 24f, 212f, 438f);
		float num2 = num - 22f;
		bool flag = !string.IsNullOrEmpty(layout.SelectedPreset) && layout.SelectedPreset != "Default" && layout.SelectedPreset != "Instrument flight";
		float num7;
		if (presetForm == PresetForm.Browse)
		{
			IReadOnlyList<string> customPresets = layout.CustomPresets;
			int num3 = Mathf.Max(1, (customPresets.Count + 4 - 1) / 4);
			presetPage = Mathf.Clamp(presetPage, 0, num3 - 1);
			int num4 = presetPage * 4;
			int num5 = Mathf.Min(4, customPresets.Count - num4);
			for (int i = 0; i < presetRows.Length; i++)
			{
				string text = i switch
				{
					1 => "Instrument flight", 
					0 => "Default", 
					_ => (i < num5 + 2) ? customPresets[num4 + i - 2] : null, 
				};
				InstrumentButton instrumentButton = presetRows[i];
				instrumentButton.gameObject.SetActive(text != null);
				if (text == null)
				{
					if (presetNames[i] != null)
					{
						instrumentButton.name = "Unused preset slot";
						presetNames[i] = null;
					}
					continue;
				}
				if (presetNames[i] != text)
				{
					presetNames[i] = text;
					instrumentButton.name = "Load preset " + text;
					presetLabels[i].text = text;
				}
				Color? color = ((text == layout.SelectedPreset) ? new Color?(Selected) : ((Color?)null));
				InstrumentFace instrumentFace = (InstrumentFace)instrumentButton.targetGraphic;
				if (instrumentFace.Fill != color)
				{
					instrumentFace.Fill = color;
					instrumentFace.SetVerticesDirty();
				}
				RowButton(instrumentButton, num2, i % 2, 2, -28 - 40 * (i / 2));
				navigation.Add(instrumentButton);
			}
			float num6 = -31 - 40 * ((num5 + 3) / 2);
			bool flag2 = num3 > 1;
			previousPresets.gameObject.SetActive(flag2);
			nextPresets.gameObject.SetActive(flag2);
			presetPageLabel.gameObject.SetActive(flag2);
			if (flag2)
			{
				Place((RectTransform)previousPresets.transform, new Vector2(0.5f, 1f), new Vector2(-62f, num6), new Vector2(40f, 28f));
				Place((RectTransform)nextPresets.transform, new Vector2(0.5f, 1f), new Vector2(62f, num6), new Vector2(40f, 28f));
				presetPageLabel.rectTransform.anchoredPosition = new Vector2(0f, num6);
				presetPageLabel.text = presetPage + 1 + " / " + num3;
				previousPresets.interactable = presetPage > 0;
				nextPresets.interactable = presetPage + 1 < num3;
				if (previousPresets.interactable)
				{
					navigation.Add(previousPresets);
				}
				if (nextPresets.interactable)
				{
					navigation.Add(nextPresets);
				}
				num6 -= 36f;
			}
			updatePreset.gameObject.SetActive(flag);
			deletePreset.gameObject.SetActive(flag);
			RowButton(newPreset, num2, 0, (!flag) ? 1 : 3, num6);
			navigation.Add(newPreset);
			if (flag)
			{
				RowButton(updatePreset, num2, 1, 3, num6);
				updatePreset.interactable = layout.PresetModified;
				if (updatePreset.interactable)
				{
					navigation.Add(updatePreset);
				}
				RowButton(deletePreset, num2, 2, 3, num6);
				navigation.Add(deletePreset);
			}
			num7 = 0f - num6 + 28f;
		}
		else
		{
			bool flag3 = presetForm == PresetForm.Name;
			presetPrompt.text = formMessage ?? (flag3 ? "Name this layout" : ("Delete “" + layout.SelectedPreset + "”?"));
			presetPrompt.rectTransform.sizeDelta = new Vector2(num2, 32f);
			num7 = (flag3 ? 130 : 89);
			if (flag3)
			{
				((RectTransform)presetName.transform).sizeDelta = new Vector2(num2, 35f);
				navigation.Add(presetName);
			}
			RowButton(backPreset, num2, 0, 2, 0f - num7 + 28f);
			InstrumentButton instrumentButton2 = (flag3 ? createPreset : confirmDelete);
			RowButton(instrumentButton2, num2, 1, 2, 0f - num7 + 28f);
			navigation.Add(backPreset);
			navigation.Add(instrumentButton2);
		}
		float num8 = 104f + num7 * 0.5f;
		Place(presetShelf, new Vector2(0.5f, toolbarAtTop ? 1 : 0), new Vector2(0f, toolbarAtTop ? (0f - num8) : num8), new Vector2(num, num7));
	}

	private static void RowButton(InstrumentButton button, float width, int index, int count, float y)
	{
		float num = width / (float)count;
		Place((RectTransform)button.transform, new Vector2(0.5f, 1f), new Vector2(((float)index - (float)(count - 1) * 0.5f) * num, y), new Vector2(num - 5f, 34f));
	}
}
