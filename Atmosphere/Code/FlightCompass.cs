using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class FlightCompass : MaskableGraphic
{
	internal const float HalfSweep = 65f;

	internal const float PlateHeight = 74f;

	private const float Margin = 20f;

	private const float CardinalDepth = 10f;

	private const float RailDepth = 24f;

	private const float HeadingDepth = 45f;

	private const float DestinationDepth = 65f;

	private const float DestinationWidth = 224f;

	private const float FadeStart = 0.82f;

	private static readonly Color32 Rail = new Color32(216, 231, 242, 225);

	private static readonly Color32 Outline = new Color32(13, 22, 31, 210);

	private static readonly Color32 OnCourse = new Color32(34, 118, 228, byte.MaxValue);

	private static readonly Color32 Opposite = new Color32(190, 228, 254, byte.MaxValue);

	private static readonly string[] Cardinals = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

	private static readonly float[] RailPoints = new float[4] { -1f, -0.82f, 0.82f, 1f };

	private readonly TMP_Text[] labels = new TMP_Text[3];

	private TMP_Text azimuth;

	private TMP_Text destination;

	private float heading = float.NaN;

	private float turn = float.NaN;

	private float labelWidth = -1f;

	private string lastTarget;

	internal RectTransform Plate => (RectTransform)transform.parent;

	private float HalfWidth => Mathf.Max(0f, Plate.rect.width * 0.5f - 20f);

	internal static FlightCompass Create(Transform parent, TMP_FontAsset font)
	{
		RectTransform rectTransform = InstrumentUi.Rect(parent, "Wide compass", Vector2.zero, new Vector2(800f, 74f));
		RectTransform rectTransform2 = InstrumentUi.Rect(rectTransform, "Compass scale", Vector2.zero, Vector2.zero);
		rectTransform2.anchorMin = Vector2.zero;
		rectTransform2.anchorMax = Vector2.one;
		Vector2 offsetMin = (rectTransform2.offsetMax = Vector2.zero);
		rectTransform2.offsetMin = offsetMin;
		FlightCompass flightCompass = rectTransform2.gameObject.AddComponent<FlightCompass>();
		flightCompass.raycastTarget = false;
		flightCompass.azimuth = Label(rectTransform, font, "Compass azimuth", new Vector2(0f, -45f), new Vector2(62f, 23f), 20f);
		flightCompass.azimuth.fontStyle = FontStyles.Bold;
		for (int i = 0; i < flightCompass.labels.Length; i++)
		{
			flightCompass.labels[i] = Label(rectTransform, font, "Bearing graduation", new Vector2(0f, -10f), new Vector2(36f, 20f), 17f);
		}
		flightCompass.destination = Label(rectTransform, font, "Compass destination", new Vector2(0f, -65f), new Vector2(212f, 18f), 15f);
		flightCompass.destination.color = new Color32(232, 243, 251, byte.MaxValue);
		return flightCompass;
	}

	private static TMP_Text Label(RectTransform plate, TMP_FontAsset font, string name, Vector2 point, Vector2 size, float fontSize)
	{
		TMP_Text tMP_Text = InstrumentUi.Text(plate, font, name, point, size, fontSize);
		tMP_Text.color = Color.white;
		tMP_Text.richText = false;
		tMP_Text.enableAutoSizing = true;
		tMP_Text.fontSizeMin = 11f;
		tMP_Text.fontSizeMax = fontSize;
		tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
		return tMP_Text;
	}

	internal static float RelativeBearing(float azimuth, float bearing)
	{
		return Mathf.DeltaAngle(azimuth, bearing);
	}

	internal static Color32 DiamondColor(float relative)
	{
		float t = Mathf.InverseLerp(70f, 180f, Mathf.Abs(relative));
		return Color32.Lerp(OnCourse, Opposite, Mathf.SmoothStep(0f, 1f, t));
	}

	internal void Set(float az, GpsFix target, string name)
	{
		float num = (FlightTelemetry.Finite(az) ? (Mathf.Round(az * 4f) * 0.25f) : float.NaN);
		float obj = ((FlightTelemetry.Finite(num) && target.BearingValid) ? RelativeBearing(num, target.Bearing) : float.NaN);
		string text = (string.IsNullOrEmpty(name) ? "" : (name + "  ·  " + target.RangeText));
		if (lastTarget != text)
		{
			if (string.IsNullOrEmpty(lastTarget) != string.IsNullOrEmpty(text))
			{
				SetVerticesDirty();
			}
			lastTarget = text;
			destination.text = text;
		}
		bool flag = !heading.Equals(num);
		if (flag || !turn.Equals(obj))
		{
			heading = num;
			turn = obj;
			SetVerticesDirty();
		}
		if (flag || labelWidth != HalfWidth)
		{
			labelWidth = HalfWidth;
			UpdateLabels();
		}
	}

	private void UpdateLabels()
	{
		string text = (FlightTelemetry.Finite(heading) ? (HudProjection.RoundedHeading(heading).ToString("000") + "°") : "");
		if (azimuth.text != text)
		{
			azimuth.text = text;
		}
		int num = 0;
		if (FlightTelemetry.Finite(heading))
		{
			for (int i = Mathf.CeilToInt((heading - 65f) / 45f) * 45; (float)i <= heading + 65f; i += 45)
			{
				TMP_Text tMP_Text = labels[num++];
				string text2 = Cardinals[(i + 360) % 360 / 45];
				if (tMP_Text.text != text2)
				{
					tMP_Text.text = text2;
				}
				float num2 = ((float)i - heading) / 65f;
				tMP_Text.rectTransform.anchoredPosition = new Vector2(num2 * HalfWidth, -10f);
				tMP_Text.color = Fade(Color.white, num2);
				if (!tMP_Text.gameObject.activeSelf)
				{
					tMP_Text.gameObject.SetActive(value: true);
				}
			}
		}
		for (int j = num; j < labels.Length; j++)
		{
			if (labels[j].gameObject.activeSelf)
			{
				labels[j].gameObject.SetActive(value: false);
			}
		}
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		float yMax = rectTransform.rect.yMax;
		if (!string.IsNullOrEmpty(lastTarget))
		{
			InstrumentFace.Round(mesh, new Rect(-112f, yMax - 65f - 9f, 224f, 18f), 5f, Outline);
		}
		if (!FlightTelemetry.Finite(heading) || HalfWidth <= 0f)
		{
			return;
		}
		float halfWidth = HalfWidth;
		float num = yMax - 24f;
		DrawRail(mesh, halfWidth, num, 3.4f, Outline);
		DrawRail(mesh, halfWidth, num, 1.4f, Rail);
		for (int i = Mathf.CeilToInt((heading - 65f) / 15f) * 15; (float)i <= heading + 65f; i += 15)
		{
			float num2 = ((float)i - heading) / 65f;
			float num3 = num2 * halfWidth;
			Vector2 a = new Vector2(num3, num);
			bool flag = i % 45 == 0;
			Vector2 b = new Vector2(num3, num + (flag ? 5f : 3.5f));
			WeatherSymbol.Stroke(mesh, a, b, 3.2f, Fade(Outline, num2));
			WeatherSymbol.Stroke(mesh, a, b, 1.4f, Fade(Rail, num2));
			if (flag)
			{
				float num4 = ((i % 90 == 0) ? 19 : 28);
				InstrumentFace.Round(mesh, new Rect(num3 - num4 * 0.5f, yMax - 10f - 9f, num4, 18f), 5f, Fade(Outline, num2));
			}
		}
		Vector2 a2 = new Vector2(0f, num - 5f);
		Vector2 b2 = new Vector2(0f, num + 5f);
		WeatherSymbol.Stroke(mesh, a2, b2, 4f, Outline);
		WeatherSymbol.Stroke(mesh, a2, b2, 2f, Color.white);
		InstrumentFace.Round(mesh, new Rect(-29f, yMax - 45f - 10f, 58f, 20f), 7f, Outline);
		if (FlightTelemetry.Finite(turn))
		{
			Vector2 point = new Vector2(Mathf.Clamp(turn / 65f, -1f, 1f) * halfWidth, num);
			Diamond(mesh, point, 9.5f, Outline);
			Diamond(mesh, point, 8f, new Color32(229, 244, byte.MaxValue, byte.MaxValue));
			Diamond(mesh, point, 6.5f, DiamondColor(turn));
		}
	}

	private static Color32 Fade(Color32 ink, float offset)
	{
		ink.a = (byte)Mathf.RoundToInt((float)(int)ink.a * Mathf.InverseLerp(1f, 0.82f, Mathf.Abs(offset)));
		return ink;
	}

	private static void DrawRail(VertexHelper mesh, float half, float y, float thickness, Color32 ink)
	{
		int currentVertCount = mesh.currentVertCount;
		float[] railPoints = RailPoints;
		foreach (float num in railPoints)
		{
			float x = num * half;
			Color32 color = Fade(ink, num);
			mesh.AddVert(new Vector2(x, y - thickness * 0.5f), color, Vector2.zero);
			mesh.AddVert(new Vector2(x, y + thickness * 0.5f), color, Vector2.zero);
		}
		for (int j = currentVertCount; j < currentVertCount + (RailPoints.Length - 1) * 2; j += 2)
		{
			mesh.AddTriangle(j, j + 1, j + 3);
			mesh.AddTriangle(j, j + 3, j + 2);
		}
	}

	internal static void Diamond(VertexHelper mesh, Vector2 point, float radius, Color32 color)
	{
		int currentVertCount = mesh.currentVertCount;
		mesh.AddVert(point + Vector2.up * radius, color, Vector2.zero);
		mesh.AddVert(point + Vector2.right * radius, color, Vector2.zero);
		mesh.AddVert(point + Vector2.down * radius, color, Vector2.zero);
		mesh.AddVert(point + Vector2.left * radius, color, Vector2.zero);
		mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}
}
