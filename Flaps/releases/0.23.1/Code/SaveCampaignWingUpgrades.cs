using System.Collections.Generic;
using System.IO;
using HarmonyLib;

[HarmonyPatch(typeof(PersistentStorage), "Save")]
internal static class SaveCampaignWingUpgrades
{
	private static void Postfix(string ___savePath)
	{
		if (!Singleton<PlaneStorage>.Instance)
		{
			return;
		}
		List<WingUpgradeSaveCodec.Record> list = WingUpgradePersistence.Capture(Singleton<PlaneStorage>.Instance);
		if (list.Count == 0)
		{
			return;
		}
		using FileStream destination = new FileStream(___savePath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
		WingUpgradeSaveCodec.Append(destination, list);
	}
}
