using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachGpsPanel : MaskableGraphic
{
	internal static readonly Vector2 Size = new Vector2(312f, 232f);

	private static readonly Color32 Edge = new Color32(74, 101, 119, 247);

	private static readonly Color32 Panel = new Color32(20, 34, 45, 247);

	private static readonly Color32 Chart = new Color32(13, 24, 34, byte.MaxValue);

	private static readonly Color32 Grid = new Color32(68, 96, 117, 85);

	private static readonly Color32 Course = new Color32(91, 225, 252, byte.MaxValue);

	private static readonly Color32 Upcoming = new Color32(112, 163, 190, byte.MaxValue);

	private static readonly Color32 Runway = new Color32(227, 238, 242, byte.MaxValue);

	private static readonly Color32 Amber = new Color32(248, 200, 113, byte.MaxValue);

	private TMP_Text destination;

	private TMP_Text status;

	private ChartApproach chart;

	private Vector2 aircraft;

	private Vector2 entry;

	private float heading;

	private float nextStatus;

	private bool paused;

	internal static ApproachGpsPanel Create(RectTransform parent, TMP_FontAsset font)
	{
		RectTransform rectTransform = InstrumentUi.Rect(parent, "Approach GPS", Vector2.zero, Size);
		ApproachGpsPanel approachGpsPanel = rectTransform.gameObject.AddComponent<ApproachGpsPanel>();
		approachGpsPanel.raycastTarget = false;
		approachGpsPanel.destination = Label(rectTransform, font, "GPS destination", new Vector2(-15f, -18f), new Vector2(258f, 24f), 19, TextAlignmentOptions.Left);
		approachGpsPanel.destination.fontStyle = FontStyles.Bold;
		Label(rectTransform, font, "GPS north", new Vector2(134f, -18f), new Vector2(24f, 23f), 16, TextAlignmentOptions.Center).text = "N";
		approachGpsPanel.status = Label(rectTransform, font, "GPS status", new Vector2(0f, 17f - Size.y), new Vector2(284f, 22f), 17, TextAlignmentOptions.Center);
		rectTransform.gameObject.SetActive(value: false);
		return approachGpsPanel;
	}

	private static TMP_Text Label(RectTransform parent, TMP_FontAsset font, string name, Vector2 point, Vector2 size, int fontSize, TextAlignmentOptions alignment)
	{
		TMP_Text tMP_Text = InstrumentUi.Text(parent, font, name, point, size, fontSize);
		tMP_Text.color = Runway;
		tMP_Text.alignment = alignment;
		tMP_Text.richText = false;
		tMP_Text.enableAutoSizing = true;
		tMP_Text.fontSizeMin = 12f;
		tMP_Text.fontSizeMax = fontSize;
		tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
		return tMP_Text;
	}

	internal void Show(ChartApproach next, Vector3 from, Vector3 position, float azimuth, bool suspended)
	{
		Vector2 vector = Flat(position);
		Vector2 vector2 = Flat(from);
		float num = (FlightTelemetry.Finite(azimuth) ? (Mathf.Round(azimuth * 4f) * 0.25f) : 0f);
		int num2;
		int num3;
		if (chart.End == next.End && chart.Path == next.Path && chart.First == next.First && chart.Active == next.Active && chart.Climb == next.Climb)
		{
			num2 = ((paused != suspended) ? 1 : 0);
			if (num2 == 0 && chart.Connector == next.Connector && !(aircraft != vector) && !(entry != vector2))
			{
				num3 = ((heading != num) ? 1 : 0);
				goto IL_00e2;
			}
		}
		else
		{
			num2 = 1;
		}
		num3 = 1;
		goto IL_00e2;
		IL_00e2:
		bool flag = (byte)num3 != 0;
		bool num4 = num2 != 0 || chart.Phase != next.Phase || Time.unscaledTime >= nextStatus;
		chart = next;
		aircraft = vector;
		entry = vector2;
		heading = num;
		paused = suspended;
		if (flag)
		{
			SetVerticesDirty();
		}
		if (!num4)
		{
			return;
		}
		nextStatus = Time.unscaledTime + 0.15f;
		string text = (next.Climb ? "Go around" : (next.End.Name + "  ·  " + next.End.Runway));
		if (destination.text != text)
		{
			destination.text = text;
		}
		string text2 = next.Phase;
		if (next.HasPath && !suspended)
		{
			string text3;
			if (next.First < next.Path.Count)
			{
				text3 = "Checkpoint " + (next.First + 1) + "/" + next.Path.Count;
			}
			else if (next.Climb)
			{
				text3 = "Climb end";
			}
			else
			{
				text3 = (next.End.IsRunway ? "Runway aim" : "Landing site");
			}
			float distance = next.DistanceFrom(position);
			text2 = text3 + "  ·  " + new GpsFix(waypoint: false, 0f, distance).RangeText;
		}
		if (status.text != text2)
		{
			status.text = text2;
		}
		status.color = (suspended ? Amber : Runway);
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Rect rect = rectTransform.rect;
		InstrumentFace.Round(mesh, rect, 10f, Edge);
		InstrumentFace.Round(mesh, Inset(rect, 1.25f), 9f, Panel);
		Rect field = new Rect(rect.xMin + 10f, rect.yMin + 32f, rect.width - 20f, rect.height - 68f);
		InstrumentFace.Round(mesh, field, 5f, Chart);
		for (int i = 1; i < 4; i++)
		{
			float x = field.xMin + field.width * (float)i / 4f;
			WeatherSymbol.Stroke(mesh, new Vector2(x, field.yMin), new Vector2(x, field.yMax), 1f, Grid);
		}
		for (int j = 1; j < 3; j++)
		{
			float y = field.yMin + field.height * (float)j / 3f;
			WeatherSymbol.Stroke(mesh, new Vector2(field.xMin, y), new Vector2(field.xMax, y), 1f, Grid);
		}
		if (chart.End == null)
		{
			return;
		}
		Vector2 low = aircraft;
		Vector2 high = aircraft;
		Vector2 vector = (chart.HasPath ? Flat(chart.Finish) : Flat(chart.End.Threshold));
		Vector2 point = (chart.HasPath ? Flat(chart.BearingTarget) : vector);
		bool flag = chart.HasPath && chart.First + 1 < chart.Path.Count;
		Vector2 point2 = (flag ? Flat(chart.Path[chart.First + 1].Point) : vector);
		bool flag2 = chart.End.IsRunway && !chart.Climb;
		Vector2 point3 = Flat(chart.End.Threshold);
		Vector2 point4 = Flat(chart.End.Threshold + chart.End.Forward * chart.End.Size.y);
		if (chart.HasPath)
		{
			Include(entry);
			Include(point);
			Include(point2);
		}
		if (flag2)
		{
			Include(point3);
			Include(point4);
		}
		List<Vector3> connector = chart.Connector;
		int num = chart.ConnectorStart(new Vector3(aircraft.x, 0f, aircraft.y));
		if (connector != null)
		{
			for (int k = num; k < connector.Count; k++)
			{
				Include(Flat(connector[k]));
			}
		}
		Rect rect2 = Inset(field, 14f);
		Vector2 vector2 = Vector2.Max(high - low, new Vector2(480f, 480f));
		float scale = Mathf.Min(rect2.width / vector2.x, rect2.height / vector2.y);
		Vector2 middle = (low + high) * 0.5f;
		if (flag2)
		{
			Vector2 vector3 = Project(point3);
			Vector2 vector4 = Project(point4);
			float num2 = Mathf.Clamp(chart.End.Size.x * scale, 2.5f, 6f);
			Stroke(vector3, vector4, num2 + 3f, Grid);
			Stroke(vector3, vector4, num2, Runway);
			Vector2 normalized = (vector4 - vector3).normalized;
			for (int l = 0; l < 3; l++)
			{
				Vector2 vector5 = vector3 - normalized * (5 + 6 * l);
				Stroke(vector5, vector5 - normalized * 3f, 1.3f, Upcoming);
			}
		}
		if (chart.HasPath)
		{
			if (!chart.Active)
			{
				Vector2 vector6 = Project(aircraft);
				if (connector != null)
				{
					for (int m = num; m < connector.Count; m++)
					{
						Vector2 vector7 = Project(Flat(connector[m]));
						Stroke(vector6, vector7, 1.5f, Amber);
						vector6 = vector7;
					}
				}
				else
				{
					Stroke(vector6, Project(point), 1.5f, Amber);
				}
			}
			Vector2 vector8 = Project(point);
			Vector2 vector9 = Project(point2);
			Stroke(vector8, vector9, 1.8f, Upcoming);
			Stroke(Project(entry), vector8, paused ? 1.7f : 3.2f, paused ? Upcoming : Course);
			if (flag)
			{
				FlightCompass.Diamond(mesh, vector9, 4.6f, Upcoming);
				FlightCompass.Diamond(mesh, vector9, 2.2f, Chart);
			}
			if (chart.First < chart.Path.Count)
			{
				FlightCompass.Diamond(mesh, vector8, 7f, Chart);
				FlightCompass.Diamond(mesh, vector8, 5.4f, paused ? Amber : Course);
			}
		}
		DrawAircraft(mesh, Project(aircraft), heading);
		void Include(Vector2 rhs)
		{
			low = Vector2.Min(low, rhs);
			high = Vector2.Max(high, rhs);
		}
		Vector2 Project(Vector2 vector10)
		{
			return field.center + (vector10 - middle) * scale;
		}
		void Stroke(Vector2 from, Vector2 to, float width, Color32 ink)
		{
			if (MapApproachOverlay.Clip(field, ref from, ref to) && (to - from).sqrMagnitude > 0.04f)
			{
				WeatherSymbol.Stroke(mesh, from, to, width, ink);
			}
		}
	}

	private static Vector2 Flat(Vector3 p)
	{
		return new Vector2(p.x, p.z);
	}

	private static Rect Inset(Rect rect, float margin)
	{
		return Rect.MinMaxRect(rect.xMin + margin, rect.yMin + margin, rect.xMax - margin, rect.yMax - margin);
	}

	private static void DrawAircraft(VertexHelper mesh, Vector2 point, float azimuth)
	{
		float f = azimuth * (MathF.PI / 180f);
		Vector2 ahead = new Vector2(Mathf.Sin(f), Mathf.Cos(f));
		Vector2 side = new Vector2(ahead.y, 0f - ahead.x);
		Marker(1.32f, Chart);
		Marker(1f, Color.white);
		void Marker(float scale, Color32 fill)
		{
			int currentVertCount = mesh.currentVertCount;
			mesh.AddVert(point + ahead * 9f * scale, fill, Vector2.zero);
			mesh.AddVert(point + (side * 6f - ahead * 6f) * scale, fill, Vector2.zero);
			mesh.AddVert(point - ahead * 3f * scale, fill, Vector2.zero);
			mesh.AddVert(point + (-side * 6f - ahead * 6f) * scale, fill, Vector2.zero);
			mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
			mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
		}
	}
}
