using System.Collections;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestAirportFinish : MonoBehaviour
{
	private Airport airport;

	private static ManualLogSource logger;

	internal static Harmony Install(ManualLogSource log)
	{
		logger = log;
		Harmony harmony = new Harmony("com.machworks.backcountryoperations.forestsurfaces");
		harmony.Patch(AccessTools.DeclaredMethod(typeof(Chunk), "SpawnAirport"), null, new HarmonyMethod(typeof(ForestAirportFinish), "OnAirportBuilt"));
		return harmony;
	}

	private static void OnAirportBuilt(Chunk __instance)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		if (!instance || !OpeningAirfields.IsSupported(Singleton<ContinentManager>.Instance?.worldAsset))
		{
			return;
		}
		Airport closestAirport = instance.GetClosestAirport(__instance.transform.position);
		string text = closestAirport?.id;
		if (text == null)
		{
			return;
		}
		switch (text.Length)
		{
		case 28:
		{
			char c = text[7];
			if ((uint)c <= 51u)
			{
				switch (c)
				{
				default:
					return;
				case '2':
					if (!(text == "Village2DefaultContinentType"))
					{
						return;
					}
					break;
				case '3':
					if (!(text == "Village3DefaultContinentType"))
					{
						return;
					}
					break;
				}
			}
			else
			{
				if (c == 'l')
				{
					if (!(text == "HospitalDefaultContinentType"))
					{
						return;
					}
					break;
				}
				if (c != 's' || !(text == "TurbinesDefaultContinentType"))
				{
					return;
				}
			}
			Transform transform = __instance.transform.Find(closestAirport.data.airportPrefab.name + "(Clone)");
			if ((bool)transform)
			{
				ForestRunwayLighting.Register(closestAirport, transform);
			}
			return;
		}
		case 30:
			switch (text[0])
			{
			default:
				return;
			case 'R':
				if (!(text == "RadioTowerDefaultContinentType"))
				{
					return;
				}
				break;
			case 'L':
				if (!(text == "LumbercampDefaultContinentType"))
				{
					return;
				}
				break;
			}
			break;
		case 31:
			if (!(text == "DefaultBaseDefaultContinentType"))
			{
				return;
			}
			break;
		case 24:
			if (!(text == "FarmDefaultContinentType"))
			{
				return;
			}
			break;
		default:
			return;
		}
		Transform transform2 = __instance.transform.Find(closestAirport.data.airportPrefab.name + "(Clone)");
		if ((bool)transform2)
		{
			ForestRunwayLighting.Register(closestAirport, transform2);
		}
		if ((bool)transform2 && !transform2.GetComponent<ForestAirportFinish>())
		{
			transform2.gameObject.AddComponent<ForestAirportFinish>().airport = closestAirport;
		}
	}

	private IEnumerator Start()
	{
		yield return null;
		if (airport == null)
		{
			yield break;
		}
		int num = 17;
		string id = airport.id;
		foreach (char c in id)
		{
			num = num * 31 + c;
		}
		ContinentType continentType = Singleton<ContinentManager>.Instance.GetClosestContinent(airport.position)?.continentType;
		Color color = (continentType ? continentType.surfaceColor : new Color(0.47f, 0.48f, 0.31f));
		RunwayGenerator componentInChildren = GetComponentInChildren<RunwayGenerator>();
		if ((bool)componentInChildren)
		{
			if (airport.id != "DefaultBaseDefaultContinentType")
			{
				RegionalRunwayWorks.Paved(airport, componentInChildren);
			}
			StockRunwaySurface.Apply(componentInChildren, airport, num, color);
			StockRunwayVerge.Apply(componentInChildren, airport, num, color);
			ForestServiceApron.Apply(transform, componentInChildren, airport, num);
			SurfaceHandling.Runway(componentInChildren.transform, componentInChildren.runwaySize);
		}
		else
		{
			ForestWorkingStrips.Apply(transform, airport, num, color);
		}
		logger.LogDebug("Prepared forest airfield surfaces for " + airport.id);
	}
}
