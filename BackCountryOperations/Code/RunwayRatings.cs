namespace MachWorks.BackCountryOperations;

internal static class RunwayRatings
{
	internal static bool IsConstructionSite(Airport site)
	{
		switch (site?.id)
		{
		case "Village2DefaultContinentType":
		case "Village3DefaultContinentType":
		case "FarmDefaultContinentType":
		case "LumbercampDefaultContinentType":
			return true;
		default:
			return false;
		}
	}

	internal static bool TryGet(Airport site, out RunwayGrade grade)
	{
		grade = RunwayGrade.Asphalt;
		if (site == null || !OpeningAirfields.IsSupported(Singleton<ContinentManager>.Instance?.worldAsset))
		{
			return false;
		}
		if (IsConstructionSite(site))
		{
			grade = RunwayUpgrades.Stage(site);
			return true;
		}
		switch (site.id)
		{
		case "DefaultBaseDefaultContinentType":
		case "TurbinesDefaultContinentType":
		case "HospitalDefaultContinentType":
		case "RadioTowerDefaultContinentType":
			return true;
		default:
			if (site.airportName != "Valley Strip")
			{
				return false;
			}
			grade = RunwayGrade.Grass;
			return true;
		}
	}

	internal static float Limit(RunwayGrade grade)
	{
		return grade switch
		{
			RunwayGrade.Dirt => 25f, 
			RunwayGrade.Grass => 35f, 
			RunwayGrade.Concrete => 70f, 
			_ => float.PositiveInfinity, 
		};
	}

	internal static float BushLimit(RunwayGrade grade)
	{
		if (grade != RunwayGrade.Dirt && grade != RunwayGrade.Grass)
		{
			return Limit(grade);
		}
		return Limit(grade) * 1.2f;
	}
}
