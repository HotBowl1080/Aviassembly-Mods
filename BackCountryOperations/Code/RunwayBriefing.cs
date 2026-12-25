using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class RunwayBriefing
{
	internal static string Load(RunwayGrade grade)
	{
		float num = RunwayRatings.Limit(grade);
		float num2 = RunwayRatings.BushLimit(grade);
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		float num3 = (((bool)instance && instance.FlightModeInitialized) ? RunwayWeight.BearingLoad : 0f);
		if (num3 <= 0f)
		{
			if (float.IsPositiveInfinity(num))
			{
				return "No surface weight limit";
			}
			if (!(num2 > num))
			{
				return $"Surface limit {num:0.#}";
			}
			return $"Standard limit {num:0.#} · Bush mains {num2:0.#}";
		}
		string text;
		if (float.IsPositiveInfinity(num))
		{
			text = $"Runway load {num3:0.0} · No surface weight limit";
		}
		else
		{
			float num4 = RunwayWeight.EffectiveLimit(grade);
			string text2;
			if (num2 > num)
			{
				text2 = ((num4 > num) ? " · bush mains" : " · standard rating");
			}
			else
			{
				text2 = "";
			}
			float num5 = Mathf.Round((num4 - num3) * 10f) / 10f;
			string text3;
			if (num5 > 0f)
			{
				text3 = $"{num5:0.0} below limit";
			}
			else
			{
				text3 = ((num5 < 0f) ? $"{0f - num5:0.0} over limit" : "At surface limit");
			}
			if (num2 > num4)
			{
				text3 += $" · Bush mains {num2:0.#}";
			}
			text = $"Runway load {num3:0.0} / {num4:0.#}{text2}\n{text3}";
		}
		float usedCargoSlots = RunwayWeight.UsedCargoSlots;
		if (usedCargoSlots > 0f)
		{
			float loadedWeight = RunwayWeight.LoadedWeight;
			text += ((loadedWeight < num3) ? $"\nGross weight {loadedWeight:0.0} · Cargo {usedCargoSlots:0.#} space" : $"\nCargo {usedCargoSlots:0.#} space");
		}
		return text;
	}

	internal static string Condition(Airport site)
	{
		if (!OpeningAirfields.CareerOpening || !OpeningAirfields.QuakeDamageActive)
		{
			return "";
		}
		string text = site?.id;
		if (!(text == "HospitalDefaultContinentType"))
		{
			if (text == "TurbinesDefaultContinentType")
			{
				if (!CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair))
				{
					return "Displaced pavement near both ends · clear midfield";
				}
				return "Runway repaired";
			}
			return "";
		}
		if (!HospitalRunwayRepair.Repaired)
		{
			return "Displaced pavement in the touchdown zones";
		}
		return "Runway repaired";
	}

	internal static string Geometry(Airport site)
	{
		if (site?.airportName == "Valley Strip")
		{
			return Geometry(ValleyStrip.SecondEnd - ValleyStrip.FirstEnd, 24f);
		}
		GameObject gameObject = site?.data?.airportPrefab;
		AirportManager instance = Singleton<AirportManager>.Instance;
		if (!gameObject || !instance)
		{
			return "";
		}
		if (!ForestWorkingStrips.TryGetLaneAxes(site, out var along, out var across))
		{
			RunwayGenerator componentInChildren = gameObject.GetComponentInChildren<RunwayGenerator>(includeInactive: true);
			if (!componentInChildren || componentInChildren.runwaySize.x <= 0f || componentInChildren.runwaySize.y <= 0f)
			{
				return "";
			}
			Transform transform = gameObject.transform;
			along = transform.InverseTransformVector(componentInChildren.transform.TransformVector(Vector3.forward * componentInChildren.runwaySize.y));
			across = transform.InverseTransformVector(componentInChildren.transform.TransformVector(Vector3.right * componentInChildren.runwaySize.x));
		}
		Quaternion airportRotation = instance.GetAirportRotation(site);
		return Geometry(airportRotation * along, Vector3.ProjectOnPlane(airportRotation * across, Vector3.up).magnitude);
	}

	private static string Geometry(Vector3 along, float width)
	{
		along.y = 0f;
		float magnitude = along.magnitude;
		if (magnitude <= 0f || width <= 0f)
		{
			return "";
		}
		int num = Mathf.RoundToInt(Mathf.Atan2(along.x, along.z) * 57.29578f + 360f) % 360;
		return $"{magnitude:0} × {width:0} m · {num:000}° / {(num + 180) % 360:000}°";
	}
}
