using System;
using System.IO;
using HarmonyLib;

[HarmonyPatch(typeof(PlaneStorage), "Load")]
internal static class LoadWingUpgradeSnapshot
{
	private static void Postfix(PlaneStorage __instance, GameDataReader __0)
	{
		try
		{
			if (WingUpgradeSaveCodec.TryRead(__0.GetStream(), out var records))
			{
				WingUpgradePersistence.Restore(__instance, records);
			}
		}
		catch (Exception ex) when (ex is IOException || ex is InvalidDataException)
		{
			FlapsPlugin.LogDetail("Upgrade save extension was rejected: " + ex.Message);
		}
	}
}
