using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class WetRunwayPhysics
{
	private static readonly List<RunwayGenerator> runways = new List<RunwayGenerator>();

	private static RunwayGenerator lastRunway;

	private static Collider lastCollider;

	private static bool lastTerrain;

	private static string saveFile;

	private static Harmony patches;

	private static float wetness;

	public static bool Ready { get; private set; }

	public static float Wetness
	{
		get
		{
			GameManager instance = Singleton<GameManager>.Instance;
			string b = (instance ? instance.currentSaveFile : null);
			if (!string.Equals(saveFile, b, StringComparison.Ordinal))
			{
				wetness = 0f;
				saveFile = b;
			}
			return wetness;
		}
	}

	public static string Condition
	{
		get
		{
			float num = Wetness;
			if (!(num >= 0.55f))
			{
				if (!(num > 0.025f))
				{
					return "Dry";
				}
				return "Damp";
			}
			return "Wet";
		}
	}

	public static float AdvanceWetness(float current, float rain, float seconds)
	{
		rain = Mathf.Clamp01(rain);
		float num = ((rain > current) ? (rain / 36f) : ((1f - rain) / 120f));
		return Mathf.MoveTowards(Mathf.Clamp01(current), rain, num * Mathf.Max(0f, seconds));
	}

	public static void Tick(float rain, float seconds)
	{
		if (Ready)
		{
			wetness = AdvanceWetness(Wetness, rain, seconds);
		}
	}

	public static Vector2 GripFactors(float wetness, float planarSpeed)
	{
		float t = Mathf.InverseLerp(1f, 8f, planarSpeed);
		float num = Mathf.Clamp01(wetness) * Mathf.SmoothStep(0f, 1f, t);
		return new Vector2(1f - 0.16f * num, 1f - 0.11f * num);
	}

	private static void TrackRunway(RunwayGenerator __instance)
	{
		if (!runways.Contains(__instance))
		{
			runways.Add(__instance);
		}
	}

	private static bool InsideStrip(RunwayGenerator strip, Vector3 point)
	{
		Vector3 vector = strip.transform.InverseTransformPoint(point);
		if (Mathf.Abs(vector.x) <= strip.runwaySize.x * 0.5f && Mathf.Abs(vector.z) <= strip.runwaySize.y * 0.5f)
		{
			return Mathf.Abs(vector.y) <= 1f;
		}
		return false;
	}

	public static bool IsRunwayContact(RaycastHit hit)
	{
		Collider collider = hit.collider;
		if (!collider || hit.normal.y < 0.85f || collider.isTrigger || (bool)collider.attachedRigidbody)
		{
			return false;
		}
		if (collider != lastCollider)
		{
			lastCollider = collider;
			lastTerrain = collider is MeshCollider && collider.GetComponent<Terrain>() != null;
		}
		if (!lastTerrain)
		{
			return false;
		}
		Vector3 point = hit.point;
		if ((bool)lastRunway && lastRunway.gameObject.activeInHierarchy && InsideStrip(lastRunway, point))
		{
			return true;
		}
		for (int num = runways.Count - 1; num >= 0; num--)
		{
			RunwayGenerator runwayGenerator = runways[num];
			if (!runwayGenerator)
			{
				runways.RemoveAt(num);
			}
			else if (runwayGenerator != lastRunway && runwayGenerator.gameObject.activeInHierarchy && InsideStrip(runwayGenerator, point))
			{
				lastRunway = runwayGenerator;
				return true;
			}
		}
		return false;
	}

	public static Vector2 ContactFactors(RaycastHit hit, Vector3 velocity)
	{
		if (!Ready || wetness <= 0f || velocity.sqrMagnitude <= 1f || !Plugin.InFlight)
		{
			return Vector2.one;
		}
		float num = Wetness;
		if (num <= 0f || !IsRunwayContact(hit))
		{
			return Vector2.one;
		}
		return GripFactors(num, Vector3.ProjectOnPlane(velocity, hit.normal).magnitude);
	}

	private static void RecordWheelContact(Rigidbody body, RaycastHit hit)
	{
		WindPhysics.WheelContact(body);
		Plugin instance = Plugin.Instance;
		if (instance != null && instance.LandingScoring.Value)
		{
			instance.Landings.WheelContact(body, hit);
		}
	}

	public static void Install()
	{
		if (Ready)
		{
			return;
		}
		patches = new Harmony("rylan.aviassembly.atmosphere.wetrunway");
		try
		{
			patches.Patch(AccessTools.Method(typeof(RunwayGenerator), "Awake"), null, new HarmonyMethod(typeof(WetRunwayPhysics), "TrackRunway"));
			patches.Patch(AccessTools.Method(typeof(Wheel), "FixedUpdate"), null, null, new HarmonyMethod(typeof(WetRunwayPhysics), "ScaleWheelGrip"));
			RunwayGenerator[] array = UnityEngine.Object.FindObjectsByType<RunwayGenerator>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				TrackRunway(array[i]);
			}
			Ready = true;
		}
		catch
		{
			Uninstall();
			throw;
		}
	}

	public static void Uninstall()
	{
		Ready = false;
		patches?.UnpatchSelf();
		patches = null;
		runways.Clear();
		lastRunway = null;
		lastCollider = null;
		saveFile = null;
		wetness = 0f;
	}

	private static IEnumerable<CodeInstruction> ScaleWheelGrip(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
	{
		int hitLocal = -1;
		foreach (LocalVariableInfo localVariable in __originalMethod.GetMethodBody().LocalVariables)
		{
			if (!(localVariable.LocalType != typeof(RaycastHit)))
			{
				if (hitLocal != -1)
				{
					throw new InvalidOperationException("Ambiguous wheel contact local.");
				}
				hitLocal = localVariable.LocalIndex;
			}
		}
		if (hitLocal < 0)
		{
			throw new InvalidOperationException("Missing wheel contact local.");
		}
		LocalBuilder tempVelocity = generator.DeclareLocal(typeof(Vector3));
		LocalBuilder grip = generator.DeclareLocal(typeof(Vector2));
		MethodInfo pointVelocity = AccessTools.Method(typeof(Rigidbody), "GetPointVelocity");
		FieldInfo traction = AccessTools.Field(typeof(Wheel), "traction");
		FieldInfo maxFriction = AccessTools.Field(typeof(Wheel), "maxFriction");
		MethodInfo min = AccessTools.Method(typeof(Mathf), "Min", new Type[2]
		{
			typeof(float),
			typeof(float)
		});
		MethodInfo recordContact = AccessTools.Method(typeof(WetRunwayPhysics), "RecordWheelContact");
		MethodInfo factors = AccessTools.Method(typeof(WetRunwayPhysics), "ContactFactors");
		FieldInfo lateral = AccessTools.Field(typeof(Vector2), "y");
		FieldInfo longitudinal = AccessTools.Field(typeof(Vector2), "x");
		int contacts = 0;
		int lateralReads = 0;
		int longitudinalReads = 0;
		List<CodeInstruction> code = new List<CodeInstruction>(instructions);
		for (int i = 0; i < code.Count; i++)
		{
			CodeInstruction ins = code[i];
			if (ins.Calls(pointVelocity))
			{
				yield return new CodeInstruction(OpCodes.Stloc, tempVelocity).MoveLabelsFrom(ins);
				yield return new CodeInstruction(OpCodes.Dup);
				yield return new CodeInstruction(OpCodes.Ldloc, (short)hitLocal);
				yield return new CodeInstruction(OpCodes.Call, recordContact);
				yield return new CodeInstruction(OpCodes.Ldloc, tempVelocity);
			}
			yield return ins;
			if (ins.Calls(pointVelocity))
			{
				contacts++;
				yield return new CodeInstruction(OpCodes.Stloc, tempVelocity);
				yield return new CodeInstruction(OpCodes.Ldloc, (short)hitLocal);
				yield return new CodeInstruction(OpCodes.Ldloc, tempVelocity);
				yield return new CodeInstruction(OpCodes.Call, factors);
				yield return new CodeInstruction(OpCodes.Stloc, grip);
				yield return new CodeInstruction(OpCodes.Ldloc, tempVelocity);
			}
			else if (ins.LoadsField(traction))
			{
				lateralReads++;
				yield return new CodeInstruction(OpCodes.Ldloca, grip);
				yield return new CodeInstruction(OpCodes.Ldfld, lateral);
				yield return new CodeInstruction(OpCodes.Mul);
			}
			else if (ins.Calls(min) && i > 0 && code[i - 1].LoadsField(maxFriction))
			{
				longitudinalReads++;
				yield return new CodeInstruction(OpCodes.Ldloca, grip);
				yield return new CodeInstruction(OpCodes.Ldfld, longitudinal);
				yield return new CodeInstruction(OpCodes.Mul);
			}
		}
		if (contacts != 1 || lateralReads != 2 || longitudinalReads != 1)
		{
			throw new InvalidOperationException("Unsupported Wheel.FixedUpdate friction layout.");
		}
	}
}
