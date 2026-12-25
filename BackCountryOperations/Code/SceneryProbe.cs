using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class SceneryProbe : IDisposable
{
	[Serializable]
	private sealed class ChunkCapture
	{
		public int schema;

		public string gameVersion;

		public string pluginVersion;

		public bool hasWorldAsset;

		public string worldAsset;

		public int worldVersionStartingFrom;

		public VectorSample chunkOrigin;

		public int decorationCount;

		public DecorationSample[] decorations;
	}

	[Serializable]
	private sealed class DecorationSample
	{
		public string decorationType;

		public VectorSample position;

		public RotationSample rotation;

		public VectorSample scale;

		public string mesh;

		public string distantMesh;

		public bool hasCollider;

		public bool colliderActive;

		public VectorSample colliderMin;

		public VectorSample colliderMax;

		public DecorationSample(Tree tree)
		{
			Transform transform = tree.transform;
			SurfaceDecoration surfaceDecorationType = tree.surfaceDecorationType;
			decorationType = ((surfaceDecorationType != null) ? surfaceDecorationType.name : string.Empty);
			position = new VectorSample(transform.position);
			rotation = new RotationSample(transform.rotation);
			scale = new VectorSample(transform.lossyScale);
			mesh = MeshName(tree.LOD0);
			distantMesh = MeshName(tree.LOD1);
			CapsuleCollider component = tree.GetComponent<CapsuleCollider>();
			hasCollider = component != null;
			if (hasCollider)
			{
				colliderActive = component.enabled && component.gameObject.activeInHierarchy;
				Transform transform2 = component.transform;
				Vector3 lossyScale = transform2.lossyScale;
				float num = Mathf.Abs(lossyScale.x);
				float num2 = Mathf.Abs(lossyScale.y);
				float num3 = Mathf.Abs(lossyScale.z);
				Vector3 vector = Vector3.up;
				float num4 = num2;
				float num5 = Mathf.Max(num, num3);
				switch (component.direction)
				{
				case 0:
					vector = Vector3.right;
					num4 = num;
					num5 = Mathf.Max(num2, num3);
					break;
				case 2:
					vector = Vector3.forward;
					num4 = num3;
					num5 = Mathf.Max(num, num2);
					break;
				}
				float num6 = component.radius * num5;
				float num7 = Mathf.Max(0f, component.height * num4 * 0.5f - num6);
				Vector3 vector2 = transform2.rotation * vector;
				Vector3 vector3 = new Vector3(Mathf.Abs(vector2.x), Mathf.Abs(vector2.y), Mathf.Abs(vector2.z)) * num7 + Vector3.one * num6;
				Vector3 vector4 = transform2.TransformPoint(component.center);
				colliderMin = new VectorSample(vector4 - vector3);
				colliderMax = new VectorSample(vector4 + vector3);
			}
		}

		private static string MeshName(MeshFilter filter)
		{
			Mesh mesh = ((filter != null) ? filter.sharedMesh : null);
			if (!(mesh != null))
			{
				return string.Empty;
			}
			return mesh.name;
		}
	}

	[Serializable]
	private struct VectorSample
	{
		public float x;

		public float y;

		public float z;

		internal VectorSample(Vector3 value)
		{
			x = value.x;
			y = value.y;
			z = value.z;
		}
	}

	[Serializable]
	private struct RotationSample
	{
		public float x;

		public float y;

		public float z;

		public float w;

		internal RotationSample(Quaternion value)
		{
			x = value.x;
			y = value.y;
			z = value.z;
			w = value.w;
		}
	}

	private const string Section = "SceneryProbe";

	private static readonly DataContractJsonSerializer CaptureSerializer = new DataContractJsonSerializer(typeof(ChunkCapture), new DataContractJsonSerializerSettings
	{
		MaxItemsInObjectGraph = int.MaxValue
	});

	private static SceneryProbe active;

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.sceneryprobe");

	private readonly ManualLogSource logger;

	private readonly string directory;

	private readonly bool centerOnStartingAirport;

	private readonly float radius;

	private readonly int limit;

	private Vector2 center;

	private bool centerReady;

	private int written;

	private bool failed;

	private SceneryProbe(ManualLogSource logger, bool centerOnStartingAirport, Vector2 center, float radius, int limit)
	{
		this.logger = logger;
		this.centerOnStartingAirport = centerOnStartingAirport;
		this.center = center;
		centerReady = !centerOnStartingAirport;
		this.radius = radius;
		this.limit = limit;
		directory = Path.Combine(Paths.BepInExRootPath, "BackCountryOperations", "captures", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
	}

	internal static SceneryProbe Start(ConfigFile config, ManualLogSource logger)
	{
		ConfigEntry<bool> configEntry = config.Bind("SceneryProbe", "Enabled", defaultValue: false, "Capture scenery diagnostics. Restart to apply changes in this section.");
		ConfigEntry<bool> configEntry2 = config.Bind("SceneryProbe", "CenterOnStartingAirport", defaultValue: true, "Use the starting airport selected by the game. Turn off to use CenterX and CenterZ.");
		ConfigEntry<float> configEntry3 = config.Bind("SceneryProbe", "CenterX", 0f, "World X of the center of the capture area.");
		ConfigEntry<float> configEntry4 = config.Bind("SceneryProbe", "CenterZ", 0f, "World Z of the center of the capture area.");
		ConfigEntry<float> configEntry5 = config.Bind("SceneryProbe", "Radius", 1000f, "Capture chunk origins within this horizontal distance. Set a positive value up to 20000.");
		ConfigEntry<int> configEntry6 = config.Bind("SceneryProbe", "MaxCaptures", 64, new ConfigDescription("Maximum chunk snapshots per launch.", new AcceptableValueRange<int>(1, 256)));
		if (!configEntry.Value)
		{
			return null;
		}
		if (!IsFinite(configEntry3.Value) || !IsFinite(configEntry4.Value) || !IsFinite(configEntry5.Value) || configEntry5.Value <= 0f || configEntry5.Value > 20000f)
		{
			logger.LogWarning("Scenery capture requires finite coordinates and a radius greater than zero and at most 20000.");
			return null;
		}
		SceneryProbe sceneryProbe = new SceneryProbe(logger, configEntry2.Value, new Vector2(configEntry3.Value, configEntry4.Value), configEntry5.Value, configEntry6.Value);
		try
		{
			sceneryProbe.PatchPostfix(typeof(Chunk), "NewSurfaceDecor", "AfterDecorations");
			if (sceneryProbe.centerOnStartingAirport)
			{
				sceneryProbe.PatchPostfix(typeof(AirportManager), "SetInitialAirport", "AfterInitialAirport");
			}
			active = sceneryProbe;
			logger.LogInfo("Scenery capture enabled. Matching snapshots will be saved to " + sceneryProbe.directory);
			return sceneryProbe;
		}
		catch (Exception arg)
		{
			sceneryProbe.Dispose();
			logger.LogWarning($"Scenery capture could not start: {arg}");
			return null;
		}
	}

	private void PatchPostfix(Type type, string method, string postfix)
	{
		MethodInfo methodInfo = AccessTools.DeclaredMethod(type, method, Type.EmptyTypes);
		if (methodInfo == null)
		{
			throw new MissingMethodException(type.FullName, method);
		}
		harmony.Patch(methodInfo, null, new HarmonyMethod(AccessTools.DeclaredMethod(typeof(SceneryProbe), postfix)));
	}

	public void Dispose()
	{
		if (active == this)
		{
			active = null;
		}
		try
		{
			harmony.UnpatchSelf();
		}
		catch (Exception arg)
		{
			logger.LogWarning($"Could not detach scenery diagnostics: {arg}");
		}
	}

	private static bool IsFinite(float value)
	{
		if (!float.IsNaN(value))
		{
			return !float.IsInfinity(value);
		}
		return false;
	}

	private static void AfterDecorations(Vector3 ___position, List<Tree> ___trees)
	{
		active?.Capture(___position, ___trees);
	}

	private static void AfterInitialAirport(AirportManager __instance)
	{
		active?.SelectStartingAirport(__instance);
	}

	private void SelectStartingAirport(AirportManager airportManager)
	{
		centerReady = false;
		for (int num = airportManager.airports.Count - 1; num >= 0; num--)
		{
			Airport airport = airportManager.airports[num];
			if (!(airport?.data == null) && airport.data.initialSpawnAirport)
			{
				Vector3 position = airport.position;
				center = new Vector2(position.x, position.z);
				centerReady = true;
				logger.LogInfo($"Scenery capture centered on {airport.airportName} at {position}.");
				break;
			}
		}
	}

	private void Capture(Vector3 origin, List<Tree> trees)
	{
		if (!centerReady || failed || written >= limit)
		{
			return;
		}
		float num = origin.x - center.x;
		float num2 = origin.z - center.y;
		if (num * num + num2 * num2 > radius * radius)
		{
			return;
		}
		try
		{
			ContinentManager continentManager = UnityEngine.Object.FindFirstObjectByType<ContinentManager>();
			WorldAsset worldAsset = ((continentManager != null) ? continentManager.worldAsset : null);
			List<DecorationSample> list = new List<DecorationSample>(trees.Count);
			foreach (Tree tree in trees)
			{
				if (tree != null)
				{
					list.Add(new DecorationSample(tree));
				}
			}
			ChunkCapture graph = new ChunkCapture
			{
				schema = 2,
				gameVersion = Application.version,
				pluginVersion = "0.30.0",
				hasWorldAsset = (worldAsset != null),
				worldAsset = ((worldAsset != null) ? worldAsset.name : string.Empty),
				worldVersionStartingFrom = ((worldAsset != null) ? worldAsset.versionStartingFrom : (-1)),
				chunkOrigin = new VectorSample(origin),
				decorationCount = list.Count,
				decorations = list.ToArray()
			};
			Directory.CreateDirectory(directory);
			string text = Path.Combine(directory, $"{written + 1:D4}.json");
			using (FileStream stream = File.Create(text + ".tmp"))
			{
				CaptureSerializer.WriteObject((Stream)stream, (object)graph);
			}
			File.Move(text + ".tmp", text);
			written++;
			if (written == limit)
			{
				logger.LogInfo($"Scenery capture reached its per-launch limit of {limit} snapshots.");
			}
		}
		catch (Exception arg)
		{
			failed = true;
			logger.LogWarning($"Scenery capture stopped for this launch: {arg}");
		}
	}
}
