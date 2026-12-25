using HarmonyLib;

[HarmonyPatch(typeof(PlacementUI), "LateUpdate")]
public static class EnableWingSettings
{
	private static void Prefix(PlacementUI __instance)
	{
		if ((bool)__instance.placer && (bool)__instance.placer.currentSelectedPart)
		{
			Wing componentInChildren = __instance.placer.currentSelectedPart.GetComponentInChildren<Wing>();
			if (FlapsPlugin.Supports(componentInChildren) && !componentInChildren.settingsPrefab)
			{
				componentInChildren.settingsPrefab = FlapsPlugin.FindTemplate();
			}
		}
	}
}
