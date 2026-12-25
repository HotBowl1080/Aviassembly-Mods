using HarmonyLib;

[HarmonyPatch(typeof(SpeedDial), "Start")]
internal static class AttachFlapInstrument
{
	private static void Postfix(SpeedDial __instance)
	{
		if (!__instance.GetComponent<FlapInstrument>())
		{
			__instance.gameObject.AddComponent<FlapInstrument>().Attach(__instance);
		}
	}
}
