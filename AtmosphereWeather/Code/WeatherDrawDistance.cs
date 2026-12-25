using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class WeatherDrawDistance
{
	internal const float MinimumMetres = 4900f;

	internal static void Install(Harmony patches)
	{
		HarmonyMethod transpiler = new HarmonyMethod(typeof(WeatherDrawDistance), "UseFlightDistance");
		patches.Patch(AccessTools.Method(typeof(CameraController), "LateFixedUpdate"), null, null, transpiler);
		patches.Patch(AccessTools.Method(typeof(ChunckManager), "Update"), null, null, transpiler);
		patches.Patch(AccessTools.Method(typeof(CustomFog), "Update"), null, null, transpiler);
	}

	private static float FlightDistance(float nativeDistance)
	{
		if (!Plugin.InFlight)
		{
			return nativeDistance;
		}
		return Mathf.Max(4900f, nativeDistance * (Plugin.LowQuality ? 1.5f : 2f));
	}

	private static IEnumerable<CodeInstruction> UseFlightDistance(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
	{
		FieldInfo field = AccessTools.Field(typeof(GraphicsSettings), "drawDistance");
		MethodInfo read = AccessTools.Method(typeof(WeatherDrawDistance), "FlightDistance");
		List<CodeInstruction> list = instructions.ToList();
		if (Enumerable.Count(list, (CodeInstruction code) => code.LoadsField(field)) != 1)
		{
			throw new InvalidOperationException("Unsupported weather draw distance field in " + __originalMethod.Name);
		}
		foreach (CodeInstruction instruction in list)
		{
			yield return instruction;
			if (instruction.LoadsField(field))
			{
				yield return new CodeInstruction(OpCodes.Call, read);
			}
		}
	}
}
