using System;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Performance240;

internal static class IdleHighlights
{
	private sealed class State
	{
		internal bool Idle;
	}

	private static readonly ConditionalWeakTable<HighlightRenderer, State> states = new ConditionalWeakTable<HighlightRenderer, State>();

	private static readonly ConditionalWeakTable<HighlightRenderer, State>.CreateValueCallback makeState = (HighlightRenderer _) => new State();

	internal static void Install(Harmony patches)
	{
		Type typeFromHandle = typeof(HighlightRenderer);
		MethodInfo original = AccessTools.DeclaredMethod(typeFromHandle, "OnPreRender");
		MethodInfo original2 = AccessTools.DeclaredMethod(typeFromHandle, "OnRenderImage");
		patches.Patch(original2, new HarmonyMethod(typeof(IdleHighlights), "Compose"));
		try
		{
			patches.Patch(original, new HarmonyMethod(typeof(IdleHighlights), "Prepare"));
		}
		catch
		{
			patches.Unpatch(original2, HarmonyPatchType.Prefix, "aviassembly.performance240");
			throw;
		}
	}

	private static bool Prepare(HighlightRenderer __instance, IList ___outlineObjects, IList ___highlightObjects, IList ___addedOutlineParts, IList ___addedHighlightParts, CommandBuffer ___commandBuffer)
	{
		State value = states.GetValue(__instance, makeState);
		value.Idle = ___commandBuffer != null && ___outlineObjects.Count == 0 && ___highlightObjects.Count == 0 && ___addedOutlineParts.Count == 0 && ___addedHighlightParts.Count == 0;
		if (value.Idle)
		{
			___commandBuffer.Clear();
		}
		return !value.Idle;
	}

	private static bool Compose(HighlightRenderer __instance, RenderTexture __0, RenderTexture __1)
	{
		if (!states.TryGetValue(__instance, out var value) || !value.Idle)
		{
			return true;
		}
		Graphics.Blit(__0, __1);
		return false;
	}
}
