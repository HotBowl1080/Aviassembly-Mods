using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aviassembly.Atmosphere;

public static class WindPhysics
{
	private static Harmony harmony;

	private static Rigidbody aircraftBody;

	private static Rigidbody contactBody;

	private static PlaneContainer aircraft;

	private static double sampledAt = -1.0;

	private static double contactAt = -1.0;

	private static float exposure;

	public static bool Ready { get; private set; }

	public static Vector3 Wind(Vector3 p)
	{
		if (!Ready || !FlightPhysics.Active)
		{
			return Vector3.zero;
		}
		return Plugin.Instance.Model.WindAt(p, TerrainField.Clearance(p));
	}

	internal static void WheelContact(Rigidbody body)
	{
		contactBody = body;
		contactAt = Time.fixedTimeAsDouble;
	}

	internal static float GroundExposure(float speed)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 12f, speed));
	}

	private static Vector3 EffectiveWind(Rigidbody body, Vector3 point)
	{
		if (!Ready || !FlightPhysics.Active || Plugin.Instance.Model.Calm)
		{
			return Vector3.zero;
		}
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (instance != aircraft || !aircraftBody)
		{
			aircraft = instance;
			aircraftBody = (instance ? instance.GetComponent<Rigidbody>() : null);
			sampledAt = -1.0;
		}
		if (!body || body != aircraftBody)
		{
			return Wind(point);
		}
		double fixedTimeAsDouble = Time.fixedTimeAsDouble;
		if (sampledAt != fixedTimeAsDouble)
		{
			sampledAt = fixedTimeAsDouble;
			Vector3 linearVelocity = body.linearVelocity;
			float num = Mathf.Sqrt(linearVelocity.x * linearVelocity.x + linearVelocity.z * linearVelocity.z);
			bool flag = contactBody == body && fixedTimeAsDouble - contactAt <= (double)Time.fixedDeltaTime * 1.1;
			exposure = ((num < 12f && (flag || instance.IsGrounded())) ? GroundExposure(num) : 1f);
		}
		if (!(exposure > 0f))
		{
			return Vector3.zero;
		}
		return Wind(point) * exposure;
	}

	public static Vector3 AirVelocity(Rigidbody body)
	{
		return body.linearVelocity - EffectiveWind(body, body.position);
	}

	public static Vector3 PointVelocity(Rigidbody body, Vector3 p)
	{
		return body.GetPointVelocity(p) - EffectiveWind(body, p);
	}

	public static Vector3 PlaneVelocity(PlaneContainer plane)
	{
		return plane.GetVelocity() - EffectiveWind((plane == aircraft && (bool)aircraftBody) ? aircraftBody : plane.GetComponent<Rigidbody>(), plane.transform.position);
	}

	public static float PlaneSpeed(PlaneContainer plane)
	{
		return PlaneVelocity(plane).magnitude;
	}

	public static Vector3 ControlVelocity(Rigidbody body)
	{
		PlaneContainer component = body.GetComponent<PlaneContainer>();
		if (!(component != null) || (!component.IsGrounded() && !component.IsInWater()))
		{
			return AirVelocity(body);
		}
		return body.linearVelocity;
	}

	public static void CompensateDamping(Rigidbody body, float damping)
	{
		if (Ready && FlightPhysics.Active)
		{
			float fixedDeltaTime = Time.fixedDeltaTime;
			float num = Mathf.Max(0f, 1f - damping * fixedDeltaTime);
			if (num > 0.001f)
			{
				body.AddForce(EffectiveWind(body, body.position) * ((1f / num - 1f) / fixedDeltaTime), ForceMode.Acceleration);
			}
		}
	}

	public static void Install()
	{
		harmony = new Harmony("rylan.aviassembly.atmosphere.weather.wind");
		try
		{
			Patch(typeof(Wing), "UpdatePart");
			Patch(typeof(Engine), "UpdatePart");
			Patch(typeof(PlaneContainer), "FixedUpdate");
			Patch(typeof(PlaneContainer), "ApplyLiniarDrag");
			string[] array = new string[5] { "FixedUpdate", "UpdateControlls", "PlaneStabilisationForce", "UpdateStabilisationForce", "ApplyMouseSteering" };
			foreach (string name in array)
			{
				Patch(typeof(PlaneController), name);
			}
			Type[] array2 = new Type[2]
			{
				typeof(AirTurbine),
				typeof(Airbreak)
			};
			foreach (Type type in array2)
			{
				Patch(type, "UpdatePart");
				Patch(type, "Update");
			}
			harmony.Patch(AccessTools.Method(typeof(TerrainGenerationManager), "RefreshUseContinents"), null, new HarmonyMethod(typeof(TerrainField), "Clear"));
			SceneManager.sceneLoaded += SceneChanged;
			Ready = true;
		}
		catch
		{
			Ready = false;
			harmony.UnpatchSelf();
			throw;
		}
	}

	private static void Patch(Type type, string name)
	{
		harmony.Patch(AccessTools.Method(type, name), null, null, new HarmonyMethod(typeof(WindPhysics), "Transpile"));
	}

	private static void SceneChanged(Scene scene, LoadSceneMode mode)
	{
		TerrainField.Clear();
	}

	public static void Uninstall()
	{
		Ready = false;
		SceneManager.sceneLoaded -= SceneChanged;
		harmony?.UnpatchSelf();
		TerrainField.Clear();
	}

	private static MethodInfo H(string n)
	{
		return AccessTools.Method(typeof(WindPhysics), n);
	}

	public static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
	{
		List<CodeInstruction> list = new List<CodeInstruction>(instructions);
		Type declaringType = __originalMethod.DeclaringType;
		string name = __originalMethod.Name;
		int num = 0;
		bool flag = declaringType == typeof(Wing);
		bool flag2 = declaringType == typeof(PlaneContainer) && name == "FixedUpdate";
		bool flag3 = declaringType == typeof(PlaneController);
		MethodInfo method;
		string n;
		int num2;
		if (flag)
		{
			method = AccessTools.Method(typeof(Rigidbody), "GetPointVelocity");
			n = "PointVelocity";
			num2 = 1;
		}
		else if (flag2 || declaringType == typeof(Airbreak))
		{
			method = AccessTools.Method(typeof(PlaneContainer), "GetVelocity");
			n = "PlaneVelocity";
			num2 = ((!flag2) ? 1 : 2);
		}
		else if (declaringType == typeof(AirTurbine) || name == "ApplyMouseSteering")
		{
			method = AccessTools.Method(typeof(PlaneContainer), "GetVelocityMagintude");
			n = "PlaneSpeed";
			num2 = 1;
		}
		else
		{
			method = AccessTools.PropertyGetter(typeof(Rigidbody), "linearVelocity");
			n = ((flag3 || name == "ApplyLiniarDrag") ? "ControlVelocity" : "AirVelocity");
			num2 = ((name == "UpdateControlls") ? 3 : ((!flag3 || (!(name == "FixedUpdate") && !(name == "UpdateStabilisationForce"))) ? 1 : 2));
		}
		foreach (CodeInstruction item in list)
		{
			if (item.Calls(method))
			{
				num++;
				if ((!flag2 && (!flag3 || !(name == "FixedUpdate"))) || num <= 1)
				{
					item.opcode = OpCodes.Call;
					item.operand = H(n);
				}
			}
		}
		if (num != num2)
		{
			throw new InvalidOperationException("Unsupported wind patch layout " + __originalMethod?.ToString() + ": " + num + " instead of " + num2);
		}
		return list;
	}
}
