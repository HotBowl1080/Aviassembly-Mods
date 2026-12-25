using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MachWorks.BackCountryOperations;

internal sealed class BushTireSettings : PartSettingsBase
{
	private static readonly AccessTools.FieldRef<PartContainer, List<BuildingPart>> ContainerParts = AccessTools.FieldRefAccess<PartContainer, List<BuildingPart>>("parts");

	private BushWheelPart wheel;

	private Toggle tires;

	private Toggle brakes;

	private Toggle steering;

	private TMP_Text status;

	private TMP_Text lengthReadout;

	private bool shownMirrorMode;

	private int shownCoins;

	private static int WalletCoins
	{
		get
		{
			if (!Singleton<MoneyManager>.Instance)
			{
				return 0;
			}
			return Mathf.RoundToInt(Singleton<MoneyManager>.Instance.money);
		}
	}

	internal PartPlacer Placer { get; set; }

	internal static GameObject CreateTemplate(Transform storage)
	{
		GameObject gameObject = new GameObject("Bush gear settings", typeof(RectTransform), typeof(BushTireSettings));
		gameObject.transform.SetParent(storage, worldPositionStays: false);
		return gameObject;
	}

	public override void SelectPart(PlanePart part)
	{
		wheel = part.GetComponent<BushWheelPart>();
		float num = 3f;
		if (!wheel.IsTailwheel)
		{
			tires = WorkshopSettingsUi.Checkbox(transform, "Balloon tires", num, SetTire);
			num += 41f;
			brakes = WorkshopSettingsUi.Checkbox(transform, "Upgraded brakes", num, SetBrakes);
			num += 41f;
		}
		steering = WorkshopSettingsUi.Checkbox(transform, "Rudder steering", num, SetSteering);
		num += 41f;
		if (wheel.SupportsLength)
		{
			lengthReadout = WorkshopSettingsUi.Label(transform, "", num, 25f, detail: true);
			num += 25f;
		}
		status = WorkshopSettingsUi.Label(transform, "", num, 46f, detail: true);
		UpdateLabels();
	}

	private void SetTire(bool large)
	{
		BushWheelPart bushWheelPart = FindMatchingWheel();
		if (CanChangeSettings(bushWheelPart) && (!large || CampaignProgress.CanFitFarmGear))
		{
			wheel.SetLarge(large);
			if ((bool)bushWheelPart)
			{
				bushWheelPart.SetLarge(large);
			}
			SettingsChanged();
		}
	}

	private void SetSteering(bool enabled)
	{
		BushWheelPart bushWheelPart = FindMatchingWheel();
		if (CanChangeSettings(bushWheelPart))
		{
			wheel.SetSteerable(enabled);
			if ((bool)bushWheelPart)
			{
				bushWheelPart.SetSteerable(enabled);
			}
			SettingsChanged();
		}
	}

	private static int BrakeCost(BushWheelPart gear, bool fitted)
	{
		if (!gear || !gear.Part.hasBeenPlaced || gear.UpgradedBrakes == fitted)
		{
			return 0;
		}
		if (!fitted)
		{
			return -20;
		}
		return 20;
	}

	private static bool CanPayForBrakes(int cost)
	{
		if ((bool)Singleton<GameManager>.Instance)
		{
			if (!Singleton<GameManager>.Instance.gameModeData.creativeMode)
			{
				if ((bool)Singleton<MoneyManager>.Instance)
				{
					if (cost > 0)
					{
						return Singleton<MoneyManager>.Instance.HasEnoughMoney(cost);
					}
					return true;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	private void SetBrakes(bool fitted)
	{
		BushWheelPart bushWheelPart = FindMatchingWheel();
		int num = BrakeCost(wheel, fitted) + BrakeCost(bushWheelPart, fitted);
		if (!CanChangeSettings(bushWheelPart) || (fitted && !CampaignProgress.CanFitFarmGear) || !CanPayForBrakes(num))
		{
			UpdateLabels();
			return;
		}
		if ((bool)Singleton<MoneyManager>.Instance && num != 0)
		{
			Singleton<MoneyManager>.Instance.ChangeMoneyAmount(-num);
		}
		wheel.SetUpgradedBrakes(fitted);
		if ((bool)bushWheelPart)
		{
			bushWheelPart.SetUpgradedBrakes(fitted);
		}
		SettingsChanged();
	}

	private BushWheelPart FindMatchingWheel()
	{
		return FindMatchingWheel(Placer, wheel);
	}

	internal static BushWheelPart FindMatchingWheel(PartPlacer Placer, BushWheelPart wheel)
	{
		if (!Placer || !PartPlacer.mirrorMode || wheel.IsTailwheel || Placer.partContainer == null || Placer.symmetryPlane == null)
		{
			return null;
		}
		SymmetryPlane symmetryPlane = Placer.symmetryPlane;
		Vector3 mirroredPosition = symmetryPlane.GetMirroredPosition(wheel.Part.transform.position);
		bool flag = symmetryPlane.DistanceFromPlane(wheel.Part.transform.position) > 0f;
		float num = 0.0144f;
		BushWheelPart result = null;
		foreach (BuildingPart item in ContainerParts(Placer.partContainer))
		{
			if (!item || item == wheel.Part || symmetryPlane.DistanceFromPlane(item.transform.position) > 0f == flag)
			{
				continue;
			}
			float sqrMagnitude = (item.transform.position - mirroredPosition).sqrMagnitude;
			if (!(sqrMagnitude >= num))
			{
				BushWheelPart componentInChildren = item.GetComponentInChildren<BushWheelPart>();
				if ((bool)componentInChildren && componentInChildren.PartId == wheel.PartId)
				{
					result = componentInChildren;
					num = sqrMagnitude;
				}
			}
		}
		return result;
	}

	private bool CanChangeSettings(BushWheelPart matching)
	{
		if (!wheel.LegacyFitted)
		{
			if ((bool)matching)
			{
				return !matching.LegacyFitted;
			}
			return true;
		}
		return false;
	}

	private void SettingsChanged()
	{
		PlaneStorage instance = Singleton<PlaneStorage>.Instance;
		if ((bool)instance)
		{
			instance.UpdateHistory();
		}
		UpdateLabels();
	}

	private void UpdateLabels()
	{
		BushWheelPart bushWheelPart = FindMatchingWheel();
		bool flag = CanChangeSettings(bushWheelPart);
		bool canFitFarmGear = CampaignProgress.CanFitFarmGear;
		shownMirrorMode = PartPlacer.mirrorMode;
		shownCoins = WalletCoins;
		if ((bool)tires)
		{
			WorkshopSettingsUi.SetCheckbox(tires, wheel.Large, flag && (wheel.Large | canFitFarmGear));
		}
		WorkshopSettingsUi.SetCheckbox(steering, wheel.Steerable, flag);
		int num = BrakeCost(wheel, !wheel.UpgradedBrakes) + BrakeCost(bushWheelPart, !wheel.UpgradedBrakes);
		if ((bool)brakes)
		{
			WorkshopSettingsUi.SetCheckbox(brakes, wheel.UpgradedBrakes, flag && (wheel.UpgradedBrakes | canFitFarmGear) && CanPayForBrakes(num));
		}
		TMP_Text tMP_Text = status;
		string text;
		if (flag)
		{
			if ((bool)brakes && !canFitFarmGear && (!wheel.Large || !wheel.UpgradedBrakes))
			{
				text = "Farm Gear Fit Check unlocks balloon tires and brakes.";
			}
			else if ((bool)brakes && (bool)Singleton<GameManager>.Instance && !Singleton<GameManager>.Instance.gameModeData.creativeMode && num != 0)
			{
				text = ((num > 0) ? $"Fit for {num} coins. Hold B to brake." : $"Remove for a refund of {-num} coins.");
			}
			else
			{
				text = (brakes ? "Hold B to brake during rollout." : "");
			}
		}
		else
		{
			text = "Remove the attached tire to change settings.";
		}
		tMP_Text.text = text;
		float num2 = ((status.text.Length == 0) ? 0f : (Mathf.Ceil(status.GetPreferredValues(status.text, status.rectTransform.sizeDelta.x, 0f).y) + 4f));
		status.rectTransform.sizeDelta = new Vector2(status.rectTransform.sizeDelta.x, num2);
		float y = 0f - status.rectTransform.anchoredPosition.y + num2;
		((RectTransform)transform).sizeDelta = new Vector2(256f, y);
	}

	private void LateUpdate()
	{
		if ((bool)wheel && (bool)brakes && (shownMirrorMode != PartPlacer.mirrorMode || shownCoins != WalletCoins))
		{
			UpdateLabels();
		}
		if ((bool)wheel && (bool)lengthReadout)
		{
			lengthReadout.text = $"Strut length  {wheel.LengthPercent}%";
		}
	}

	internal void RefreshMirrorSettings()
	{
		UpdateLabels();
	}
}
