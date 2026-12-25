using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class MapIslandTabs : MonoBehaviour
{
	private readonly List<ContinentData> islands = new List<ContinentData>();

	private readonly List<ContinentData> available = new List<ContinentData>();

	private readonly List<(ContinentData land, bool approach, InstrumentButton button, TMP_Text label)> tabs = new List<(ContinentData, bool, InstrumentButton, TMP_Text)>();

	private Map map;

	private ContinentData selected;

	private bool hasApproach;

	private bool selectedApproach;

	internal static MapIslandTabs Create(Map map)
	{
		RectTransform rectTransform = InstrumentUi.Rect(map.transform, "Map island tabs", Vector2.zero, Vector2.zero);
		rectTransform.anchorMin = new Vector2(0f, 1f);
		rectTransform.anchorMax = Vector2.one;
		rectTransform.offsetMin = new Vector2(0f, 12f);
		rectTransform.offsetMax = new Vector2(0f, 54f);
		MapIslandTabs mapIslandTabs = rectTransform.gameObject.AddComponent<MapIslandTabs>();
		mapIslandTabs.map = map;
		return mapIslandTabs;
	}

	internal void Refresh(bool hasRoute)
	{
		available.Clear();
		ContinentManager instance = Singleton<ContinentManager>.Instance;
		if ((bool)instance && instance.continents != null)
		{
			foreach (ContinentData continent in instance.continents)
			{
				if (continent != null && (bool)continent.continentType)
				{
					available.Add(continent);
				}
			}
		}
		if (tabs.Count > 0 && hasApproach == hasRoute && islands.Count == available.Count)
		{
			int i;
			for (i = 0; i < islands.Count && islands[i] == available[i]; i++)
			{
			}
			if (i == islands.Count)
			{
				return;
			}
		}
		foreach (var tab in tabs)
		{
			tab.button.gameObject.SetActive(value: false);
			Object.Destroy(tab.button.gameObject);
		}
		tabs.Clear();
		islands.Clear();
		islands.AddRange(available);
		hasApproach = hasRoute;
		if (!islands.Contains(selected))
		{
			selected = null;
		}
		AddTab(null, 0, approach: false);
		for (int j = 0; j < islands.Count; j++)
		{
			AddTab(islands[j], j + 1, approach: false);
		}
		if (hasApproach)
		{
			AddTab(null, islands.Count + 1, approach: true);
		}
		Select(selected, selectedApproach && hasApproach);
	}

	private void AddTab(ContinentData land, int index, bool approach)
	{
		string text;
		if (approach)
		{
			text = "Approach";
		}
		else
		{
			text = ((land == null) ? "All islands" : ArrivalGuidance.IslandName(land));
		}
		float num = 1f / (float)(islands.Count + ((!hasApproach) ? 1 : 2));
		RectTransform rectTransform = InstrumentUi.Rect(transform, text, Vector2.zero, Vector2.zero);
		rectTransform.anchorMin = new Vector2((float)index * num, 0f);
		rectTransform.anchorMax = new Vector2((float)(index + 1) * num, 1f);
		rectTransform.offsetMin = new Vector2(3f, 0f);
		rectTransform.offsetMax = new Vector2(-3f, 0f);
		InstrumentButton instrumentButton = InstrumentButton.Create(rectTransform);
		TMP_Text tMP_Text = InstrumentUi.Text(rectTransform, Plugin.Instance.Hud.Font ?? TMP_Settings.defaultFontAsset, "Island name", Vector2.zero, Vector2.zero, 19f, text);
		tMP_Text.rectTransform.anchorMin = Vector2.zero;
		tMP_Text.rectTransform.anchorMax = Vector2.one;
		tMP_Text.rectTransform.offsetMin = new Vector2(4f, 1f);
		tMP_Text.rectTransform.offsetMax = new Vector2(-4f, -1f);
		tMP_Text.enableAutoSizing = true;
		tMP_Text.fontSizeMin = 10f;
		tMP_Text.fontSizeMax = 19f;
		tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
		instrumentButton.onClick.AddListener(() =>
		{
			if (approach)
			{
				SandboxMapView.FitApproach(map);
			}
			else if (land == null)
			{
				SandboxMapView.FitWorld(map);
			}
			else
			{
				SandboxMapView.FitIsland(map, land);
			}
		});
		tabs.Add((land, approach, instrumentButton, tMP_Text));
	}

	internal void Select(ContinentData land, bool approach)
	{
		selected = land;
		selectedApproach = approach;
		foreach (var tab in tabs)
		{
			bool flag = tab.approach == approach && tab.land == selected;
			InstrumentFace instrumentFace = (InstrumentFace)tab.button.targetGraphic;
			instrumentFace.Fill = (flag ? new Color32(53, 77, 92, byte.MaxValue) : new Color32(231, 232, 232, byte.MaxValue));
			instrumentFace.SetVerticesDirty();
			tab.label.color = (flag ? Color.white : InstrumentUi.Ink);
		}
	}
}
