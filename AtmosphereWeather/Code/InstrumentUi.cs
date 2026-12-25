using TMPro;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class InstrumentUi
{
	internal static readonly Color Ink = new Color32(48, 51, 50, byte.MaxValue);

	internal static RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size)
	{
		RectTransform rectTransform = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
		rectTransform.SetParent(parent, worldPositionStays: false);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 1f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.anchoredPosition = pos;
		rectTransform.sizeDelta = size;
		return rectTransform;
	}

	internal static RectTransform Face(Transform parent, string name, Vector2 pos, Vector2 size, bool inset = false)
	{
		RectTransform rectTransform = Rect(parent, name, pos, size);
		InstrumentFace instrumentFace = rectTransform.gameObject.AddComponent<InstrumentFace>();
		instrumentFace.Inset = inset;
		instrumentFace.raycastTarget = false;
		return rectTransform;
	}

	internal static TMP_Text Text(Transform parent, TMP_FontAsset font, string name, Vector2 pos, Vector2 size, float fontSize, string text = "")
	{
		TextMeshProUGUI textMeshProUGUI = Rect(parent, name, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
		textMeshProUGUI.font = font;
		textMeshProUGUI.fontSize = fontSize;
		textMeshProUGUI.text = text;
		textMeshProUGUI.color = Ink;
		textMeshProUGUI.alignment = TextAlignmentOptions.Center;
		textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
		textMeshProUGUI.raycastTarget = false;
		return textMeshProUGUI;
	}
}
