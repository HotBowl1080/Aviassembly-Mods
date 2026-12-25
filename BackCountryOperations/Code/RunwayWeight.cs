using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

[DefaultExecutionOrder(12000)]
internal sealed class RunwayWeight : MonoBehaviour
{
	private const float TaxiSpeed = 3f;

	private static Rigidbody wheelBody;

	private static TireSurface wheelLane;

	private static Vector3 wheelNormal;

	private static float wheelLoad;

	private static float wheelStep = float.NegativeInfinity;

	private static PlaneContainer gearPlane;

	private static Wheel[] gear;

	private static float nextGearCheck;

	private static bool bushMains;

	private static RunwayWeight restricted;

	private Vector3 surfaceNormal;

	private float loadedStep;

	private Wheel[] wheels;

	private PlaneContainer aircraft;

	private Rigidbody body;

	private PlaneController controller;

	private Engine[] engines;

	private RunwaySkidContact skid;

	private TireSurface activeLane;

	private Airport field;

	private Airport notifiedField;

	private bool valley;

	private bool notifiedValley;

	private float attemptTime;

	internal static float LoadedWeight
	{
		get
		{
			if (!Singleton<PlaneContainer>.Instance)
			{
				return 0f;
			}
			return (float)Math.Round(Singleton<PlaneContainer>.Instance.GetMass() * 15f, 1);
		}
	}

	internal static float UsedCargoSlots
	{
		get
		{
			if (!Singleton<CargoInventory>.Instance)
			{
				return 0f;
			}
			return Singleton<CargoInventory>.Instance.CurrentVolume;
		}
	}

	internal static float BearingLoad
	{
		get
		{
			PlaneContainer instance = Singleton<PlaneContainer>.Instance;
			if (!instance)
			{
				return 0f;
			}
			CargoInventory instance2 = Singleton<CargoInventory>.Instance;
			float num = (instance2 ? Mathf.Max(0f, instance2.CurrentVolume * 0.1f - instance2.GetCargoMass()) : 0f);
			return (float)Math.Round(instance.GetMass() * 15f + num, 1);
		}
	}

	internal static float EffectiveLimit(RunwayGrade grade)
	{
		if (grade != RunwayGrade.Dirt && grade != RunwayGrade.Grass)
		{
			return RunwayRatings.Limit(grade);
		}
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (!instance || !instance.FlightModeInitialized)
		{
			return RunwayRatings.Limit(grade);
		}
		if (gearPlane != instance || Time.unscaledTime >= nextGearCheck)
		{
			if (gearPlane != instance)
			{
				gearPlane = instance;
				gear = instance.GetComponentsInChildren<Wheel>(includeInactive: true);
			}
			nextGearCheck = Time.unscaledTime + 0.5f;
			bushMains = HasBushMains(instance);
		}
		if (!bushMains)
		{
			return RunwayRatings.Limit(grade);
		}
		return RunwayRatings.BushLimit(grade);
	}

	private static bool HasBushMains(PlaneContainer plane)
	{
		if (gear == null || !plane.TryGetComponent<Rigidbody>(out var component))
		{
			return false;
		}
		Vector3 up = plane.transform.up;
		Vector3 normalized = Vector3.ProjectOnPlane(plane.Forward, up).normalized;
		Vector3 rhs = Vector3.Cross(up, normalized);
		float num = float.PositiveInfinity;
		Wheel[] array = gear;
		foreach (Wheel wheel in array)
		{
			if ((bool)wheel && wheel.isActiveAndEnabled && Mathf.Abs(Vector3.Dot(wheel.transform.position - component.worldCenterOfMass, rhs)) > 0.15f && !BushGroundHandling.IsTailwheel(wheel, wheel.GetComponent<BushWheelPart>()))
			{
				num = Mathf.Min(num, Vector3.Dot(wheel.transform.position, up) - wheel.suspentionLength);
			}
		}
		bool flag = false;
		bool flag2 = false;
		float num2 = float.PositiveInfinity;
		float num3 = float.PositiveInfinity;
		array = gear;
		foreach (Wheel wheel2 in array)
		{
			if (!wheel2 || !wheel2.isActiveAndEnabled || Vector3.Dot(wheel2.transform.position, up) - wheel2.suspentionLength > num + 0.45f)
			{
				continue;
			}
			BushWheelPart component2 = wheel2.GetComponent<BushWheelPart>();
			if (!BushGroundHandling.IsTailwheel(wheel2, component2))
			{
				Vector3 lhs = wheel2.transform.position - component.worldCenterOfMass;
				float num4 = Vector3.Dot(lhs, rhs);
				float num5 = Mathf.Abs(Vector3.Dot(lhs, normalized));
				bool flag3 = (bool)component2 && !component2.IsTailwheel;
				if (num4 < -0.15f && num5 < num2)
				{
					num2 = num5;
					flag = flag3;
				}
				else if (num4 > 0.15f && num5 < num3)
				{
					num3 = num5;
					flag2 = flag3;
				}
			}
		}
		return flag & flag2;
	}

	internal static void OnTire(RaycastHit hit, Wheel wheel)
	{
		float num = wheel.rayUpOffset + wheel.suspentionLength - hit.distance;
		if ((bool)wheel.rb && !(num <= 0f) && SurfaceHandling.TryRunwayContact(hit, out var lane))
		{
			float num2 = num * wheel.suspensionStrenth / Mathf.Max(0.05f, wheel.suspentionLength);
			if (wheelStep != Time.fixedTime || !(wheelBody == wheel.rb) || !(num2 <= wheelLoad))
			{
				wheelBody = wheel.rb;
				wheelLane = lane;
				wheelLoad = num2;
				wheelStep = Time.fixedTime;
				wheelNormal = hit.normal;
			}
		}
	}

	private void FixedUpdate()
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (!instance || !instance.FlightModeInitialized)
		{
			aircraft = (gearPlane = null);
			gear = null;
			return;
		}
		if (aircraft != instance || !body || !controller)
		{
			aircraft = instance;
			body = instance.GetComponent<Rigidbody>();
			controller = instance.GetComponent<PlaneController>();
			engines = null;
			wheels = instance.GetComponentsInChildren<Wheel>();
			if (!instance.TryGetComponent<RunwaySkidContact>(out skid))
			{
				skid = instance.gameObject.AddComponent<RunwaySkidContact>();
			}
			ClearAttempt();
		}
		if (!body || body.isKinematic || !controller || controller.Exploded || !OpeningAirfields.CareerOpening || GameManager.gameMode != GameMode.Flying)
		{
			return;
		}
		TireSurface lane = wheelLane;
		Vector3 up = wheelNormal;
		if ((wheelBody != body || wheelStep != Time.fixedTime || !lane || !lane.isActiveAndEnabled) && !skid.TryGround(body, out lane, out up))
		{
			ClearAttempt();
			return;
		}
		RunwayGrade loadGrade = lane.LoadGrade;
		if (loadGrade == RunwayGrade.Asphalt || Singleton<GameManager>.Instance.Loading)
		{
			ClearAttempt();
			return;
		}
		field = lane.RatedAirport;
		valley = field == null;
		float num = EffectiveLimit(loadGrade);
		float bearingLoad = BearingLoad;
		if (bearingLoad <= num)
		{
			ClearAttempt();
			return;
		}
		restricted = this;
		activeLane = lane;
		surfaceNormal = up;
		loadedStep = Time.fixedTime;
		float fixedDeltaTime = Time.fixedDeltaTime;
		Vector3 vector = Vector3.ProjectOnPlane(body.linearVelocity, up);
		float magnitude = vector.magnitude;
		Vector3 vector2 = body.GetAccumulatedForce(fixedDeltaTime) / body.mass;
		Vector3 vector3 = vector + Vector3.ProjectOnPlane(vector2, up) * fixedDeltaTime;
		float num2 = Mathf.Lerp(2.8f, 5f, Mathf.Clamp01(bearingLoad / num - 1f));
		float num3 = Mathf.Max(3f, magnitude - num2 * fixedDeltaTime);
		if (vector3.sqrMagnitude > num3 * num3)
		{
			body.AddForce((vector3.normalized * num3 - vector3) / fixedDeltaTime, ForceMode.Acceleration);
		}
		if (HasDeparturePower() && !BushGroundHandling.Braking && magnitude < 3.5f)
		{
			attemptTime += fixedDeltaTime;
			if (attemptTime >= 3f && (notifiedField != field || notifiedValley != valley))
			{
				QuestAdditionUI instance2 = Singleton<QuestAdditionUI>.Instance;
				if ((bool)instance2 && !instance2.IsOpen())
				{
					string arg = (valley ? "Valley Strip" : field.airportName);
					instance2.DisplayText($"{arg} ground crew. Your wheels are bogging down. Runway load {bearingLoad:0.0}, limit {num:0.#}. Taxi back and unload cargo to depart.", MessageType.Misc);
					notifiedField = field;
					notifiedValley = valley;
				}
			}
		}
		else
		{
			attemptTime = 0f;
		}
	}

	private bool HasDeparturePower()
	{
		if (engines == null)
		{
			engines = aircraft.GetComponentsInChildren<Engine>();
		}
		Engine[] array = engines;
		foreach (Engine engine in array)
		{
			if ((bool)engine && engine.isActiveAndEnabled && engine.currentThrottle > 0.72f)
			{
				return true;
			}
		}
		return false;
	}

	internal static IEnumerable<CodeInstruction> EngineForces(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo methodInfo = AccessTools.Method(typeof(Rigidbody), "AddForceAtPosition", new Type[3]
		{
			typeof(Vector3),
			typeof(Vector3),
			typeof(ForceMode)
		});
		MethodInfo to = AccessTools.Method(typeof(RunwayWeight), "ApplyThrust");
		return instructions.MethodReplacer(methodInfo, to);
	}

	private static void ApplyThrust(Rigidbody rb, Vector3 thrust, Vector3 origin, ForceMode mode)
	{
		RunwayWeight runwayWeight = restricted;
		if ((bool)runwayWeight && runwayWeight.body == rb && Time.fixedTime - runwayWeight.loadedStep <= Time.fixedDeltaTime * 1.5f)
		{
			float num = Vector3.Dot(thrust, runwayWeight.surfaceNormal);
			if (num > thrust.magnitude * 0.5f && runwayWeight.StillTouching())
			{
				thrust -= runwayWeight.surfaceNormal * num;
			}
		}
		rb.AddForceAtPosition(thrust, origin, mode);
	}

	private bool StillTouching()
	{
		if (!activeLane || !activeLane.isActiveAndEnabled)
		{
			return false;
		}
		Wheel[] array = wheels;
		Vector3 up;
		foreach (Wheel wheel in array)
		{
			if ((bool)wheel && wheel.isActiveAndEnabled)
			{
				up = wheel.transform.TransformVector(Vector3.up);
				Vector3 normalized = up.normalized;
				Vector3 origin = wheel.transform.position + normalized * wheel.rayUpOffset;
				float num = wheel.rayUpOffset + wheel.suspentionLength;
				BushWheelPart component = wheel.GetComponent<BushWheelPart>();
				if ((((bool)component && component.Large) ? component.CastContact(origin, -normalized, out var hit, num, wheel.layerMask) : Physics.Raycast(origin, -normalized, out hit, num, wheel.layerMask, QueryTriggerInteraction.Ignore)) && hit.distance < num && SurfaceHandling.TryRunwayContact(hit, out var lane) && lane == activeLane)
				{
					return true;
				}
			}
		}
		if ((bool)skid && skid.TryGround(body, out var lane2, out up))
		{
			return lane2 == activeLane;
		}
		return false;
	}

	private void ClearAttempt()
	{
		if (restricted == this)
		{
			restricted = null;
		}
		activeLane = null;
		attemptTime = 0f;
		notifiedField = null;
		notifiedValley = false;
	}
}
