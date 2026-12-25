using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MachWorks.BackCountryOperations;

internal sealed class BushFlapPanel : PartSettingsBase
{
	private BushWingFlaps flap;

	private Toggle utilityFlaps;

	private Toggle highLiftFlaps;

	private TMP_Text guidance;

	internal PartPlacer Placer { get; set; }

	public override void SelectPart(PlanePart part)
	{
		flap = part.GetComponent<BushWingFlaps>();
		utilityFlaps = WorkshopSettingsUi.Checkbox(transform, "Utility flaps", 3f, (bool enabled) =>
		{
			SetKit(enabled ? BushFlapKit.Utility : BushFlapKit.None);
		});
		highLiftFlaps = WorkshopSettingsUi.Checkbox(transform, "High-lift flaps", 44f, (bool enabled) =>
		{
			SetKit(enabled ? BushFlapKit.HighLift : BushFlapKit.None);
		});
		guidance = WorkshopSettingsUi.Label(transform, "", 84f, 46f, detail: true);
		Refresh();
	}

	private void SetKit(BushFlapKit kit)
	{
		if (kit != flap.Kit && CampaignProgress.CanFit(kit))
		{
			BuildingPart buildingPart = (Placer ? Placer.GetMirrorPart(flap.Part) : null);
			BushWingFlaps bushWingFlaps = (buildingPart ? buildingPart.GetComponent<BushWingFlaps>() : null);
			flap.SetKit(kit);
			if ((bool)bushWingFlaps && bushWingFlaps.PartId == flap.PartId)
			{
				bushWingFlaps.SetKit(kit);
			}
			if ((bool)Singleton<PlaneStorage>.Instance)
			{
				Singleton<PlaneStorage>.Instance.UpdateHistory();
			}
			Refresh();
		}
	}

	private void Refresh()
	{
		bool flag = CampaignProgress.CanFit(BushFlapKit.Utility);
		bool flag2 = CampaignProgress.CanFit(BushFlapKit.HighLift);
		WorkshopSettingsUi.SetCheckbox(utilityFlaps, flap.Kit == BushFlapKit.Utility, flag || flap.Kit == BushFlapKit.Utility);
		WorkshopSettingsUi.SetCheckbox(highLiftFlaps, flap.Kit == BushFlapKit.HighLift, flag2 || flap.Kit == BushFlapKit.HighLift);
		TMP_Text tMP_Text = guidance;
		string text;
		if (flag)
		{
			text = ((!flag2) ? "Return the worn pump to Base to unlock High-Lift flaps." : "");
		}
		else
		{
			text = "Deliver the Drainage Kit to Maplewood to unlock Utility flaps.";
		}
		tMP_Text.text = text;
		((RectTransform)transform).sizeDelta = new Vector2(256f, flag2 ? 85f : 130f);
	}
}
