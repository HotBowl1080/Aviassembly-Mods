using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class FlightPhysics
{
	private static Harmony harmony;

	public static readonly Dictionary<string, PropulsionKind> Categories = new Dictionary<string, PropulsionKind>(StringComparer.Ordinal)
	{
		{
			"WoodEngine",
			PropulsionKind.PistonProp
		},
		{
			"SmallPropEngine",
			PropulsionKind.PistonProp
		},
		{
			"Engine",
			PropulsionKind.PistonProp
		},
		{
			"HugePropEngine",
			PropulsionKind.TurbineProp
		},
		{
			"TurboProp",
			PropulsionKind.TurbineProp
		},
		{
			"PropfanEngine",
			PropulsionKind.TurbineProp
		},
		{
			"ElectricEngine",
			PropulsionKind.ElectricProp
		},
		{
			"BigElectricEngine",
			PropulsionKind.ElectricProp
		},
		{
			"HelicopterEngine",
			PropulsionKind.CombustionRotor
		},
		{
			"HelicopterEngineSmall",
			PropulsionKind.CombustionRotor
		},
		{
			"JetEngine",
			PropulsionKind.Jet
		},
		{
			"SmallJetEngine",
			PropulsionKind.Jet
		},
		{
			"FighterJetEngine",
			PropulsionKind.Jet
		},
		{
			"RamJet",
			PropulsionKind.Jet
		},
		{
			"RocketEngine",
			PropulsionKind.Rocket
		}
	};

	public static bool Ready { get; private set; }

	public static bool Active
	{
		get
		{
			if (Ready && Plugin.Instance != null)
			{
				return Plugin.InFlight;
			}
			return false;
		}
	}

	public static string PrefabName(Component c)
	{
		return c.name.Replace("(Clone)", "").Trim();
	}

	public static PropulsionKind Category(Engine e)
	{
		if (e.electricEngine)
		{
			if (!e.helicopterRotor)
			{
				return PropulsionKind.ElectricProp;
			}
			return PropulsionKind.ElectricRotor;
		}
		if (!Categories.TryGetValue(PrefabName(e), out var value))
		{
			return PropulsionKind.Unknown;
		}
		return value;
	}

	public static float ThrustRatio(PropulsionKind kind, float density)
	{
		float num = Mathf.Max(0f, density);
		switch (kind)
		{
		case PropulsionKind.PistonProp:
		case PropulsionKind.CombustionRotor:
			return num;
		case PropulsionKind.ElectricProp:
		case PropulsionKind.ElectricRotor:
			return Mathf.Pow(num, 1f / 3f);
		case PropulsionKind.TurbineProp:
			return Mathf.Pow(num, 0.7666667f);
		case PropulsionKind.Jet:
			return Mathf.Pow(num, 0.7f);
		default:
			return 1f;
		}
	}

	public static float Density(Vector3 p)
	{
		if (!Active)
		{
			return 1f;
		}
		AtmosphereModel model = Plugin.Instance.Model;
		return AtmosphereModel.StandardAir(p.y - -9f, model.State.TemperatureOffset).DensityRatio;
	}

	public static float EngineThrust(Engine e)
	{
		return e.thrust * (Active ? ThrustRatio(Category(e), Density(e.transform.position)) : 1f);
	}

	public static float AfterburnerThrust(Engine e)
	{
		return e.afterburnerThrust * (Active ? ThrustRatio(Category(e), Density(e.transform.position)) : 1f);
	}

	public static float HoverThrust(Engine e)
	{
		if (!Active)
		{
			return e.thrust;
		}
		float num = ((e.maxSpeed != null && e.maxSpeed.length > 2) ? e.maxSpeed.Evaluate((e.rb == null) ? 0f : WindPhysics.AirVelocity(e.rb).magnitude) : 1f);
		return Mathf.Max(1E-06f, EngineThrust(e) * e.maxPower * Mathf.Clamp01(1f - e.thrustHandicap) * num);
	}

	public static float LiftCoefficient(Wing w)
	{
		return w.liftForce * Density(w.transform.position);
	}

	public static float DragCoefficient(Wing w)
	{
		return w.dragForce * Density(w.transform.position);
	}

	public static void SetDamping(Rigidbody rb, float value)
	{
		rb.linearDamping = value * Density(rb.position);
		WindPhysics.CompensateDamping(rb, rb.linearDamping);
	}

	public static void Install()
	{
		harmony = new Harmony("rylan.aviassembly.atmosphere.weather.physics");
		try
		{
			Patch(typeof(Engine), "UpdatePart");
			Patch(typeof(PlaneContainer), "UpdateAutoHover");
			Patch(typeof(PlaneContainer), "FixedUpdate");
			string[] array = new string[4] { "ApplyLift", "ApplyDrag", "GetMaxLiftForce", "GetDragForce" };
			foreach (string method in array)
			{
				Patch(typeof(Wing), method);
			}
			harmony.Patch(AccessTools.Method(typeof(Wing), "GetLiftForce", new Type[3]
			{
				typeof(float),
				typeof(float),
				typeof(PlaneContainer)
			}), null, null, new HarmonyMethod(typeof(FlightPhysics), "Transpile"));
			Ready = true;
		}
		catch
		{
			Ready = false;
			harmony.UnpatchSelf();
			throw;
		}
	}

	private static void Patch(Type t, string method)
	{
		harmony.Patch(AccessTools.Method(t, method), null, null, new HarmonyMethod(typeof(FlightPhysics), "Transpile"));
	}

	public static void Uninstall()
	{
		Ready = false;
		harmony?.UnpatchSelf();
	}

	private static MethodInfo Helper(string n)
	{
		return AccessTools.Method(typeof(FlightPhysics), n);
	}

	public static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
	{
		List<CodeInstruction> list = new List<CodeInstruction>(instructions);
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		foreach (CodeInstruction item in list)
		{
			if (item.opcode == OpCodes.Ldfld && item.operand is FieldInfo fieldInfo)
			{
				string text = null;
				if (fieldInfo.DeclaringType == typeof(Wing) && fieldInfo.Name == "liftForce")
				{
					text = "LiftCoefficient";
					num++;
				}
				if (fieldInfo.DeclaringType == typeof(Wing) && fieldInfo.Name == "dragForce")
				{
					text = "DragCoefficient";
					num2++;
				}
				if (fieldInfo.DeclaringType == typeof(Engine) && fieldInfo.Name == "thrust")
				{
					text = ((__originalMethod.Name == "UpdateAutoHover") ? "HoverThrust" : "EngineThrust");
					num3++;
				}
				if (fieldInfo.DeclaringType == typeof(Engine) && fieldInfo.Name == "afterburnerThrust")
				{
					text = "AfterburnerThrust";
					num4++;
				}
				if (text != null)
				{
					item.opcode = OpCodes.Call;
					item.operand = Helper(text);
				}
			}
			if (item.Calls(AccessTools.PropertySetter(typeof(Rigidbody), "linearDamping")))
			{
				item.opcode = OpCodes.Call;
				item.operand = Helper("SetDamping");
				num5++;
			}
		}
		bool num6;
		switch (__originalMethod.Name)
		{
		default:
			num6 = num == 1;
			goto IL_024b;
		case "ApplyDrag":
		case "GetDragForce":
			num6 = num2 == 1;
			goto IL_024b;
		case "ApplyLift":
			num6 = num == 2;
			goto IL_024b;
		case "FixedUpdate":
			num6 = num5 == 1;
			goto IL_024b;
		case "UpdateAutoHover":
			num6 = num3 == 3;
			goto IL_024b;
		case "UpdatePart":
			{
				if (num3 == 2)
				{
					num6 = num4 == 1;
					goto IL_024b;
				}
				goto IL_0250;
			}
			IL_0250:
			throw new InvalidOperationException("Unsupported atmosphere patch layout: " + __originalMethod?.ToString() + " counts " + num + "," + num2 + "," + num3 + "," + num4 + "," + num5);
			IL_024b:
			if (num6)
			{
				return list;
			}
			goto IL_0250;
		}
	}
}
