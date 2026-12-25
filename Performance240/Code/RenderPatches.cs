using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Performance240;

internal static class RenderPatches
{
	private sealed class Clock
	{
		internal double Next;
	}

	private static readonly ConditionalWeakTable<PlaneStats, Clock> stats = new ConditionalWeakTable<PlaneStats, Clock>();

	private static readonly ConditionalWeakTable<PlaneStats, Clock>.CreateValueCallback makeClock = (PlaneStats _) => new Clock();

	internal static bool StatsPrefix(PlaneStats __instance)
	{
		Clock value = stats.GetValue(__instance, makeClock);
		double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
		if (realtimeSinceStartupAsDouble < value.Next)
		{
			return false;
		}
		value.Next = realtimeSinceStartupAsDouble + 1.0 / 15.0;
		return true;
	}

	internal static IEnumerable<CodeInstruction> CloudSamples(IEnumerable<CodeInstruction> instructions)
	{
		FieldInfo steps = AccessTools.Field(typeof(CloudMaster), "NumSteps");
		FieldInfo light = AccessTools.Field(typeof(CloudMaster), "LightSamples");
		MethodInfo scale = AccessTools.Method(typeof(RenderPatches), "ScaleSamples");
		int scaled = 0;
		foreach (CodeInstruction instruction in instructions)
		{
			yield return instruction;
			if (instruction.LoadsField(steps) || instruction.LoadsField(light))
			{
				yield return new CodeInstruction(OpCodes.Call, scale);
				scaled++;
			}
		}
		if (scaled != 2)
		{
			throw new InvalidOperationException("Unexpected cloud renderer layout");
		}
	}

	internal static int ScaleSamples(int samples)
	{
		int detailLevel = Plugin.DetailLevel;
		if (detailLevel == 0 || samples <= 1)
		{
			return samples;
		}
		if (detailLevel != 1)
		{
			return samples - samples / 2;
		}
		return samples - samples / 4;
	}
}
