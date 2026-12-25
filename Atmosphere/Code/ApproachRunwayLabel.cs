using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachRunwayLabel : MonoBehaviour
{
	internal AirportMapIcon Icon;

	private IReadOnlyList<ArrivalEnd> catalogue;

	private Airport labelledAirport;

	private TMP_Text label;

	private RectTransform labelFace;

	private Transform nativeParent;

	internal void DrawAboveFog(Transform topLayer)
	{
		if ((bool)topLayer && !(transform.parent == topLayer))
		{
			nativeParent = transform.parent;
			transform.SetParent(topLayer, worldPositionStays: true);
			transform.SetAsFirstSibling();
		}
	}

	internal void RestoreIconLayer()
	{
		if ((bool)nativeParent)
		{
			transform.SetParent(nativeParent, worldPositionStays: true);
		}
	}

	internal void UpdateLabel()
	{
		IReadOnlyList<ArrivalEnd> runways = ApproachZones.Runways;
		if ((bool)labelFace)
		{
			labelFace.localScale = Vector3.one * Mathf.Max(1f, 0.48f / transform.localScale.x);
		}
		if (catalogue == runways && labelledAirport == Icon.airport)
		{
			return;
		}
		TMP_FontAsset tMP_FontAsset = Plugin.Instance?.Hud?.Font;
		if (!tMP_FontAsset)
		{
			return;
		}
		catalogue = runways;
		labelledAirport = Icon.airport;
		string text = ApproachZones.ChartLabel(labelledAirport, runways, compact: true);
		if (text == null)
		{
			if ((bool)labelFace)
			{
				labelFace.gameObject.SetActive(value: false);
			}
			return;
		}
		float num = Mathf.Clamp(((RectTransform)transform).rect.height * 0.48f, 11f, 24f);
		if (!label)
		{
			labelFace = InstrumentUi.Rect(transform, "Airport designation", new Vector2(0f, -3f), Vector2.zero);
			RectTransform rectTransform = labelFace;
			Vector2 anchorMin = (labelFace.anchorMax = new Vector2(0.5f, 0f));
			rectTransform.anchorMin = anchorMin;
			labelFace.anchoredPosition = new Vector2(0f, -3f);
			labelFace.pivot = new Vector2(0.5f, 1f);
			Image image = labelFace.gameObject.AddComponent<Image>();
			image.color = new Color32(24, 27, 30, 229);
			image.raycastTarget = false;
			label = InstrumentUi.Text(labelFace, tMP_FontAsset, "Runway numbers", Vector2.zero, Vector2.zero, num);
			label.rectTransform.anchorMin = Vector2.zero;
			label.rectTransform.anchorMax = Vector2.one;
			RectTransform rectTransform2 = label.rectTransform;
			anchorMin = (label.rectTransform.offsetMax = Vector2.zero);
			rectTransform2.offsetMin = anchorMin;
			label.color = Color.white;
		}
		label.text = text;
		labelFace.sizeDelta = new Vector2(label.preferredWidth + num * 0.48f, num * 1.18f);
		labelFace.gameObject.SetActive(value: true);
	}

	private void OnDestroy()
	{
		if ((bool)labelFace)
		{
			Object.Destroy(labelFace.gameObject);
		}
		ApproachMarkers.Forget(Icon);
	}
}
