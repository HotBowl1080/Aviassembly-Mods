using System.Collections.Generic;

internal static class WingUpgradeMirroring
{
	internal static List<WingUpgrades> Group(WingUpgrades primary, PartPlacer placer)
	{
		List<WingUpgrades> list = new List<WingUpgrades> { primary };
		if (!primary || !placer || !PartPlacer.mirrorMode)
		{
			return list;
		}
		BuildingPart buildingPart = placer.GetMirrorPart(primary.Part);
		if (!buildingPart && placer.currentSelectedPart == primary.Part)
		{
			buildingPart = placer.currentMirrorPart;
		}
		if (!buildingPart || buildingPart == primary.Part || !buildingPart.gameObject.activeInHierarchy)
		{
			return list;
		}
		Wing componentInChildren = buildingPart.GetComponentInChildren<Wing>(includeInactive: true);
		if (FlapsPlugin.Supports(componentInChildren) && FlapsPlugin.SupportsSpoilers(componentInChildren) == FlapsPlugin.SupportsSpoilers(primary.Wing))
		{
			WingUpgrades wingUpgrades = WingUpgrades.Ensure(componentInChildren);
			if (wingUpgrades != primary)
			{
				list.Add(wingUpgrades);
			}
		}
		return list;
	}
}
