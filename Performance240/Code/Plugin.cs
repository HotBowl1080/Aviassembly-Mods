using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Aviassembly.Performance240;

[BepInPlugin("aviassembly.performance240", "Aviassembly Performance 240", "1.0.1")]
[BepInDependency("rylan.aviassembly.atmosphere", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
	public const string Id = "aviassembly.performance240";

	private readonly Harmony patches = new Harmony("aviassembly.performance240");

	private readonly FramePolicy policy = new FramePolicy();

	private readonly FlightBenchmark benchmark = new FlightBenchmark();

	private ConfigEntry<int> target;

	private ConfigEntry<bool> adaptive;

	private ConfigEntry<Key> benchmarkKey;

	private int originalCap;

	private int originalSync;

	private float originalDistance;

	private float appliedDistance;

	private bool ownsDistance;

	private bool running;

	private double previousTime;

	internal static int DetailLevel { get; private set; }

	private void Awake()
	{
		target = Config.Bind("Rendering", "TargetFPS", 240, new ConfigDescription("Foreground frame rate target.", new AcceptableValueRange<int>(30, 500)));
		adaptive = Config.Bind("Rendering", "AdaptiveDetail", defaultValue: true, "Shorten shadow distance and reduce cloud samples after sustained slow frames.");
		benchmarkKey = Config.Bind("Measurements", "BenchmarkKey", Key.F6, "Choose F1 through F12 to record 30 seconds to BepInEx/LogOutput.log. None disables the shortcut.");
		bool value = Config.Bind("Editor", "ThrottleStatReadouts", defaultValue: true, "Update weight, fuel capacity and cargo readouts up to 15 times per second. Restart to change.").Value;
		originalCap = Application.targetFrameRate;
		originalSync = QualitySettings.vSyncCount;
		if (value)
		{
			TryPatch(typeof(PlaneStats), "Update", "StatsPrefix", transpiler: false);
		}
		TryPatch(typeof(CloudMaster), "OnRenderImage", "CloudSamples", transpiler: true);
		try
		{
			SortedMist.Install(patches);
		}
		catch (Exception ex)
		{
			Logger.LogWarning("Skipped legacy fog sorting: " + ex.Message);
		}
		try
		{
			IdleHighlights.Install(patches);
		}
		catch (Exception ex2)
		{
			Logger.LogWarning("Skipped idle highlight optimization: " + ex2.Message);
		}
		running = true;
		SetLimit();
		SceneManager.activeSceneChanged += SceneChanged;
		Logger.LogInfo("Performance 240 ready. Benchmark shortcut: " + benchmarkKey.Value);
	}

	private void TryPatch(Type type, string method, string hook, bool transpiler)
	{
		try
		{
			MethodInfo original = AccessTools.DeclaredMethod(type, method);
			HarmonyMethod harmonyMethod = new HarmonyMethod(typeof(RenderPatches), hook);
			if (transpiler)
			{
				patches.Patch(original, null, null, harmonyMethod);
			}
			else
			{
				patches.Patch(original, harmonyMethod);
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning("Skipped optimization for " + type.Name + "." + method + ": " + ex.Message);
		}
	}

	private void SetLimit()
	{
		if (QualitySettings.vSyncCount != 0)
		{
			QualitySettings.vSyncCount = 0;
		}
		if (Application.targetFrameRate != target.Value)
		{
			Application.targetFrameRate = target.Value;
		}
	}

	private void Update()
	{
		if (!Application.isFocused)
		{
			return;
		}
		double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
		double num = realtimeSinceStartupAsDouble - previousTime;
		bool num2 = previousTime > 0.0 && num > 0.0;
		previousTime = realtimeSinceStartupAsDouble;
		if (num2)
		{
			if (benchmark.Collect(num))
			{
				Logger.LogInfo(benchmark.Report());
			}
			if (policy.Observe(num, target.Value))
			{
				SetLimit();
				int level = (adaptive.Value ? policy.Level : 0);
				ApplyDetail(level);
				if (!adaptive.Value)
				{
					policy.Reset();
				}
			}
		}
		Keyboard current = Keyboard.current;
		Key value = benchmarkKey.Value;
		if (current != null && value >= Key.F1 && value <= Key.F12 && current[value].wasPressedThisFrame)
		{
			benchmark.Start(target.Value);
			Logger.LogInfo("Recording 30 seconds of frame times. Press again to restart.");
		}
	}

	private void ApplyDetail(int level)
	{
		if (level == 0)
		{
			RestoreShadows();
		}
		else
		{
			float shadowDistance = QualitySettings.shadowDistance;
			if (!ownsDistance || shadowDistance != appliedDistance)
			{
				originalDistance = shadowDistance;
			}
			float num = Mathf.Min(originalDistance, (level == 1) ? 100f : 50f);
			if (shadowDistance != num)
			{
				QualitySettings.shadowDistance = num;
			}
			appliedDistance = num;
			ownsDistance = originalDistance != num;
		}
		if (DetailLevel != level)
		{
			Logger.LogInfo("Adaptive detail level " + level);
		}
		DetailLevel = level;
	}

	private void RestoreShadows()
	{
		if (ownsDistance && QualitySettings.shadowDistance == appliedDistance)
		{
			QualitySettings.shadowDistance = originalDistance;
		}
		ownsDistance = false;
	}

	private void SceneChanged(Scene previous, Scene current)
	{
		InterruptMeasurement();
		policy.Reset();
		ApplyDetail(0);
	}

	private void OnApplicationFocus(bool focused)
	{
		InterruptMeasurement();
		policy.ClearWindow();
	}

	private void InterruptMeasurement()
	{
		previousTime = 0.0;
		if (benchmark.Cancel())
		{
			Logger.LogInfo("Benchmark cancelled after a scene or focus change.");
		}
	}

	private void OnDestroy()
	{
		if (running)
		{
			SceneManager.activeSceneChanged -= SceneChanged;
			patches.UnpatchSelf();
			SortedMist.RestoreAll();
			RestoreShadows();
			DetailLevel = 0;
			if (Application.targetFrameRate == target.Value)
			{
				Application.targetFrameRate = originalCap;
			}
			if (QualitySettings.vSyncCount == 0)
			{
				QualitySettings.vSyncCount = originalSync;
			}
		}
	}
}
