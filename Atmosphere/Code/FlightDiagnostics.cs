using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class FlightDiagnostics : IDisposable
{
	private const int HistoryLimit = 24;

	internal const Key Shortcut = Key.F5;

	private static readonly Color TextColor = new Color32(231, 241, 249, byte.MaxValue);

	private readonly Plugin plugin;

	private readonly Queue<string> history = new Queue<string>();

	private GameObject root;

	private TMP_Text readout;

	private TMP_Text events;

	private TMP_Text feedback;

	private Button retry;

	private bool open;

	private float nextUpdate;

	private float feedbackUntil;

	private string lastState;

	private string lastUnityMessage;

	private string snapshot = "";

	internal bool Visible
	{
		get
		{
			if ((bool)root)
			{
				return root.activeInHierarchy;
			}
			return false;
		}
	}

	internal FlightDiagnostics(Plugin plugin)
	{
		this.plugin = plugin;
		Application.logMessageReceived += OnUnityLog;
	}

	internal void Tick()
	{
		bool inFlight = Plugin.InFlight;
		bool flag = inFlight && Plugin.WeatherMenuContextAllowed && !plugin.Menu.IsOpen;
		if (flag)
		{
			Keyboard current = Keyboard.current;
			if (current != null && current[Key.F5].wasPressedThisFrame)
			{
				open = !open;
				nextUpdate = 0f;
			}
		}
		if (!inFlight)
		{
			open = false;
		}
		bool flag2 = open & flag;
		if (flag2 && !root)
		{
			Create();
		}
		if ((bool)root && root.activeSelf != flag2)
		{
			root.SetActive(flag2);
		}
		if (!(Time.unscaledTime < nextUpdate))
		{
			nextUpdate = Time.unscaledTime + 0.25f;
			UpdateStatus(flag2 && (bool)root);
		}
	}

	private void UpdateStatus(bool visible)
	{
		ArrivalGuidance guidance = plugin.guidance;
		ChartApproach chartApproach = guidance.MapApproach(preferPreview: false);
		ArrivalPlanning diagnosticPlan = guidance.DiagnosticPlan;
		string text = ((chartApproach.End == null) ? "No approach selected" : (chartApproach.End.Name + " / " + chartApproach.End.Runway));
		string text2 = (plugin.UseApproachV2.Value ? "V2" : "Original");
		string text3 = diagnosticPlan?.RoutePlanner ?? (chartApproach.Active ? guidance.ActivePlanner : null);
		string text4 = chartApproach.Phase ?? "Idle";
		string text5 = diagnosticPlan?.Status.ToString() ?? (chartApproach.Active ? "Captured" : "Idle");
		string terrainDiagnostic = guidance.TerrainDiagnostic;
		string alternateDiagnostic = guidance.AlternateDiagnostic;
		string text6;
		if (chartApproach.HasPath)
		{
			text6 = ((chartApproach.First >= chartApproach.Path.Count) ? "Runway aim" : (chartApproach.First + 1 + "/" + chartApproach.Path.Count));
		}
		else
		{
			text6 = "None";
		}
		WeatherKind targetKind = plugin.Model.TargetKind;
		string text7 = text + " | " + (text3 ?? text2) + " | " + text4 + " | " + targetKind;
		if (text5 != text4)
		{
			text7 = text7 + " | " + text5;
		}
		if (text6 != "None")
		{
			text7 = text7 + " | Gate " + text6;
		}
		if (terrainDiagnostic != "")
		{
			text7 = text7 + " | " + terrainDiagnostic;
		}
		if (alternateDiagnostic != "")
		{
			text7 = text7 + " | " + alternateDiagnostic;
		}
		if (lastState != text7)
		{
			lastState = text7;
			Record(text7);
		}
		if (!visible)
		{
			return;
		}
		string text8 = "";
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if ((bool)instance && chartApproach.HasPath)
		{
			Vector3 bearingTarget = chartApproach.BearingTarget;
			Vector3 position = instance.transform.position;
			ArrivalJoin arrivalJoin = diagnosticPlan?.Join ?? default(ArrivalJoin);
			GpsFix fix;
			if (arrivalJoin.Path != null)
			{
				float num = arrivalJoin.SteeringBearing(position);
				text8 = "\n" + ArrivalRouteInfo.EntryReadout(arrivalJoin, position) + "   Course " + (FlightTelemetry.Finite(num) ? HudProjection.RoundedHeading(num).ToString("000") : "n/a");
			}
			else if (FlightGps.TryMeasure(position, bearingTarget, waypoint: false, out fix))
			{
				text8 = "\n" + fix.Distance.ToString("0") + " u to gate" + (fix.BearingValid ? ("   Bearing " + HudProjection.RoundedHeading(fix.Bearing).ToString("000")) : "");
			}
			text8 = text8 + "\nGate XYZ  " + bearingTarget.ToString("F1") + "    Plane " + position.ToString("F1");
		}
		string text9;
		if (plugin.InstrumentApproaches.Value)
		{
			text9 = "Instruments only";
		}
		else
		{
			text9 = (plugin.ClearWeatherBoxes.Value ? "Clear weather boxes" : "Fog boxes");
		}
		bool available = NavigationSurface.Available;
		snapshot = "Atmosphere 0.26.1   |   " + text + "\nPlanner " + text2 + ((text3 == null || text3 == text2) ? "" : (" / " + text3)) + "   |   " + text5 + "\n" + text4 + "   |   Checkpoint " + text6 + text8 + "\nTerrain " + (available ? "online" : "unavailable") + "   |   World " + NavigationSurface.Revision + "   |   Coverage revision " + NavigationSurface.CoverageRevision + "\n" + text9 + "   |   " + FlightHud.WeatherName(plugin.Model.CurrentKind) + "   |   Fog " + plugin.Visuals.LowVisibility.ToString("0.00") + "\nClock " + plugin.Clock.Display + "   |   Daylight " + plugin.Clock.Daylight.ToString("P0") + ((alternateDiagnostic != "") ? ("\n" + alternateDiagnostic) : "") + ((terrainDiagnostic != "") ? ("\n" + terrainDiagnostic) : "");
		readout.text = snapshot;
		events.text = ((history.Count == 0) ? "No recent events" : string.Join("\n", history.Reverse().Take(4)));
		retry.interactable = diagnosticPlan?.CanRetry ?? false;
		if (Time.unscaledTime >= feedbackUntil)
		{
			feedback.text = Key.F5.ToString() + " closes";
		}
	}

	private void Record(string message)
	{
		if (history.Count == 24)
		{
			history.Dequeue();
		}
		history.Enqueue(Time.unscaledTime.ToString("0.0") + "s  " + message);
	}

	private void OnUnityLog(string message, string stack, LogType type)
	{
		if (type != LogType.Log && !string.IsNullOrEmpty(message) && !(message == lastUnityMessage))
		{
			lastUnityMessage = message;
			string text = message.Split('\n')[0].Trim();
			if (text.Length != 0)
			{
				Record(type.ToString() + "  " + ((text.Length > 220) ? (text.Substring(0, 220) + "…") : text));
			}
		}
	}

	private void Create()
	{
		root = new GameObject("Atmosphere developer console", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		Canvas component = root.GetComponent<Canvas>();
		component.renderMode = RenderMode.ScreenSpaceOverlay;
		component.sortingOrder = 7;
		CanvasScaler component2 = root.GetComponent<CanvasScaler>();
		component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component2.referenceResolution = new Vector2(1280f, 720f);
		component2.matchWidthOrHeight = 1f;
		RectTransform rectTransform = InstrumentUi.Face(root.transform, "Developer panel", new Vector2(14f, -112f), new Vector2(448f, 342f));
		Vector2 vector = (rectTransform.pivot = new Vector2(0f, 1f));
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		rectTransform.GetComponent<InstrumentFace>().Fill = new Color32(28, 41, 54, 247);
		Label(rectTransform, "Title", -17f, 24f, 17f, "Atmosphere Developer").fontStyle = FontStyles.Bold;
		readout = Label(rectTransform, "Flight and approach status", -108f, 147f, 14f, "");
		Label(rectTransform, "Events heading", -192f, 20f, 15f, "Recent events").fontStyle = FontStyles.Bold;
		events = Label(rectTransform, "Recent events", -246f, 80f, 13f, "");
		feedback = Label(rectTransform, "Developer shortcut", -300f, 25f, 12f, "");
		AddButton(rectTransform, "Copy report", -143f, -325f, Copy);
		retry = AddButton(rectTransform, "Retry survey", -24f, -325f, () =>
		{
			ArrivalPlanning diagnosticPlan = plugin.guidance.DiagnosticPlan;
			if (diagnosticPlan != null && diagnosticPlan.CanRetry)
			{
				diagnosticPlan.Retry();
				Record("Manual resurvey: " + diagnosticPlan.End.Name + " / " + diagnosticPlan.End.Runway);
				nextUpdate = 0f;
			}
		});
		AddButton(rectTransform, "Clear history", 95f, -325f, () =>
		{
			history.Clear();
			lastUnityMessage = null;
			nextUpdate = 0f;
		});
		AddButton(rectTransform, "×", 200f, -17f, Close, 28f);
	}

	private TMP_Text Label(RectTransform panel, string name, float y, float height, float fontSize, string caption)
	{
		TMP_Text tMP_Text = InstrumentUi.Text(panel, plugin.Hud.Font ?? TMP_Settings.defaultFontAsset, name, new Vector2(0f, y), new Vector2(418f, height), fontSize, caption);
		tMP_Text.alignment = TextAlignmentOptions.TopLeft;
		tMP_Text.textWrappingMode = TextWrappingModes.Normal;
		tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
		tMP_Text.color = TextColor;
		tMP_Text.richText = false;
		return tMP_Text;
	}

	private InstrumentButton AddButton(RectTransform panel, string label, float x, float y, UnityAction action, float width = 108f)
	{
		InstrumentButton instrumentButton = InstrumentButton.Create(InstrumentUi.Rect(panel, label, new Vector2(x, y), new Vector2(width, 24f)));
		instrumentButton.navigation = new Navigation
		{
			mode = Navigation.Mode.None
		};
		InstrumentUi.Text(instrumentButton.targetGraphic.transform, plugin.Hud.Font ?? TMP_Settings.defaultFontAsset, label + " text", new Vector2(0f, -12f), new Vector2(width, 22f), 13f, label);
		instrumentButton.onClick.AddListener(action);
		return instrumentButton;
	}

	private void Copy()
	{
		GUIUtility.systemCopyBuffer = BuildReport();
		feedback.text = "Report copied";
		feedbackUntil = Time.unscaledTime + 2f;
	}

	private string BuildReport()
	{
		UpdateStatus(visible: true);
		StringBuilder stringBuilder = new StringBuilder(snapshot).AppendLine();
		if (plugin.Model.Automatic)
		{
			stringBuilder.AppendLine(WeatherReadout.Schedule(plugin.Model));
		}
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if ((bool)instance)
		{
			stringBuilder.AppendLine("Aircraft XYZ " + instance.transform.position.ToString("F1") + "   |   " + (instance.IsGrounded() ? "Grounded" : "Airborne"));
			FlightReadings flightReadings = FlightTelemetry.Sample(instance, plugin.Model);
			if (flightReadings.MotionValid)
			{
				float heightUnitsPerWorldUnit = NativeHudLayout.HeightUnitsPerWorldUnit;
				stringBuilder.Append("Ground ").Append(flightReadings.GroundSpeed.ToString("0.0")).Append(" kt");
				if (flightReadings.AirspeedValid)
				{
					stringBuilder.Append("   |   Air ").Append(flightReadings.Airspeed.ToString("0.0")).Append(" kt");
				}
				if (FlightTelemetry.Finite(heightUnitsPerWorldUnit))
				{
					stringBuilder.Append("   |   ALT ").Append((flightReadings.Altitude * heightUnitsPerWorldUnit).ToString("0.0")).Append("   |   VS ")
						.Append((flightReadings.VerticalSpeed * heightUnitsPerWorldUnit).ToString("0.0"))
						.Append(" u/s");
				}
				stringBuilder.AppendLine();
			}
		}
		ChartApproach chartApproach = plugin.guidance.MapApproach(preferPreview: false);
		if (chartApproach.End != null)
		{
			stringBuilder.AppendLine().AppendLine("Selected landing site XYZ " + chartApproach.End.Threshold.ToString("F1"));
			if (chartApproach.HasPath)
			{
				for (int i = 0; i < chartApproach.Path.Count; i++)
				{
					string text = ((i == chartApproach.First) ? " (next)" : "");
					ArrivalGate arrivalGate = chartApproach.Path[i];
					stringBuilder.AppendLine("Checkpoint " + (i + 1) + text + "   XYZ " + arrivalGate.Point.ToString("F1") + "   |   Opening " + arrivalGate.Width.ToString("0") + " x " + arrivalGate.Height.ToString("0") + " u");
				}
			}
		}
		stringBuilder.AppendLine().AppendLine("Recent events");
		foreach (string item in history)
		{
			stringBuilder.AppendLine(item);
		}
		return stringBuilder.ToString();
	}

	internal void Close()
	{
		open = false;
		if ((bool)root)
		{
			root.SetActive(value: false);
		}
	}

	public void Dispose()
	{
		Application.logMessageReceived -= OnUnityLog;
		if ((bool)root)
		{
			UnityEngine.Object.Destroy(root);
		}
	}
}
