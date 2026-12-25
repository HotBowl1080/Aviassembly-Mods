using UnityEngine;
using UnityEngine.UI;

namespace MachWorks.BackCountryOperations;

internal sealed class PistonEngineAddonPanel : MonoBehaviour
{
	private RectTransform stockContent;

	private RectTransform addonContent;

	private RectTransform layout;

	private PartSettingsPanel panel;

	private BuildingPart part;

	private Engine engine;

	private string baseId;

	private Toggle climbPropToggle;

	private Toggle turboToggle;

	internal static void Attach(PartSettingsPanel panel, BuildingPart part, Engine engine, string baseId, PistonFittings supported)
	{
		RectTransform content = panel.content;
		LayoutRebuilder.ForceRebuildLayoutImmediate(content);
		Vector2 size = content.rect.size;
		GameObject gameObject = new GameObject("Piston engine settings", typeof(RectTransform));
		gameObject.transform.SetParent(content.parent, worldPositionStays: false);
		PistonEngineAddonPanel pistonEngineAddonPanel = gameObject.AddComponent<PistonEngineAddonPanel>();
		pistonEngineAddonPanel.panel = panel;
		pistonEngineAddonPanel.part = part;
		pistonEngineAddonPanel.engine = engine;
		pistonEngineAddonPanel.baseId = baseId;
		pistonEngineAddonPanel.layout = (RectTransform)gameObject.transform;
		pistonEngineAddonPanel.stockContent = content;
		pistonEngineAddonPanel.stockContent.SetParent(pistonEngineAddonPanel.layout, worldPositionStays: false);
		panel.content = pistonEngineAddonPanel.layout;
		pistonEngineAddonPanel.Build(supported, size);
	}

	private void Build(PistonFittings supported, Vector2 stockSize)
	{
		float num = Mathf.Max(40f, stockSize.y);
		bool flag = (supported & PistonFittings.Turbo) != 0;
		float num2 = (flag ? 157f : 79f);
		layout.sizeDelta = new Vector2(Mathf.Max(256f, stockSize.x), num + num2);
		RectTransform rectTransform = stockContent;
		RectTransform rectTransform2 = stockContent;
		Vector2 vector = (stockContent.pivot = new Vector2(0.5f, 0.5f));
		Vector2 anchorMin = (rectTransform2.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		stockContent.sizeDelta = stockSize;
		stockContent.anchoredPosition = Vector2.up * (num2 * 0.5f);
		GameObject gameObject = new GameObject("Engine add-ons", typeof(RectTransform));
		gameObject.transform.SetParent(layout, worldPositionStays: false);
		addonContent = (RectTransform)gameObject.transform;
		WorkshopSettingsUi.Place(addonContent, 0f, num + 8f, 256f, num2);
		climbPropToggle = WorkshopSettingsUi.Checkbox(addonContent, "Climb propeller", 0f, (bool enabled) =>
		{
			SetFitting(PistonFittings.ClimbProp, enabled);
		});
		WorkshopSettingsUi.Label(addonContent, "More pull at low speed. Lower top speed.", 35f, 36f, detail: true);
		if (flag)
		{
			turboToggle = WorkshopSettingsUi.Checkbox(addonContent, "Turbocharger", 78f, (bool enabled) =>
			{
				SetFitting(PistonFittings.Turbo, enabled);
			});
			WorkshopSettingsUi.Label(addonContent, "More power at altitude. Uses more fuel.", 113f, 36f, detail: true);
		}
		Refresh();
	}

	private void SetFitting(PistonFittings fitting, bool enabled)
	{
		PistonFittings fittings = PistonEngineAddons.GetFittings(this.engine);
		BuildingPart buildingPart = (panel.partPlacer ? panel.partPlacer.GetMirrorPart(part) : null);
		Engine engine = (((bool)buildingPart && PistonEngineAddons.BaseId(buildingPart.name) == baseId) ? buildingPart.GetComponentInChildren<Engine>(includeInactive: true) : null);
		PistonEngineAddons.SetFittings(part, this.engine, baseId, enabled ? (fittings | fitting) : (fittings & ~fitting));
		if ((bool)engine)
		{
			PistonFittings fittings2 = PistonEngineAddons.GetFittings(engine);
			PistonFittings fittings3 = (enabled ? (fittings2 | fitting) : (fittings2 & ~fitting));
			PistonEngineAddons.SetFittings(buildingPart, engine, baseId, fittings3);
		}
		if ((bool)Singleton<PlaneStorage>.Instance)
		{
			Singleton<PlaneStorage>.Instance.UpdateHistory();
		}
		Refresh();
	}

	private void Refresh()
	{
		PistonFittings fittings = PistonEngineAddons.GetFittings(engine);
		WorkshopSettingsUi.SetCheckbox(climbPropToggle, (fittings & PistonFittings.ClimbProp) != 0);
		if ((bool)turboToggle)
		{
			WorkshopSettingsUi.SetCheckbox(turboToggle, (fittings & PistonFittings.Turbo) != 0);
		}
	}
}
