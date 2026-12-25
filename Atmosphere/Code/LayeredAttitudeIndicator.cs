using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class LayeredAttitudeIndicator : IDisposable
{
	private sealed class PitchLabel
	{
		public TMP_Text Text;

		public int Angle;

		public int Side;

		public Bounds GlyphBounds;
	}

	public const float Diameter = 270f;

	public const float Height = 270f;

	public const float MinimumScreenDiameter = 136f;

	private const float SourceDiameter = 512f;

	private const float PitchSpacing = 6f;

	private const float ClipRadius = 228f;

	private const float TickHalfLength = 55f;

	private const float LabelDistance = 88f;

	private const float LabelRadius = 220f;

	private readonly InstrumentArtwork artwork = new InstrumentArtwork();

	private readonly List<PitchLabel> labels = new List<PitchLabel>();

	private static readonly Rect ladderBounds = new Rect(-124f, -144f, 248f, 288f);

	private static readonly Rect datumBounds = new Rect(-117f, -16f, 234f, 28f);

	private static readonly Rect[] bankInk = new Rect[5]
	{
		UnityEngine.Rect.MinMaxRect(0f, 197f, 43f, 228f),
		UnityEngine.Rect.MinMaxRect(65f, 172f, 117f, 213f),
		UnityEngine.Rect.MinMaxRect(73f, 147f, 109f, 173f),
		UnityEngine.Rect.MinMaxRect(139f, 140f, 162f, 162f),
		UnityEngine.Rect.MinMaxRect(140f, 80f, 198f, 117f)
	};

	private RectTransform cardRotation;

	private RectTransform card;

	private RectTransform ladderRotation;

	private RectTransform ladder;

	private RectTransform pointer;

	private RectTransform labelLayer;

	private GameObject liveCard;

	private GameObject liveLadder;

	public RectTransform Rect { get; private set; }

	public string ReadoutText { get; private set; }

	public LayeredAttitudeIndicator(Transform parent, TMP_FontAsset font)
	{
		try
		{
			Rect = InstrumentArtwork.Rect(parent, "Pitch bank instrument", new Vector2(270f, 270f));
			RectTransform rectTransform = InstrumentArtwork.Rect(Rect, "Attitude circular window", Vector2.one * 512f);
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 1f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(0f, -135f);
			rectTransform.localScale = Vector3.one * (135f / 256f);
			Image image = Layer(rectTransform, "Fixed circular mask", "attitude_mask", 512);
			image.gameObject.AddComponent<Mask>().showMaskGraphic = false;
			Image image2 = InstrumentArtwork.Rect(image.transform, "Unavailable attitude face", Vector2.one * 512f).gameObject.AddComponent<Image>();
			image2.color = new Color32(98, 104, 109, byte.MaxValue);
			image2.raycastTarget = false;
			cardRotation = InstrumentArtwork.Rect(image.transform, "Horizon bank rotation", Vector2.one * 512f);
			Image image3 = Layer(cardRotation, "Moving sky ground card", "attitude_sky_ground_card", 1536);
			image3.color = new Color32(235, 234, 232, byte.MaxValue);
			card = image3.rectTransform;
			liveCard = cardRotation.gameObject;
			Image image4 = Layer(image.transform, "Fixed pitch ladder mask", "attitude_ladder_mask", 512);
			image4.gameObject.AddComponent<Mask>().showMaskGraphic = false;
			ladderRotation = InstrumentArtwork.Rect(image4.transform, "Pitch ladder bank rotation", Vector2.one * 512f);
			ladder = InstrumentArtwork.Rect(ladderRotation, "Moving pitch ladder", Vector2.one * 1536f);
			Layer(ladder, "Moving pitch ticks", "attitude_pitch_ticks", 1536);
			liveLadder = ladderRotation.gameObject;
			labelLayer = InstrumentArtwork.Rect(image.transform, "Upright pitch labels", Vector2.one * 512f);
			for (int i = -80; i <= 80; i += 10)
			{
				if (i != 0)
				{
					int[] array = new int[2] { -1, 1 };
					foreach (int num in array)
					{
						TMP_Text tMP_Text = Text(labelLayer, font, "Pitch label " + i + ((num < 0) ? " left" : " right"), new Vector2(64f, 48f), 42f, Color.white);
						tMP_Text.text = Math.Abs(i).ToString();
						labels.Add(new PitchLabel
						{
							Text = tMP_Text,
							Angle = i,
							Side = num
						});
					}
				}
			}
			Layer(rectTransform, "Fixed bank scale", "attitude_bank_scale_fixed", 512);
			Layer(rectTransform, "Fixed attitude bezel", "attitude_bezel", 512);
			pointer = Layer(rectTransform, "Moving bank pointer", "attitude_bank_pointer", 512).rectTransform;
			Layer(rectTransform, "Fixed aircraft symbol", "attitude_aircraft_fixed", 512);
			Update(default);
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public static string ExactAttitude(AircraftAttitude state)
	{
		if (!state.Valid || !Finite(state.Pitch) || Mathf.Abs(state.Pitch) > 90.001f)
		{
			return "Pitch unavailable\nBank unavailable";
		}
		float pitch = state.Pitch;
		string text = "Pitch " + pitch.ToString("+0;-0;0") + "°" + ((Mathf.Abs(pitch) * 6f > 228f) ? " (off scale)" : "");
		if (!state.BankValid || !Finite(state.Bank))
		{
			return text + "\nBank undefined";
		}
		float num = Mathf.DeltaAngle(0f, state.Bank);
		string text2;
		if (Mathf.Abs(num) >= 179.5f)
		{
			text2 = "inverted 180°";
		}
		else
		{
			text2 = ((Mathf.Abs(num) < 0.5f) ? "0°" : (((num > 0f) ? "R " : "L ") + Mathf.Abs(num).ToString("0") + "°"));
		}
		return text + "\nBank " + text2;
	}

	private Image Layer(Transform parent, string name, string asset, int dimension)
	{
		return artwork.Image(parent, name, asset, new Vector2Int(dimension, dimension), Vector2.one * dimension);
	}

	private static TMP_Text Text(Transform parent, TMP_FontAsset font, string name, Vector2 size, float fontSize, Color ink)
	{
		TextMeshProUGUI textMeshProUGUI = InstrumentArtwork.Rect(parent, name, size).gameObject.AddComponent<TextMeshProUGUI>();
		textMeshProUGUI.font = font;
		textMeshProUGUI.fontSize = fontSize;
		textMeshProUGUI.color = ink;
		textMeshProUGUI.alignment = TextAlignmentOptions.Center;
		textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
		textMeshProUGUI.raycastTarget = false;
		return textMeshProUGUI;
	}

	private static bool Finite(float value)
	{
		if (!float.IsNaN(value))
		{
			return !float.IsInfinity(value);
		}
		return false;
	}

	public void Update(AircraftAttitude state)
	{
		if (!Rect)
		{
			return;
		}
		bool flag = state.Valid && Finite(state.Pitch) && Mathf.Abs(state.Pitch) <= 90.001f;
		bool flag2 = flag && state.BankValid && Finite(state.Bank);
		liveCard.SetActive(flag);
		liveLadder.SetActive(flag2);
		pointer.gameObject.SetActive(flag2);
		labelLayer.gameObject.SetActive(flag2);
		ReadoutText = ExactAttitude(state);
		if (flag)
		{
			float pitch = state.Pitch;
			float num = (flag2 ? Mathf.DeltaAngle(0f, state.Bank) : 0f);
			RectTransform rectTransform = cardRotation;
			Quaternion localRotation = (ladderRotation.localRotation = Quaternion.Euler(0f, 0f, num));
			rectTransform.localRotation = localRotation;
			RectTransform rectTransform2 = card;
			Vector2 anchoredPosition = (ladder.anchoredPosition = new Vector2(0f, (0f - pitch) * 6f));
			rectTransform2.anchoredPosition = anchoredPosition;
			pointer.localRotation = Quaternion.Euler(0f, 0f, 0f - num);
			if (flag2)
			{
				PlacePitchLabels(pitch, num);
			}
		}
	}

	private void PlacePitchLabels(float pitch, float bank)
	{
		float f = bank * (MathF.PI / 180f);
		Vector2 vector = new Vector2(Mathf.Cos(f), Mathf.Sin(f));
		Vector2 vector2 = new Vector2(0f - vector.y, vector.x);
		foreach (PitchLabel label in labels)
		{
			TMP_Text text = label.Text;
			if (label.GlyphBounds.size.x <= 0f)
			{
				text.enabled = true;
				text.ForceMeshUpdate(ignoreActiveState: true);
				label.GlyphBounds = GlyphBounds(text);
			}
			float num = ((float)label.Angle - pitch) * 6f;
			Vector2 vector3 = vector2 * num;
			Vector2 outward = vector * label.Side;
			Vector2 half = label.GlyphBounds.extents;
			if (half.x <= 0f || !TickVisible(vector3, vector))
			{
				text.enabled = false;
				continue;
			}
			bool flag = TryLabelSlot(vector3, outward, half, out var center);
			if (!flag && Mathf.Abs(num) > 70f)
			{
				Vector2 vector4 = (0f - Mathf.Sign(num)) * vector2;
				flag = TryLabelSlot(vector3 + vector4 * 8f, outward, half, out center) || TryLabelSlot(vector3 + vector4 * 16f, outward, half, out center);
			}
			text.enabled = flag;
			if (text.enabled)
			{
				text.rectTransform.anchoredPosition = center - (Vector2)label.GlyphBounds.center;
			}
		}
	}

	private static Bounds GlyphBounds(TMP_Text text)
	{
		Bounds result = default;
		bool flag = false;
		for (int i = 0; i < text.textInfo.characterCount; i++)
		{
			TMP_CharacterInfo tMP_CharacterInfo = text.textInfo.characterInfo[i];
			if (!tMP_CharacterInfo.isVisible)
			{
				continue;
			}
			Vector3[] vertices = text.textInfo.meshInfo[tMP_CharacterInfo.materialReferenceIndex].vertices;
			for (int j = 0; j < 4; j++)
			{
				Vector3 vector = vertices[tMP_CharacterInfo.vertexIndex + j];
				if (flag)
				{
					result.Encapsulate(vector);
					continue;
				}
				result.center = vector;
				flag = true;
			}
		}
		return result;
	}

	private static bool TryLabelSlot(Vector2 tick, Vector2 outward, Vector2 half, out Vector2 center)
	{
		float num = 55f + Vector2.Dot(new Vector2(Mathf.Abs(outward.x), Mathf.Abs(outward.y)), half) + 5f;
		Rect exclusion = UnityEngine.Rect.MinMaxRect(datumBounds.xMin - half.x, datumBounds.yMin - half.y, datumBounds.xMax + half.x, datumBounds.yMax + half.y);
		center = OutsideDatum(tick + outward * Mathf.Max(88f, num), outward, exclusion);
		if (LabelFits(center, half))
		{
			return true;
		}
		center = OutsideDatum(tick + outward * num, outward, exclusion);
		if (LabelFits(center, half))
		{
			return true;
		}
		for (float num2 = 10f; num2 <= 60f; num2 += 10f)
		{
			center = OutsideDatum(tick + outward * (88f + num2), outward, exclusion);
			if (LabelFits(center, half))
			{
				return true;
			}
		}
		return false;
	}

	private static Vector2 OutsideDatum(Vector2 center, Vector2 outward, Rect exclusion)
	{
		if (exclusion.Contains(center))
		{
			center += outward * (Mathf.Min(ExitDistance(center.x, outward.x, exclusion.xMin, exclusion.xMax), ExitDistance(center.y, outward.y, exclusion.yMin, exclusion.yMax)) + 1f);
		}
		return center;
	}

	private static bool LabelFits(Vector2 center, Vector2 half)
	{
		if (new Vector2(Mathf.Abs(center.x) + half.x, Mathf.Abs(center.y) + half.y).sqrMagnitude > 48400f)
		{
			return false;
		}
		float num = Mathf.Abs(center.x);
		Rect rect = UnityEngine.Rect.MinMaxRect(Mathf.Max(0f, num - half.x), center.y - half.y, num + half.x, center.y + half.y);
		Rect[] array = bankInk;
		foreach (Rect other in array)
		{
			if (rect.Overlaps(other))
			{
				return false;
			}
		}
		return true;
	}

	private static float ExitDistance(float origin, float direction, float minimum, float maximum)
	{
		if (!(Mathf.Abs(direction) < 0.0001f))
		{
			return (((direction > 0f) ? maximum : minimum) - origin) / direction;
		}
		return float.PositiveInfinity;
	}

	private static bool TickVisible(Vector2 center, Vector2 alongTick)
	{
		float start = -55f;
		float end = 55f;
		if (ClipAxis(center.x, alongTick.x, ladderBounds.xMin, ladderBounds.xMax, ref start, ref end))
		{
			return ClipAxis(center.y, alongTick.y, ladderBounds.yMin, ladderBounds.yMax, ref start, ref end);
		}
		return false;
	}

	private static bool ClipAxis(float center, float direction, float minimum, float maximum, ref float start, ref float end)
	{
		if (Mathf.Abs(direction) < 0.0001f)
		{
			if (center >= minimum)
			{
				return center <= maximum;
			}
			return false;
		}
		float a = (minimum - center) / direction;
		float b = (maximum - center) / direction;
		start = Mathf.Max(start, Mathf.Min(a, b));
		end = Mathf.Min(end, Mathf.Max(a, b));
		return start <= end;
	}

	public void Dispose()
	{
		if ((bool)Rect)
		{
			Rect.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(Rect.gameObject);
		}
		Rect = null;
		labels.Clear();
		artwork.Dispose();
	}
}
