using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MachWorks.BackCountryOperations;

internal sealed class RunwayMapCard
{
	private RectTransform card;

	private TMP_Text surface;

	private TMP_Text layout;

	private TMP_Text lighting;

	private TMP_Text condition;

	private TMP_Text load;

	private TMP_Text worksTitle;

	private TMP_Text worksDirections;

	private TMP_Text worksAction;

	private Airport displayed;

	private string geometry;

	private string signature;

	private float nextRefresh;

	internal bool HasAction { get; private set; }

	internal void Update(Map map, Airport site)
	{
		if (site == displayed && Time.unscaledTime < nextRefresh)
		{
			return;
		}
		nextRefresh = Time.unscaledTime + 0.25f;
		if (!RunwayRatings.TryGet(site, out var grade))
		{
			Clear();
			return;
		}
		if (site != displayed || !card)
		{
			Clear();
			displayed = site;
			geometry = RunwayBriefing.Geometry(site);
			Create(map, site);
		}
		float width = ((RectTransform)map.inspector.contractPanel.transform).rect.width;
		string text = RunwayBriefing.Load(grade);
		string text2 = ForestRunwayLighting.Briefing(site);
		string text3 = RunwayBriefing.Condition(site);
		bool flag = RunwayUpgrades.ShowsCard(site);
		string text4 = (flag ? RunwayUpgrades.Describe(site) : "");
		string text5 = (flag ? RunwayUpgrades.ActionLabel(site) : "");
		string text6 = grade.ToString() + "|" + text + "|" + text2 + "|" + text3 + "|" + text4 + "|" + text5;
		float y;
		float available;
		if (!(text6 == signature) || !Mathf.Approximately(width, card.sizeDelta.x))
		{
			signature = text6;
			HasAction = text5.Length > 0;
			y = 12f;
			available = Mathf.Max(1f, width - 32f);
			Place(surface, grade.ToString() + " runway");
			Place(layout, geometry);
			Place(condition, text3);
			Place(lighting, text2);
			y += 4f;
			Place(load, text);
			if (flag)
			{
				y += 6f;
			}
			Place(worksTitle, flag ? RunwayUpgrades.Title(site) : "");
			Place(worksDirections, text4);
			Place(worksAction, text5);
			card.sizeDelta = new Vector2(width, y + 7f);
		}
		void Place(TMP_Text tMP_Text, string words)
		{
			tMP_Text.text = words;
			tMP_Text.gameObject.SetActive(words.Length > 0);
			if (words.Length != 0)
			{
				float num = Mathf.Ceil(tMP_Text.GetPreferredValues(words, available, 0f).y);
				WorkshopSettingsUi.Place(tMP_Text.rectTransform, 16f, y, available, num);
				y += num + 5f;
			}
		}
	}

	private void Create(Map map, Airport site)
	{
		ContractPanel stock = map.inspector.contractPanel;
		RectTransform mapTransform = map.mapTransform;
		RectTransform rectTransform = (RectTransform)mapTransform.parent;
		Vector3 vector = rectTransform.InverseTransformPoint(mapTransform.TransformPoint(new Vector3(mapTransform.rect.xMin, mapTransform.rect.yMax)));
		float width = ((RectTransform)stock.transform).rect.width;
		card = MapJobPanel.Rect("Runway information", rectTransform, 0f, 0f, width, 1f);
		card.pivot = new Vector2(1f, 1f);
		card.localPosition = new Vector3(vector.x - 8f, vector.y, vector.z);
		card.SetParent(mapTransform.GetComponentInParent<Canvas>().rootCanvas.transform, worldPositionStays: true);
		card.SetAsLastSibling();
		Image image = card.gameObject.AddComponent<Image>();
		Image component = stock.GetComponent<Image>();
		if ((bool)component)
		{
			image.sprite = component.sprite;
			image.type = component.type;
		}
		image.color = Color.white;
		image.raycastTarget = false;
		surface = Row("Runway surface", 25f, heading: true);
		layout = Row("Runway dimensions", 19f);
		condition = Row("Runway condition", 19f);
		lighting = Row("Runway lighting", 19f);
		load = Row("Runway load", 20f);
		worksTitle = Row("Runway works title", 21f, heading: true);
		worksDirections = Row("Runway works directions", 19f);
		worksAction = Row("Runway works action", 22f, heading: true);
		worksAction.alignment = TextAlignmentOptions.Right;
		worksAction.raycastTarget = true;
		Button button = worksAction.gameObject.AddComponent<Button>();
		button.targetGraphic = worksAction;
		button.onClick.AddListener(() =>
		{
			if ((bool)map && map.isActiveAndEnabled && displayed == site && HasAction && !(worksAction.text != RunwayUpgrades.ActionLabel(site)) && RunwayUpgrades.TryInstall(site))
			{
				signature = null;
				nextRefresh = 0f;
				Update(map, site);
			}
		});
		TMP_Text Row(string name, float size, bool heading = false)
		{
			TMP_Text tMP_Text = MapJobPanel.Text(heading ? stock.header : stock.description, card, "", 0f, 0f, width, 1f, size);
			tMP_Text.gameObject.name = name;
			if (heading)
			{
				tMP_Text.fontStyle = FontStyles.Bold;
			}
			return tMP_Text;
		}
	}

	internal void Clear()
	{
		if ((bool)card)
		{
			card.gameObject.SetActive(value: false);
			Object.Destroy(card.gameObject);
		}
		card = null;
		displayed = null;
		signature = null;
		HasAction = false;
	}
}
