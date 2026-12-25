using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class LandingRatingCard : MaskableGraphic
{
	private static readonly Color Edge = new Color32(74, 101, 119, 247);

	private static readonly Color Face = new Color32(20, 34, 45, 247);

	private static readonly Color Ink = new Color32(235, 244, 248, byte.MaxValue);

	private static readonly Color Detail = new Color32(183, 205, 216, byte.MaxValue);

	private static readonly Color Smooth = new Color32(153, 228, 194, byte.MaxValue);

	private static readonly Color Firm = new Color32(248, 200, 113, byte.MaxValue);

	private static readonly Color Hard = new Color32(byte.MaxValue, 167, 150, byte.MaxValue);

	private TMP_Text grade;

	private TMP_Text score;

	private TMP_Text impact;

	private TMP_Text course;

	private LandingResult shown;

	internal static Vector2 Size(LandingResult result)
	{
		return new Vector2(310f, (result?.Runway != null) ? 84 : 63);
	}

	internal static LandingRatingCard Create(RectTransform parent, TMP_FontAsset font)
	{
		RectTransform rectTransform = InstrumentUi.Rect(parent, "Landing rating", Vector2.zero, Size(null));
		LandingRatingCard landingRatingCard = rectTransform.gameObject.AddComponent<LandingRatingCard>();
		landingRatingCard.raycastTarget = false;
		landingRatingCard.grade = Label(rectTransform, font, "Landing grade", new Vector2(-45f, -20f), 192f, 19, TextAlignmentOptions.Left, Ink);
		landingRatingCard.score = Label(rectTransform, font, "Landing score", new Vector2(102f, -20f), 88f, 21, TextAlignmentOptions.Right, Ink);
		TMP_Text tMP_Text = landingRatingCard.grade;
		FontStyles fontStyle = (landingRatingCard.score.fontStyle = FontStyles.Bold);
		tMP_Text.fontStyle = fontStyle;
		landingRatingCard.impact = Label(rectTransform, font, "Touchdown metrics", new Vector2(0f, -45f), 282f, 17, TextAlignmentOptions.Left, Detail);
		landingRatingCard.course = Label(rectTransform, font, "Surface metrics", new Vector2(0f, -66f), 282f, 16, TextAlignmentOptions.Left, Detail);
		landingRatingCard.gameObject.SetActive(value: false);
		return landingRatingCard;
	}

	private static TMP_Text Label(Transform parent, TMP_FontAsset font, string name, Vector2 position, float width, int fontSize, TextAlignmentOptions alignment, Color color)
	{
		TMP_Text tMP_Text = InstrumentUi.Text(parent, font, name, position, new Vector2(width, 23f), fontSize);
		tMP_Text.color = color;
		tMP_Text.alignment = alignment;
		tMP_Text.fontSizeMin = 12f;
		tMP_Text.fontSizeMax = fontSize;
		tMP_Text.enableAutoSizing = true;
		tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
		return tMP_Text;
	}

	internal void Show(LandingResult result)
	{
		if (shown != result)
		{
			shown = result;
			grade.text = result.Grade + (result.Water ? " water landing" : " landing");
			score.text = result.Score + " / 100";
			TMP_Text tMP_Text = score;
			Color color;
			if (result.Score >= 78)
			{
				color = Smooth;
			}
			else
			{
				color = ((result.Score >= 60) ? Firm : Hard);
			}
			tMP_Text.color = color;
			impact.text = "Impact " + result.Impact.ToString("0.0") + " u/s" + (FlightTelemetry.Finite(result.Bank) ? ("  ·  Bank " + result.Bank.ToString("0") + "°") : "");
			course.gameObject.SetActive(result.Runway != null);
			if (result.Runway != null)
			{
				course.text = result.Runway.Runway + "  ·  Track " + result.TrackError.ToString("0") + "°  ·  Offset " + result.Offset.ToString("0") + " u";
			}
		}
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Rect rect = rectTransform.rect;
		InstrumentFace.Round(mesh, rect, 10f, Edge);
		InstrumentFace.Round(mesh, new Rect(rect.xMin + 1f, rect.yMin + 1f, rect.width - 2f, rect.height - 2f), 9f, Face);
	}
}
