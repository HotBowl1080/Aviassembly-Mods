using HarmonyLib;

[HarmonyPatch(typeof(BuildingPart), "MakeMirrorCopy")]
internal static class CopyWingUpgrades
{
	private static void Postfix(BuildingPart __instance, BuildingPart __result)
	{
		if (!__instance || !__result)
		{
			return;
		}
		Wing[] componentsInChildren = __instance.GetComponentsInChildren<Wing>(includeInactive: true);
		Wing[] componentsInChildren2 = __result.GetComponentsInChildren<Wing>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length && i < componentsInChildren2.Length; i++)
		{
			WingUpgrades component = componentsInChildren[i].GetComponent<WingUpgrades>();
			if ((bool)component && component.Options != WingUpgradeOptions.None && FlapsPlugin.Supports(componentsInChildren2[i]))
			{
				WingUpgrades.Ensure(componentsInChildren2[i]).Restore(component.BasePrice, component.Options);
			}
		}
	}
}
