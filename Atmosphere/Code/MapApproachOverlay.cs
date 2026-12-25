using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class MapApproachOverlay : MaskableGraphic
{
	private static readonly Color32 outline = new Color32(18, 25, 32, 220);

	private static readonly Color32 course = new Color32(82, 229, byte.MaxValue, byte.MaxValue);

	private static readonly Color32 bearing = new Color32(byte.MaxValue, 211, 116, 245);

	private Map map;

	private TMP_Text legend;

	private TMP_Text legendDetail;

	private ChartApproach approach;

	private Vector3 aircraft;

	private Vector2 previousOffset;

	private float previousZoom;

	private float nextLegendUpdate;

	private Rect previousRect;

	private Matrix4x4 previousTransform;

	internal static MapApproachOverlay Create(Map map, TMP_FontAsset font)
	{
		RectTransform rectTransform = InstrumentUi.Rect(map.topParent, "Approach chart", Vector2.zero, Vector2.zero);
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		rectTransform.SetAsFirstSibling();
		MapApproachOverlay mapApproachOverlay = rectTransform.gameObject.AddComponent<MapApproachOverlay>();
		mapApproachOverlay.map = map;
		mapApproachOverlay.raycastTarget = false;
		RectTransform rectTransform2 = InstrumentUi.Rect(rectTransform, "Approach chart legend", Vector2.zero, new Vector2(555f, 44f));
		offsetMin = (rectTransform2.anchorMax = new Vector2(0.5f, 0f));
		rectTransform2.anchorMin = offsetMin;
		rectTransform2.localScale = Vector3.one;
		Image image = rectTransform2.gameObject.AddComponent<Image>();
		image.color = outline;
		image.raycastTarget = false;
		mapApproachOverlay.legend = LegendLine(rectTransform2, font, "Approach chart key", 9f, 15, Color.white);
		mapApproachOverlay.legendDetail = LegendLine(rectTransform2, font, "Approach chart checkpoint", -10f, 13, new Color32(185, 229, 245, byte.MaxValue));
		return mapApproachOverlay;
	}

	private static TMP_Text LegendLine(RectTransform face, TMP_FontAsset font, string name, float y, int size, Color color)
	{
		TMP_Text tMP_Text = InstrumentUi.Text(face, font, name, Vector2.zero, new Vector2(541f, 20f), size);
		RectTransform rectTransform = tMP_Text.rectTransform;
		Vector2 anchorMin = (tMP_Text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform.anchorMin = anchorMin;
		tMP_Text.rectTransform.anchoredPosition = new Vector2(0f, y);
		tMP_Text.enableAutoSizing = true;
		tMP_Text.fontSizeMin = 9f;
		tMP_Text.fontSizeMax = size;
		tMP_Text.richText = false;
		tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
		tMP_Text.color = color;
		return tMP_Text;
	}

	internal void Show(ChartApproach next, Vector3 position)
	{
		Rect rect = map.mapTransform.rect;
		Matrix4x4 matrix4x = base.rectTransform.worldToLocalMatrix * map.mapTransform.localToWorldMatrix;
		int num;
		if (approach.End == next.End && approach.Path == next.Path && approach.First == next.First && approach.Active == next.Active && approach.Climb == next.Climb)
		{
			num = ((approach.AirportBearing != next.AirportBearing) ? 1 : 0);
			if (num == 0 && approach.Connector == next.Connector && !(position != aircraft) && previousZoom == map.zoom && !(previousOffset != map.offset) && !(previousRect != rect) && !(previousTransform != matrix4x))
			{
				goto IL_0152;
			}
		}
		else
		{
			num = 1;
		}
		previousZoom = map.zoom;
		previousOffset = map.offset;
		previousRect = rect;
		previousTransform = matrix4x;
		aircraft = position;
		SetVerticesDirty();
		goto IL_0152;
		IL_0152:
		if (num != 0 || approach.Phase != next.Phase || legend.text.Length == 0)
		{
			legend.text = next.End.Name + "  /  " + next.End.Runway + "  |  " + next.Phase;
			nextLegendUpdate = 0f;
		}
		if (Time.unscaledTime >= nextLegendUpdate)
		{
			nextLegendUpdate = Time.unscaledTime + 0.2f;
			string text = CheckpointReadout(next, position);
			if (legendDetail.text != text)
			{
				legendDetail.text = text;
			}
		}
		approach = next;
		RectTransform rectTransform = (RectTransform)legend.transform.parent;
		float num2 = Mathf.Clamp(rect.width - 24f, 20f, 555f);
		rectTransform.sizeDelta = new Vector2(num2, 44f);
		RectTransform rectTransform2 = legend.rectTransform;
		Vector2 sizeDelta = (legendDetail.rectTransform.sizeDelta = new Vector2(num2 - 14f, 20f));
		rectTransform2.sizeDelta = sizeDelta;
		rectTransform.position = map.mapTransform.TransformPoint(new Vector3(rect.center.x, rect.yMin + 27f, 0f));
	}

	private static string CheckpointReadout(ChartApproach chart, Vector3 aircraft)
	{
		if (!chart.HasPath && !chart.AirportBearing)
		{
			return "";
		}
		float num = chart.DistanceFrom(aircraft);
		if (!FlightTelemetry.Finite(num))
		{
			return "";
		}
		string text = Mathf.Floor(num).ToString("#,0", CultureInfo.InvariantCulture) + " u";
		if (!chart.HasPath)
		{
			return "Airport " + text + "  |  Gold: airport bearing";
		}
		if (chart.First >= chart.Path.Count)
		{
			return (chart.End.IsRunway ? "Runway aim  " : "Landing site  ") + text;
		}
		return string.Concat((chart.Active ? "Next checkpoint " : "Join checkpoint ") + (chart.First + 1) + "/" + chart.Path.Count, "  |  ", text, chart.Active ? "" : "  |  Gold: suggested join");
	}

	private Vector2 Project(Vector3 point)
	{
		Vector2 interpolator = map.GetInterpolator(point);
		return previousRect.min + Vector2.Scale(previousRect.size, interpolator);
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		if (!map || approach.End == null || map.zoom <= 0f)
		{
			return;
		}
		Rect rect = previousRect;
		rect.xMin += 8f;
		rect.xMax -= 8f;
		rect.yMin += 8f;
		rect.yMax -= 8f;
		if (rect.width <= 0f || rect.height <= 0f)
		{
			return;
		}
		if (approach.Connector != null)
		{
			float num = 0f;
			Vector2 a = Project(aircraft);
			for (int i = approach.ConnectorStart(aircraft); i < approach.Connector.Count; i++)
			{
				Vector2 vector = Project(approach.Connector[i]);
				Leg(mesh, rect, a, vector, bearing, dashed: true, num);
				num += Vector2.Distance(a, vector);
				a = vector;
			}
		}
		else if (!approach.Active && (approach.HasPath || approach.AirportBearing))
		{
			Leg(mesh, rect, Project(aircraft), Project(approach.BearingTarget), bearing, dashed: true);
		}
		if (approach.HasPath)
		{
			Vector2 vector2 = Project(approach.Finish);
			for (int j = approach.First; j < approach.Path.Count; j++)
			{
				Vector2 vector3 = Project(approach.Path[j].Point);
				Vector2 b = ((j + 1 < approach.Path.Count) ? Project(approach.Path[j + 1].Point) : vector2);
				Leg(mesh, rect, vector3, b, course, dashed: false);
				bool flag = j == approach.First;
				if (rect.Contains(vector3))
				{
					Diamond(mesh, vector3, flag ? 7 : 4, course, flag);
				}
			}
			if (rect.Contains(vector2))
			{
				Diamond(mesh, vector2, 5f, course, approach.First >= approach.Path.Count);
			}
		}
		if (approach.End.IsRunway && !approach.Climb)
		{
			Vector2 vector4 = Project(approach.End.Threshold);
			Vector2 vector5 = Project(approach.End.Threshold + approach.End.Forward * approach.End.Size.y);
			Vector2 vector6 = vector5 - vector4;
			if (!(vector6.sqrMagnitude < 4f))
			{
				Vector2 normalized = vector6.normalized;
				Vector2 vector7 = new Vector2(0f - normalized.y, normalized.x);
				float num2 = Mathf.Min(15f, vector6.magnitude);
				Leg(mesh, rect, vector4, vector5, Color.white, dashed: false);
				Leg(mesh, rect, vector4 + (normalized * 0.54f - vector7 * 0.33f) * num2, vector4 + normalized * num2, Color.white, dashed: false);
				Leg(mesh, rect, vector4 + (normalized * 0.54f + vector7 * 0.33f) * num2, vector4 + normalized * num2, Color.white, dashed: false);
			}
		}
	}

	private void Diamond(VertexHelper mesh, Vector2 point, float size, Color32 color, bool highlight)
	{
		Add(size + 2f, outline);
		Add(size, color);
		if (highlight)
		{
			Add(2.5f, Color.white);
		}
		void Add(float radius, Color32 fill)
		{
			Quad(mesh, point + Vector2.up * radius, point + Vector2.right * radius, point + Vector2.down * radius, point + Vector2.left * radius, fill);
		}
	}

	private void Leg(VertexHelper mesh, Rect rect, Vector2 a, Vector2 b, Color32 color, bool dashed, float dashOffset = 0f)
	{
		Vector2 b2 = a;
		if (!Clip(rect, ref a, ref b))
		{
			return;
		}
		Vector2 vector = b - a;
		float magnitude = vector.magnitude;
		if (magnitude < 0.5f)
		{
			return;
		}
		Vector2 vector2 = vector / magnitude;
		Vector2 normal = new Vector2(0f - vector2.y, vector2.x);
		float num = (dashed ? 17f : magnitude);
		for (float num2 = (dashed ? (0f - Mathf.Repeat(dashOffset + Vector2.Distance(a, b2), num)) : 0f); num2 < magnitude; num2 += num)
		{
			float num3 = (dashed ? Mathf.Min(num2 + 9f, magnitude) : magnitude);
			if (!(num3 <= 0f))
			{
				Vector2 start = a + vector2 * Mathf.Max(0f, num2);
				Vector2 end = a + vector2 * num3;
				Stroke(start, end, dashed ? 2.6f : 3.5f, outline);
				Stroke(start, end, dashed ? 1.25f : 2f, color);
			}
		}
		void Stroke(Vector2 vector3, Vector2 vector4, float size, Color32 fill)
		{
			Quad(mesh, vector3 - normal * size, vector3 + normal * size, vector4 + normal * size, vector4 - normal * size, fill);
		}
	}

	internal static bool Clip(Rect rect, ref Vector2 a, ref Vector2 b)
	{
		Vector2 vector = b - a;
		float start = 0f;
		float end = 1f;
		if (!Bound(0f - vector.x, a.x - rect.xMin) || !Bound(vector.x, rect.xMax - a.x) || !Bound(0f - vector.y, a.y - rect.yMin) || !Bound(vector.y, rect.yMax - a.y))
		{
			return false;
		}
		b = a + vector * end;
		a += vector * start;
		return true;
		bool Bound(float speed, float available)
		{
			if (Mathf.Abs(speed) < 1E-05f)
			{
				return available >= 0f;
			}
			float b2 = available / speed;
			if (speed < 0f)
			{
				start = Mathf.Max(start, b2);
			}
			else
			{
				end = Mathf.Min(end, b2);
			}
			return start <= end;
		}
	}

	private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
	{
		int currentVertCount = mesh.currentVertCount;
		mesh.AddVert(previousTransform.MultiplyPoint3x4(a), color, Vector2.zero);
		mesh.AddVert(previousTransform.MultiplyPoint3x4(b), color, Vector2.zero);
		mesh.AddVert(previousTransform.MultiplyPoint3x4(c), color, Vector2.zero);
		mesh.AddVert(previousTransform.MultiplyPoint3x4(d), color, Vector2.zero);
		mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}
}
