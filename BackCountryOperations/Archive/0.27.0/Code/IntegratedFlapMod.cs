using System;
using System.IO;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class IntegratedFlapMod : IDisposable
{
	internal const string PluginId = "com.andrewstack.aviassembly.flaps";

	private const string Resource = "BackCountryOperations.AviassemblyFlaps.dll";

	private readonly Harmony bridge = new Harmony("com.machworks.backcountryoperations.flapcontrols");

	private Component bundledComponent;

	private static Func<int> readStage;

	internal static bool HasSharedControls => readStage != null;

	internal static int Stage => readStage();

	internal static IntegratedFlapMod Install(GameObject host, ManualLogSource log)
	{
		IntegratedFlapMod integratedFlapMod = new IntegratedFlapMod();
		try
		{
			bool flag = Chainloader.PluginInfos.TryGetValue("com.andrewstack.aviassembly.flaps", out var value) && (bool)value.Instance;
			Type type;
			if (flag)
			{
				type = value.Instance.GetType();
			}
			else
			{
				using Stream stream = typeof(IntegratedFlapMod).Assembly.GetManifestResourceStream("BackCountryOperations.AviassemblyFlaps.dll") ?? throw new InvalidOperationException("The bundled Flap Mod resource is missing.");
				using MemoryStream memoryStream = new MemoryStream();
				stream.CopyTo(memoryStream);
				type = Assembly.Load(memoryStream.ToArray()).GetType("FlapsPlugin", throwOnError: true);
				integratedFlapMod.bundledComponent = host.AddComponent(type);
				Patches patchInfo = Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(Wing), "UpdatePart"));
				if (patchInfo == null || !patchInfo.Owners.Contains("com.andrewstack.aviassembly.flaps"))
				{
					throw new InvalidOperationException("The bundled Flap Mod did not initialize its wing physics.");
				}
			}
			MethodInfo methodInfo = AccessTools.PropertyGetter(type, "stage");
			MethodInfo methodInfo2 = AccessTools.PropertyGetter(type, "ShowSelector");
			if (methodInfo != null && methodInfo2 != null)
			{
				integratedFlapMod.bridge.Patch(methodInfo2, null, new HarmonyMethod(typeof(IntegratedFlapMod), "ShowSelectorForBushWings"));
				readStage = (Func<int>)methodInfo.CreateDelegate(typeof(Func<int>));
			}
			log.LogInfo(flag ? "Sharing flap controls with the installed Flap Mod." : "Loaded the bundled Flap Mod for stock wing devices and shared flap controls.");
			return integratedFlapMod;
		}
		catch (Exception arg)
		{
			integratedFlapMod.Dispose();
			log.LogError($"Could not initialize integrated Flap Mod: {arg}");
			return null;
		}
	}

	private static void ShowSelectorForBushWings(PlaneContainer ___activePlane, FlyingUIController ___flightUI, ref bool __result)
	{
		if (!__result && (bool)___activePlane && ___activePlane.FlightModeInitialized && (!___flightUI || !___flightUI.UIOpen))
		{
			__result = BushFlapControls.HasFlapsFor(___activePlane);
		}
	}

	public void Dispose()
	{
		bridge.UnpatchSelf();
		readStage = null;
		if ((bool)bundledComponent)
		{
			new Harmony("com.andrewstack.aviassembly.flaps").UnpatchSelf();
			UnityEngine.Object.Destroy(bundledComponent);
		}
	}
}
