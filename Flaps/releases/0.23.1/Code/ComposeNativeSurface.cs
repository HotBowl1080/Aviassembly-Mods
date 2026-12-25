using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(WingVisual), "Update")]
internal static class ComposeNativeSurface
{
	private static void Postfix(WingVisual __instance, Vector3 ___localRotation, float ___angle)
	{
		FlapMarker componentInParent = __instance.GetComponentInParent<FlapMarker>();
		if ((bool)componentInParent && componentInParent.NativeSurface != null)
		{
			componentInParent.NativeSurface.NativeUpdated(___localRotation, ___angle, componentInParent, FlapsPlugin.activePlane);
		}
	}
}
