using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MachWorks.BackCountryOperations;

internal static class WorkshopSettingsUi
{
	internal const float Width = 256f;

	internal const float RowHeight = 41f;

	internal static EngineSettings StockControls => PartPrefabs.GetPartPrefab("WoodEngine").GetComponentInChildren<Engine>(includeInactive: true).settingsPrefab.GetComponent<EngineSettings>();

	internal static void Place(RectTransform rect, float left, float top, float width, float height)
	{
		Vector2 vector = (rect.pivot = new Vector2(0f, 1f));
		Vector2 anchorMin = (rect.anchorMax = vector);
		rect.anchorMin = anchorMin;
		rect.anchoredPosition = new Vector2(left, 0f - top);
		rect.sizeDelta = new Vector2(width, height);
	}

	internal static TMP_Text Label(Transform parent, string caption, float top, float height = 33f, bool detail = false, float left = 12f, float width = 232f)
	{
		TMP_Text component = StockControls.invertToggle.transform.parent.Find("InvertLabel").GetComponent<TMP_Text>();
		TextMeshProUGUI component2 = new GameObject("Setting label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
		component2.transform.SetParent(parent, worldPositionStays: false);
		Place(component2.rectTransform, left, top, width, height);
		component2.font = component.font;
		component2.fontSharedMaterial = component.fontSharedMaterial;
		component2.fontSize = (detail ? 19f : component.fontSize);
		component2.fontStyle = component.fontStyle;
		component2.characterSpacing = component.characterSpacing;
		component2.color = component.color;
		component2.alignment = TextAlignmentOptions.MidlineLeft;
		component2.raycastTarget = false;
		component2.text = caption;
		return component2;
	}

	internal static Toggle Checkbox(Transform parent, string caption, float top, UnityAction<bool> changed)
	{
		Toggle toggle = Object.Instantiate(StockControls.invertToggle, parent, worldPositionStays: false);
		toggle.name = caption;
		toggle.group = null;
		toggle.onValueChanged = new Toggle.ToggleEvent();
		toggle.onValueChanged.AddListener(changed);
		Place((RectTransform)toggle.transform, 12f, top, 232f, 34f);
		if ((bool)toggle.targetGraphic)
		{
			Place(toggle.targetGraphic.rectTransform, 0f, 0f, 34f, 34f);
		}
		Label(toggle.transform, caption, 0f, 34f, detail: false, 44f, 188f).raycastTarget = true;
		return toggle;
	}

	internal static void SetCheckbox(Toggle toggle, bool selected, bool available = true)
	{
		toggle.SetIsOnWithoutNotify(selected);
		toggle.interactable = available;
		toggle.GetComponentInChildren<TMP_Text>().alpha = ((available | selected) ? 1f : 0.48f);
	}
}
