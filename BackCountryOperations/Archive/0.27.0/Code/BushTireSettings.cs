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

	private Toggle steering;

	private TMP_Text status;

	private TMP_Text lengthReadout;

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
		if (CanChangeSettings(bushWheelPart) && (!large || CampaignProgress.CanFitBalloon))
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
		bool flag = CanChangeSettings(FindMatchingWheel());
		bool canFitBalloon = CampaignProgress.CanFitBalloon;
		if ((bool)tires)
		{
			WorkshopSettingsUi.SetCheckbox(tires, wheel.Large, flag && (wheel.Large | canFitBalloon));
		}
		WorkshopSettingsUi.SetCheckbox(steering, wheel.Steerable, flag);
		TMP_Text tMP_Text = status;
		string text;
		if (flag)
		{
			text = (((bool)tires && !wheel.Large && !canFitBalloon) ? "Complete Gear Fit Check at The Farm to fit balloon tires." : "");
		}
		else
		{
			text = "Remove the attached tire to change settings.";
		}
		tMP_Text.text = text;
		float y = 0f - status.rectTransform.anchoredPosition.y + ((status.text.Length == 0) ? 0f : 46f);
		((RectTransform)transform).sizeDelta = new Vector2(256f, y);
	}

	private void LateUpdate()
	{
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
