using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class HudWarningBadge : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler
{
	internal const float Size = 58f;

	private static readonly Vector2Int SourceSize = new Vector2Int(96, 96);

	private static readonly Vector2 TooltipSize = new Vector2(344f, 76f);

	private static readonly Color32 Amber = new Color32(251, 207, 112, byte.MaxValue);

	private static readonly Color32 Red = new Color32(163, 46, 55, byte.MaxValue);

	private static readonly Color32 Dark = new Color32(19, 28, 35, byte.MaxValue);

	private readonly InstrumentArtwork art = new InstrumentArtwork();

	private InstrumentFace face;

	private Image symbol;

	private RectTransform tooltip;

	private TMP_Text label;

	private Canvas canvas;

	private string summary;

	private WarningGlyph glyph;

	private bool important;

	internal RectTransform Rect => face.rectTransform;

	internal static HudWarningBadge Create(Transform parent, TMP_FontAsset font, string name)
	{
		RectTransform rectTransform = InstrumentUi.Face(parent, name, Vector2.zero, Vector2.one * 58f);
		HudWarningBadge hudWarningBadge = rectTransform.gameObject.AddComponent<HudWarningBadge>();
		hudWarningBadge.face = rectTransform.GetComponent<InstrumentFace>();
		hudWarningBadge.face.raycastTarget = true;
		hudWarningBadge.canvas = parent.GetComponentInParent<Canvas>(includeInactive: true).rootCanvas;
		hudWarningBadge.symbol = hudWarningBadge.art.Image(rectTransform, "Warning symbol", Asset(WarningGlyph.Terrain), SourceSize, Vector2.one * 48f);
		hudWarningBadge.tooltip = InstrumentUi.Face(hudWarningBadge.canvas.transform, name + " tooltip", Vector2.zero, TooltipSize);
		RectTransform rectTransform2 = hudWarningBadge.tooltip;
		Vector2 anchorMin = (hudWarningBadge.tooltip.anchorMax = Vector2.one * 0.5f);
		rectTransform2.anchorMin = anchorMin;
		hudWarningBadge.tooltip.GetComponent<InstrumentFace>().Fill = Dark;
		hudWarningBadge.label = InstrumentUi.Text(hudWarningBadge.tooltip, font, "Warning explanation", new Vector2(0f, (0f - TooltipSize.y) * 0.5f), TooltipSize - new Vector2(18f, 8f), 19f);
		hudWarningBadge.label.richText = false;
		hudWarningBadge.label.color = Color.white;
		hudWarningBadge.label.enableAutoSizing = true;
		hudWarningBadge.label.fontSizeMin = 13f;
		hudWarningBadge.label.fontSizeMax = 19f;
		hudWarningBadge.label.textWrappingMode = TextWrappingModes.Normal;
		hudWarningBadge.tooltip.gameObject.SetActive(value: false);
		rectTransform.gameObject.SetActive(value: false);
		return hudWarningBadge;
	}

	private static string Asset(WarningGlyph value)
	{
		return "warning_glyph_" + value.ToString().ToLowerInvariant();
	}

	internal void Set(WarningGlyph next, string title, string detail, bool urgent)
	{
		if (string.IsNullOrEmpty(title))
		{
			if (gameObject.activeSelf)
			{
				gameObject.SetActive(value: false);
			}
			return;
		}
		if (!gameObject.activeSelf)
		{
			gameObject.SetActive(value: true);
		}
		if (symbol.sprite == null || glyph != next)
		{
			glyph = next;
			symbol.sprite = art.Load(Asset(next), SourceSize);
		}
		if (!face.Fill.HasValue || important != urgent)
		{
			important = urgent;
			face.Fill = (urgent ? Red : Amber);
			face.SetVerticesDirty();
			symbol.color = (urgent ? Color.white : ((Color)Dark));
		}
		string text = (string.IsNullOrEmpty(detail) ? title : (title + "\n" + detail));
		if (summary != text)
		{
			summary = text;
			label.text = summary;
		}
	}

	public void OnPointerEnter(PointerEventData data)
	{
		if (string.IsNullOrEmpty(summary))
		{
			return;
		}
		Plugin instance = Plugin.Instance;
		if ((object)instance != null && instance.Menu?.IsEditingLayout == true)
		{
			return;
		}
		RectTransform rectTransform = (RectTransform)canvas.transform;
		Camera cam = ((canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera);
		if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, data.position, cam, out var localPoint))
		{
			Rect rect = rectTransform.rect;
			Vector2 vector = TooltipSize * 0.5f + Vector2.one * 8f;
			Vector2 vector2 = localPoint + Vector2.down * (TooltipSize.y * 0.5f + 34f);
			if (vector2.y < rect.yMin + vector.y)
			{
				vector2.y = localPoint.y + TooltipSize.y * 0.5f + 34f;
			}
			vector2.x = Mathf.Clamp(vector2.x, rect.xMin + vector.x, rect.xMax - vector.x);
			vector2.y = Mathf.Clamp(vector2.y, rect.yMin + vector.y, rect.yMax - vector.y);
			tooltip.anchoredPosition = vector2 - rect.center;
			tooltip.SetAsLastSibling();
			tooltip.gameObject.SetActive(value: true);
		}
	}

	public void OnPointerExit(PointerEventData data)
	{
		HideTooltip();
	}

	private void OnDisable()
	{
		HideTooltip();
	}

	private void HideTooltip()
	{
		if ((bool)tooltip)
		{
			tooltip.gameObject.SetActive(value: false);
		}
	}

	private void OnDestroy()
	{
		if ((bool)tooltip)
		{
			Object.Destroy(tooltip.gameObject);
		}
		art.Dispose();
	}
}
