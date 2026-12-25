using System.IO;
using HarmonyLib;

[HarmonyPatch(typeof(PlaneStorage), "SaveToStream")]
internal static class SaveWingUpgradeSnapshot
{
	private static void Postfix(PlaneStorage __instance, MemoryStream __result)
	{
		WingUpgradeSaveCodec.Append(__result, WingUpgradePersistence.Capture(__instance));
	}
}
