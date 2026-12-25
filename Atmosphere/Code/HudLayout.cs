using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class HudLayout : IDisposable
{
	private sealed class Entry
	{
		public string id;

		public float x;

		public float y;

		public int visibility;

		public bool stockCompass;
	}

	internal sealed class Widget
	{
		public readonly string Id;

		public readonly string Name;

		public Rect Bounds;

		public Vector2 AppliedOffset;

		public bool Available;

		public bool Visible;

		public bool CanMove = true;

		public bool CanHide = true;

		internal bool DefaultVisible;

		internal Widget(string id, string name)
		{
			Id = id;
			Name = name;
		}
	}

	internal const string Factory = "Default";

	internal const string InstrumentFlight = "Instrument flight";

	internal const string CompassId = "native.compass";

	private static readonly string[] flightReadings = new string[5] { "mod.attitude", "mod.air", "mod.altitude", "mod.vs", "mod.navigation" };

	private static readonly StringComparer nameComparer = StringComparer.OrdinalIgnoreCase;

	private Dictionary<string, string> presets = new Dictionary<string, string>(nameComparer);

	private Dictionary<string, string> draftPresets;

	private List<string> names = new List<string>();

	private string selected = "Default";

	private string draftSelected;

	private bool? modified;

	private readonly string instrumentSnapshot;

	private readonly ConfigEntry<string> config;

	private readonly NativeEditableHud native = new NativeEditableHud();

	private readonly Dictionary<string, Widget> widgets = new Dictionary<string, Widget>();

	private readonly Vector3[] corners = new Vector3[4];

	private readonly Dictionary<string, Entry> saved = new Dictionary<string, Entry>();

	private Dictionary<string, Entry> draft;

	private bool nativeActive;

	public IReadOnlyList<string> CustomPresets => names;

	public string SelectedPreset
	{
		get
		{
			if (!Editing)
			{
				return selected;
			}
			return draftSelected;
		}
	}

	public bool PresetModified
	{
		get
		{
			if (!Editing || string.IsNullOrEmpty(draftSelected))
			{
				return false;
			}
			if (!modified.HasValue)
			{
				modified = EncodeEntries(draft) != Snapshot(draftSelected);
			}
			return modified.Value;
		}
	}

	private Dictionary<string, Entry> Current => draft ?? saved;

	public List<Widget> Items { get; } = new List<Widget>();

	public bool Editing => draft != null;

	internal bool WideCompass
	{
		get
		{
			if (Current.TryGetValue("native.compass", out var value))
			{
				return !value.stockCompass;
			}
			return true;
		}
	}

	public bool PreviewGauges
	{
		get
		{
			if (Editing)
			{
				return true;
			}
			foreach (Entry value in Current.Values)
			{
				if (value.visibility > 0 && value.id.StartsWith("mod.", StringComparison.Ordinal) && value.id != "mod.weather" && value.id != "mod.advisory")
				{
					return true;
				}
			}
			return false;
		}
	}

	internal void ToggleCompassStyle()
	{
		if (Editing)
		{
			Entry entry = Edit("native.compass");
			entry.stockCompass = !entry.stockCompass;
			modified = null;
			ApplyNative();
		}
	}

	public HudLayout(ConfigEntry<string> setting)
	{
		config = setting;
		Add("mod.attitude", "Attitude");
		Add("mod.air", "Airspeed");
		Add("mod.altitude", "Exact altitude");
		Add("mod.vs", "Vertical speed");
		Add("mod.navigation", "Heading, track and GPS");
		Add("mod.weather", "Weather");
		Add("mod.advisory", "Flight advisory");
		foreach (NativeEditableHud.Target target in native.Targets)
		{
			Add(target.Id, target.Name);
		}
		Dictionary<string, Entry> dictionary = new Dictionary<string, Entry>();
		string[] array = flightReadings;
		foreach (string text in array)
		{
			dictionary.Add(text, new Entry
			{
				id = text,
				visibility = 1
			});
		}
		dictionary.Add("native.keyPrompt", new Entry
		{
			id = "native.keyPrompt",
			visibility = -1
		});
		instrumentSnapshot = EncodeEntries(dictionary);
		ReadSettings(config.Value);
	}

	private void ReadSettings(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return;
		}
		if (!value.StartsWith("v1:", StringComparison.Ordinal))
		{
			DecodeEntries(value, saved);
			selected = ((saved.Count == 0) ? "Default" : "");
			return;
		}
		string[] array = value.Substring(3).Split('~');
		if (array.Length < 2)
		{
			return;
		}
		DecodeEntries(array[0], saved);
		for (int i = 2; i < array.Length; i++)
		{
			int num = array[i].IndexOf(':');
			if (num >= 1 && TryName(array[i].Substring(0, num), out var name) && NameError(name) == null)
			{
				presets[name] = array[i].Substring(num + 1);
			}
		}
		selected = ((TryName(array[1], out var name2) && (IsBuiltIn(name2) || presets.ContainsKey(name2))) ? name2 : "");
		RefreshNames(presets);
	}

	private static string EncodeName(string name)
	{
		return Convert.ToBase64String(Encoding.UTF8.GetBytes(name));
	}

	private static bool TryName(string encoded, out string name)
	{
		try
		{
			name = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
			return true;
		}
		catch (FormatException)
		{
			name = "";
			return false;
		}
	}

	private static bool IsBuiltIn(string name)
	{
		if (!nameComparer.Equals(name, "Default"))
		{
			return nameComparer.Equals(name, "Instrument flight");
		}
		return true;
	}

	private static string NameError(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return "Enter a preset name.";
		}
		if (name.Length > 32)
		{
			return "Use up to 32 characters.";
		}
		if (IsBuiltIn(name))
		{
			return "That name belongs to a built-in preset.";
		}
		foreach (char c in name)
		{
			if (char.IsControl(c) || c == '<' || c == '>')
			{
				return "Use a name without control characters or angle brackets.";
			}
		}
		return null;
	}

	private void RefreshNames(Dictionary<string, string> bank)
	{
		names = new List<string>(bank.Keys);
		names.Sort(nameComparer);
	}

	private string EncodeEntries(Dictionary<string, Entry> entries)
	{
		List<string> list = new List<string>();
		foreach (Widget item in Items)
		{
			if (entries.TryGetValue(item.Id, out var value) && (value.x != 0f || value.y != 0f || value.visibility != 0 || value.stockCompass))
			{
				list.Add(string.Join(",", value.id, value.x.ToString("R", CultureInfo.InvariantCulture), value.y.ToString("R", CultureInfo.InvariantCulture), value.visibility.ToString(CultureInfo.InvariantCulture)) + (value.stockCompass ? ",round" : ""));
			}
		}
		return string.Join("|", list.ToArray());
	}

	private void DecodeEntries(string value, Dictionary<string, Entry> destination)
	{
		destination.Clear();
		if (string.IsNullOrEmpty(value))
		{
			return;
		}
		string[] array = value.Split('|');
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split(',');
			bool flag = array2.Length == 5 && array2[0] == "native.compass" && array2[4] == "round";
			if ((array2.Length == 4 || flag) && widgets.ContainsKey(array2[0]) && float.TryParse(array2[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && float.TryParse(array2[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var result2) && int.TryParse(array2[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result3) && FlightTelemetry.Finite(result) && FlightTelemetry.Finite(result2))
			{
				destination[array2[0]] = new Entry
				{
					id = array2[0],
					x = Mathf.Clamp(result, -1f, 1f),
					y = Mathf.Clamp(result2, -1f, 1f),
					visibility = Mathf.Clamp(result3, -1, 1),
					stockCompass = flag
				};
			}
		}
	}

	private void Add(string id, string name)
	{
		Widget widget = new Widget(id, name);
		widgets.Add(id, widget);
		Items.Add(widget);
	}

	public void Begin()
	{
		if (!Editing)
		{
			draft = new Dictionary<string, Entry>();
			DecodeEntries(EncodeEntries(saved), draft);
			draftPresets = new Dictionary<string, string>(presets, nameComparer);
			draftSelected = selected;
			modified = null;
			ApplyNative();
		}
	}

	public void Finish(bool save)
	{
		if (!Editing)
		{
			return;
		}
		if (save)
		{
			string text = EncodeEntries(draft);
			string value = text;
			if (draftPresets.Count != 0 || draftSelected == "Instrument flight" || (draftSelected == "Default" && text.Length != 0))
			{
				List<string> list = new List<string>
				{
					text,
					EncodeName(draftSelected)
				};
				foreach (string name in names)
				{
					list.Add(EncodeName(name) + ":" + draftPresets[name]);
				}
				value = "v1:" + string.Join("~", list.ToArray());
			}
			config.Value = value;
			DecodeEntries(text, saved);
			presets = draftPresets;
			selected = draftSelected;
		}
		draft = null;
		draftPresets = null;
		draftSelected = null;
		RefreshNames(presets);
		ApplyNative();
	}

	private string Snapshot(string name)
	{
		if (nameComparer.Equals(name, "Default"))
		{
			return "";
		}
		if (nameComparer.Equals(name, "Instrument flight"))
		{
			return instrumentSnapshot;
		}
		if (name == null || !(draftPresets ?? presets).TryGetValue(name, out var value))
		{
			return null;
		}
		return value;
	}

	public bool LoadPreset(string name)
	{
		if (!Editing || name == null)
		{
			return false;
		}
		string text = Snapshot(name);
		if (text == null)
		{
			return false;
		}
		DecodeEntries(text, draft);
		modified = false;
		ref string reference = ref draftSelected;
		string text2;
		if (nameComparer.Equals(name, "Default"))
		{
			text2 = "Default";
		}
		else
		{
			text2 = (nameComparer.Equals(name, "Instrument flight") ? "Instrument flight" : names.Find((string n) => nameComparer.Equals(n, name)));
		}
		reference = text2;
		ApplyNative();
		return true;
	}

	public string SavePreset(string name, bool replace)
	{
		if (!Editing)
		{
			return "Open Customize UI first.";
		}
		name = name?.Trim();
		string text = NameError(name);
		if (text != null)
		{
			return text;
		}
		bool flag = draftPresets.ContainsKey(name);
		if (flag && !replace)
		{
			return "That name is already in use.";
		}
		if (!flag & replace)
		{
			return "Select a saved preset to update.";
		}
		if (flag)
		{
			name = names.Find((string n) => nameComparer.Equals(n, name));
		}
		draftPresets[name] = EncodeEntries(draft);
		draftSelected = name;
		modified = false;
		RefreshNames(draftPresets);
		return null;
	}

	public bool DeletePreset(string name)
	{
		if (!Editing || string.IsNullOrEmpty(name) || IsBuiltIn(name) || !draftPresets.Remove(name))
		{
			return false;
		}
		if (nameComparer.Equals(draftSelected, name))
		{
			draftSelected = "";
		}
		RefreshNames(draftPresets);
		return true;
	}

	public void Reset()
	{
		LoadPreset("Default");
	}

	public void PrepareHangarPreview()
	{
		if (!Editing)
		{
			return;
		}
		ReleaseNative();
		Plugin instance = Plugin.Instance;
		bool flag = (object)instance != null && instance.ShowFlightInstruments?.Value == true;
		foreach (Widget item in Items)
		{
			item.Available = false;
			item.Bounds = default;
			item.DefaultVisible = (item.Id.StartsWith("native.", StringComparison.Ordinal) || item.Id == "mod.weather" || item.Id == "mod.advisory") | flag;
			item.Visible = Visible(item.Id, item.DefaultVisible);
		}
	}

	private Entry Edit(string id)
	{
		if (!draft.TryGetValue(id, out var value))
		{
			Dictionary<string, Entry> dictionary = draft;
			Entry entry = new Entry
			{
				id = id
			};
			value = entry;
			dictionary[id] = entry;
		}
		return value;
	}

	public Vector2 Offset(string id)
	{
		if (!Current.TryGetValue(id, out var value))
		{
			return Vector2.zero;
		}
		return new Vector2(value.x, value.y);
	}

	public bool Visible(string id, bool fallback)
	{
		if (!Current.TryGetValue(id, out var value) || value.visibility == 0)
		{
			return fallback;
		}
		return value.visibility > 0;
	}

	public void Move(string id, Vector2 offset)
	{
		if (Editing && widgets.TryGetValue(id, out var value) && value.CanMove && FlightTelemetry.Finite(offset.x) && FlightTelemetry.Finite(offset.y))
		{
			Entry entry = Edit(id);
			modified = null;
			entry.x = Mathf.Clamp(offset.x, -1f, 1f);
			entry.y = Mathf.Clamp(offset.y, -1f, 1f);
		}
	}

	public void Toggle(string id)
	{
		if (Editing && widgets.TryGetValue(id, out var value) && value.CanHide)
		{
			bool flag = !Visible(id, value.DefaultVisible);
			modified = null;
			Edit(id).visibility = (flag ? 1 : (-1));
			value.Visible = flag;
		}
	}

	public void ApplyNative()
	{
		bool flag = Editing;
		if (!flag)
		{
			foreach (KeyValuePair<string, Entry> item in Current)
			{
				if (item.Key.StartsWith("native.", StringComparison.Ordinal))
				{
					flag = true;
					break;
				}
			}
		}
		if (!flag && !WideCompass)
		{
			if (nativeActive)
			{
				ReleaseNative();
			}
			return;
		}
		if (Plugin.WeatherContextAllowed)
		{
			if (Singleton<InputManager>.Instance?.currentInputBlocker != null)
			{
				Plugin instance = Plugin.Instance;
				if ((object)instance == null || instance.Menu?.IsOpen != true)
				{
					goto IL_00c2;
				}
			}
			nativeActive = true;
			native.Refresh(flag);
			{
				foreach (NativeEditableHud.Target target in native.Targets)
				{
					if (target.Id == "native.compass" && WideCompass)
					{
						target.Set(Vector2.zero, hidden: true);
						continue;
					}
					Widget widget = widgets[target.Id];
					widget.Visible = Visible(target.Id, fallback: true);
					widget.DefaultVisible = true;
					target.Set(Offset(target.Id), !widget.Visible);
					if (Editing)
					{
						widget.Bounds = target.ScreenBounds;
						widget.AppliedOffset = target.AppliedOffset;
						widget.Available = widget.Bounds.width > 0f && widget.Bounds.height > 0f;
						widget.CanHide = target.CanHide;
						widget.CanMove = target.CanMove;
					}
				}
				return;
			}
		}
		goto IL_00c2;
		IL_00c2:
		ReleaseNative();
	}

	public void ReleaseNative()
	{
		if (nativeActive)
		{
			native.Dispose();
		}
		nativeActive = false;
	}

	public void ApplyMod(string id, RectTransform rect, bool available, bool defaultVisible)
	{
		Widget widget = widgets[id];
		widget.DefaultVisible = defaultVisible;
		widget.Visible = Visible(id, defaultVisible);
		widget.Available = available && (bool)rect;
		if (!rect)
		{
			return;
		}
		bool flag = available && widget.Visible;
		if (rect.gameObject.activeSelf != flag)
		{
			rect.gameObject.SetActive(flag);
		}
		if (!available)
		{
			return;
		}
		Vector2 vector = Offset(id);
		if (!Editing && !nativeActive && vector == Vector2.zero)
		{
			return;
		}
		Canvas rootCanvas = rect.GetComponentInParent<Canvas>(includeInactive: true).rootCanvas;
		Camera cam = ((rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : rootCanvas.worldCamera);
		rect.GetWorldCorners(corners);
		Vector2 vector2 = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
		Vector2 vector3 = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
		Rect bounds = Rect.MinMaxRect(Mathf.Min(vector2.x, vector3.x), Mathf.Min(vector2.y, vector3.y), Mathf.Max(vector2.x, vector3.x), Mathf.Max(vector2.y, vector3.y));
		Vector2 vector4 = Vector2.Scale(vector, new Vector2(Screen.width, Screen.height));
		Rect safeArea = Screen.safeArea;
		vector4.x = ClampOffset(vector4.x, bounds.xMin, bounds.xMax, safeArea.xMin, safeArea.xMax);
		vector4.y = ClampOffset(vector4.y, bounds.yMin, bounds.yMax, safeArea.yMin, safeArea.yMax);
		widget.AppliedOffset = Vector2.zero;
		if (vector4.sqrMagnitude > 0.001f)
		{
			RectTransform rect2 = rect.parent as RectTransform;
			Vector2 vector5 = RectTransformUtility.WorldToScreenPoint(cam, rect.position);
			if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect2, vector5, cam, out var localPoint) && RectTransformUtility.ScreenPointToLocalPointInRectangle(rect2, vector5 + vector4, cam, out var localPoint2))
			{
				rect.anchoredPosition += localPoint2 - localPoint;
				bounds.position += vector4;
				widget.AppliedOffset = vector4;
			}
		}
		widget.Bounds = bounds;
	}

	private static float ClampOffset(float value, float lo, float hi, float safeLo, float safeHi)
	{
		if (!(hi - lo <= safeHi - safeLo))
		{
			return (safeLo + safeHi - lo - hi) * 0.5f;
		}
		return Mathf.Clamp(value, safeLo - lo, safeHi - hi);
	}

	public void Dispose()
	{
		draft = null;
		native.Dispose();
	}
}
