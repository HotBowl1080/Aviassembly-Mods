using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class SurfaceHandling : IDisposable
{
	private const int WorldLayer = 6;

	internal const int WorldMask = 64;

	private readonly Harmony hooks = new Harmony("com.machworks.backcountryoperations.tires");

	private static Collider lastGround;

	private static bool lastIsGround;

	private static bool ready;

	private static readonly List<TireSurface> Regions = new List<TireSurface>();

	internal static void Register(TireSurface surface, bool active)
	{
		if (active)
		{
			Regions.Add(surface);
		}
		else
		{
			Regions.Remove(surface);
		}
		lastGround = null;
	}

	internal static SurfaceHandling Install(ManualLogSource log)
	{
		SurfaceHandling surfaceHandling = new SurfaceHandling();
		try
		{
			surfaceHandling.hooks.Patch(AccessTools.DeclaredMethod(typeof(Wheel), "FixedUpdate"), null, null, new HarmonyMethod(typeof(SurfaceHandling), "WheelForces")
			{
				priority = 0
			});
			surfaceHandling.hooks.Patch(AccessTools.DeclaredMethod(typeof(Engine), "UpdatePart"), null, null, new HarmonyMethod(typeof(RunwayWeight), "EngineForces"));
			ready = true;
			log.LogInfo("Airfield wheel contact, rolling resistance and directional grip enabled.");
			return surfaceHandling;
		}
		catch (Exception ex)
		{
			surfaceHandling.Dispose();
			log.LogWarning("Could not attach airfield wheel handling: " + ex);
			return null;
		}
	}

	public void Dispose()
	{
		ready = false;
		hooks.UnpatchSelf();
		lastGround = null;
		Regions.Clear();
	}

	internal static void Runway(Transform surface, Vector2 dimensions)
	{
		surface.gameObject.AddComponent<TireSurface>().SetRunway(dimensions);
	}

	internal static void Mesh(GameObject surface, SurfaceKind kind)
	{
		surface.AddComponent<TireSurface>().SetMesh(kind, null, null);
	}

	internal static GameObject Failure(GameObject surface, Transform runway, Vector3 center, PavementFault fault, List<Mesh> meshes)
	{
		surface.AddComponent<TireSurface>().SetMesh(SurfaceKind.FailedAsphalt, null, null);
		GameObject gameObject = new GameObject("Earthquake pavement contact", typeof(MeshCollider));
		gameObject.SetActive(value: false);
		gameObject.layer = 6;
		gameObject.transform.SetParent(runway, worldPositionStays: false);
		gameObject.transform.localPosition = center;
		gameObject.GetComponent<MeshCollider>().sharedMesh = PavementWear.BuildContact(fault, gameObject.name, meshes);
		return gameObject;
	}

	internal static void Gravel(GameObject surface, int columns, int rows, Color[] samples)
	{
		float[] array = new float[columns * rows];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = samples[i].a;
		}
		surface.AddComponent<TireSurface>().SetMesh(SurfaceKind.CompactedGravel, array, null);
	}

	internal static TireSurface BushStrip(GameObject surface, int columns, int rows, float[] coverage, float[] dirt)
	{
		TireSurface tireSurface = surface.AddComponent<TireSurface>();
		tireSurface.SetMesh(SurfaceKind.Grass, coverage, dirt);
		return tireSurface;
	}

	internal static Vector3 Coefficients(SurfaceKind kind)
	{
		return kind switch
		{
			SurfaceKind.FailedAsphalt => new Vector3(1.15f, 0.87f, 0.88f), 
			SurfaceKind.RuttedEarth => new Vector3(1.65f, 0.68f, 0.66f), 
			SurfaceKind.CompactedGravel => new Vector3(1.32f, 0.82f, 0.79f), 
			SurfaceKind.LooseGravel => new Vector3(1.72f, 0.61f, 0.61f), 
			SurfaceKind.Grass => new Vector3(1.36f, 0.77f, 0.75f), 
			SurfaceKind.Dirt => new Vector3(1.55f, 0.69f, 0.68f), 
			SurfaceKind.Concrete => new Vector3(1.025f, 0.98f, 0.97f), 
			_ => Vector3.one, 
		};
	}

	private static bool CanSample(RaycastHit hit)
	{
		Collider collider = hit.collider;
		if (!ready || !collider || collider.isTrigger || (bool)collider.attachedRigidbody || hit.normal.y < 0.72f)
		{
			return false;
		}
		if (collider != lastGround)
		{
			lastGround = collider;
			lastIsGround = (bool)collider.GetComponent<Terrain>() || (bool)collider.GetComponentInParent<RunwayGenerator>() || ForestWorkingStrips.IsSurfaceCollider(collider) || ForestServiceApron.IsSurfaceCollider(collider);
		}
		return lastIsGround;
	}

	internal static Vector3 Contact(RaycastHit hit)
	{
		if (!CanSample(hit))
		{
			return Vector3.one;
		}
		SurfaceKind kind;
		return At(hit.point, out kind);
	}

	internal static bool TryRunwayContact(RaycastHit hit, out TireSurface lane)
	{
		if (CanSample(hit))
		{
			foreach (TireSurface region in Regions)
			{
				if (region.SupportsRunwayContact(hit))
				{
					lane = region;
					return true;
				}
			}
		}
		lane = null;
		return false;
	}

	internal static Vector3 MovingContact(RaycastHit hit, Vector3 velocity)
	{
		if (!CanSample(hit))
		{
			return Vector3.one;
		}
		Vector3 vector = At(hit.point, out var kind);
		if (!Damaged(kind))
		{
			return vector;
		}
		return DamagedGrip(kind, vector, SpeedFactor(Vector3.ProjectOnPlane(velocity, hit.normal).magnitude));
	}

	private static bool Damaged(SurfaceKind kind)
	{
		if (kind != SurfaceKind.FailedAsphalt)
		{
			return kind == SurfaceKind.RuttedEarth;
		}
		return true;
	}

	private static float SpeedFactor(float speed)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 17f, speed));
	}

	private static Vector3 DamagedGrip(SurfaceKind kind, Vector3 factors, float fast)
	{
		Vector3 b = ((kind == SurfaceKind.FailedAsphalt) ? new Vector3(2.05f, 0.37f, 0.39f) : new Vector3(2.28f, 0.38f, 0.4f));
		return Vector3.Lerp(factors, b, fast);
	}

	internal static Vector3 At(Vector3 world, out SurfaceKind kind)
	{
		TireSurface chosen;
		Vector2 rutGradient;
		return Locate(world, out kind, out chosen, out rutGradient);
	}

	private static Vector3 Locate(Vector3 world, out SurfaceKind kind, out TireSurface chosen, out Vector2 rutGradient)
	{
		kind = SurfaceKind.Stock;
		chosen = null;
		rutGradient = Vector2.zero;
		Vector3 result = Vector3.one;
		int num = -1;
		foreach (TireSurface region in Regions)
		{
			if (region.Priority > num && region.TryContact(world, out var surface, out var factors, out var rutGradient2))
			{
				num = region.Priority;
				kind = surface;
				result = factors;
				chosen = region;
				rutGradient = rutGradient2;
			}
		}
		return result;
	}

	private static Vector3 WheelContact(Vector3 velocity, RaycastHit hit, Wheel wheel)
	{
		RunwayWeight.OnTire(hit, wheel);
		if (!CanSample(hit))
		{
			return Vector3.one;
		}
		Vector3 vector = Locate(hit.point, out var kind, out var chosen, out var rutGradient);
		if (!Damaged(kind))
		{
			return vector;
		}
		Vector3 vector2 = Vector3.ProjectOnPlane(velocity, hit.normal);
		float magnitude = vector2.magnitude;
		if (magnitude < 0.5f)
		{
			return vector;
		}
		float num = SpeedFactor(magnitude);
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		float num2 = Mathf.Clamp01(1f - (hit.distance - wheel.rayUpOffset) / Mathf.Max(0.04f, wheel.suspentionLength));
		if ((bool)instance && num2 > 0.001f && (bool)wheel.rb && !wheel.rb.isKinematic)
		{
			Vector3 vector3 = vector2 / magnitude;
			float num3 = Mathf.InverseLerp(1f, 5f, 0f - Vector3.Dot(velocity, hit.normal));
			float num4;
			if (kind == SurfaceKind.RuttedEarth)
			{
				Vector3 vector4 = chosen.transform.InverseTransformVector(vector3);
				num4 = Mathf.Clamp(Vector2.Dot(rutGradient, new Vector2(vector4.x, vector4.z)) * magnitude * Mathf.Lerp(0.21f, 0.82f, num) * (1f + 0.3f * num3), -0.54f, 0.85f);
			}
			else
			{
				num4 = Mathf.Clamp((0f - Vector3.Dot(Vector3.ProjectOnPlane(vector3, Vector3.up).normalized, hit.normal)) * magnitude * 0.46f * num * (1f + 0.3f * num3), -0.36f, 0.6f);
			}
			float num5 = wheel.suspensionStrenth * instance.GravityMultiplier * num2;
			float num6 = Mathf.Lerp(0.04f, (kind == SurfaceKind.RuttedEarth) ? 0.24f : 0.34f, num);
			num6 = (num6 + 0.06f * num3) * Mathf.Clamp01(magnitude / 3f);
			wheel.rb.AddForceAtPosition(num5 * (hit.normal * num4 - vector3 * num6), wheel.transform.position);
		}
		return DamagedGrip(kind, vector, num);
	}

	private static IEnumerable<CodeInstruction> WheelForces(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
	{
		int hit = -1;
		foreach (LocalVariableInfo localVariable in __originalMethod.GetMethodBody().LocalVariables)
		{
			if (localVariable.LocalType == typeof(RaycastHit))
			{
				if (hit >= 0)
				{
					throw new InvalidOperationException("Ambiguous wheel hit.");
				}
				hit = localVariable.LocalIndex;
			}
		}
		if (hit < 0)
		{
			throw new InvalidOperationException("Wheel contact missing.");
		}
		LocalBuilder grip = generator.DeclareLocal(typeof(Vector3));
		MethodInfo velocity = AccessTools.Method(typeof(Rigidbody), "GetPointVelocity");
		FieldInfo traction = AccessTools.Field(typeof(Wheel), "traction");
		FieldInfo cap = AccessTools.Field(typeof(Wheel), "maxFriction");
		MethodInfo min = AccessTools.Method(typeof(Mathf), "Min", new Type[2]
		{
			typeof(float),
			typeof(float)
		});
		MethodInfo contact = AccessTools.Method(typeof(SurfaceHandling), "WheelContact");
		FieldInfo roll = AccessTools.Field(typeof(Vector3), "x");
		FieldInfo lateral = AccessTools.Field(typeof(Vector3), "y");
		int samples = 0;
		int sideReads = 0;
		int forwardReads = 0;
		CodeInstruction last = null;
		foreach (CodeInstruction ins in instructions)
		{
			yield return ins;
			if (ins.Calls(velocity))
			{
				yield return new CodeInstruction(OpCodes.Dup);
				yield return new CodeInstruction(OpCodes.Ldloc, (short)hit);
				yield return new CodeInstruction(OpCodes.Ldarg_0);
				yield return new CodeInstruction(OpCodes.Call, contact);
				yield return new CodeInstruction(OpCodes.Stloc, grip);
				samples++;
			}
			else if (ins.LoadsField(traction) || (ins.Calls(min) && last != null && last.LoadsField(cap)))
			{
				bool side = ins.LoadsField(traction);
				yield return new CodeInstruction(OpCodes.Ldloca, grip);
				yield return new CodeInstruction(OpCodes.Ldfld, side ? lateral : roll);
				yield return new CodeInstruction(OpCodes.Mul);
				if (side)
				{
					sideReads++;
				}
				else
				{
					forwardReads++;
				}
			}
			last = ins;
		}
		if (samples != 1 || sideReads != 2 || forwardReads != 1)
		{
			throw new InvalidOperationException("Unsupported Wheel.FixedUpdate contact layout.");
		}
	}
}
