using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class ForestLightingUpgrades
{
	internal const string CargoName = "Runway Lighting System";

	private const string BaseId = "DefaultBaseDefaultContinentType";

	internal static bool SuppliesAvailable
	{
		get
		{
			if (OpeningAirfields.CareerOpening && CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair))
			{
				return !CampaignProgress.IsDone(ValleyProgress.SpringLighting | ValleyProgress.MaplewoodLighting);
			}
			return false;
		}
	}

	private static ValleyProgress Milestone(Airport site)
	{
		string text = site?.id;
		if (!(text == "Village2DefaultContinentType"))
		{
			if (text == "Village3DefaultContinentType")
			{
				return ValleyProgress.MaplewoodLighting;
			}
			return ValleyProgress.None;
		}
		return ValleyProgress.SpringLighting;
	}

	internal static bool Installed(Airport site)
	{
		if (!(site?.id == "DefaultBaseDefaultContinentType"))
		{
			return CampaignProgress.IsDone(Milestone(site));
		}
		return true;
	}

	internal static bool ShowsCard(Airport site)
	{
		if (!(site?.id == "DefaultBaseDefaultContinentType"))
		{
			if (Milestone(site) != ValleyProgress.None && OpeningAirfields.CareerOpening && (bool)Singleton<StoryState>.Instance)
			{
				return Singleton<StoryState>.Instance.postEarthquake;
			}
			return false;
		}
		return SuppliesAvailable;
	}

	private static bool Parked(AirportManager manager, Airport target)
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		GameManager instance2 = Singleton<GameManager>.Instance;
		if ((bool)manager && (bool)instance2 && !instance2.Loading && !instance2.inMenu && GameManager.gameMode == GameMode.Flying && (bool)instance && instance.FlightModeInitialized && instance.IsAtAirport() && instance.IsGrounded() && manager.GetClosestAirport(instance.transform.position) == target && instance.TryGetComponent<Rigidbody>(out var component))
		{
			return component.linearVelocity.sqrMagnitude <= 0.25f;
		}
		return false;
	}

	internal static bool CanInstall(Airport site)
	{
		if (Milestone(site) == ValleyProgress.None || !ShowsCard(site) || Installed(site) || !RegionalRecovery.IsRepaired(site))
		{
			return false;
		}
		AirportManager instance = Singleton<AirportManager>.Instance;
		CargoType cargoType = CampaignProgress.LightingCargo();
		if ((bool)cargoType && (bool)Singleton<CargoInventory>.Instance && Singleton<CargoInventory>.Instance.GetCargoCount(cargoType) > 0)
		{
			return Parked(instance, site);
		}
		return false;
	}

	internal static string Describe(Airport site)
	{
		if (site?.id == "DefaultBaseDefaultContinentType")
		{
			string text;
			if (CampaignProgress.IsDone(ValleyProgress.MaplewoodLighting))
			{
				text = "Spring Hills";
			}
			else
			{
				text = (CampaignProgress.IsDone(ValleyProgress.SpringLighting) ? "Maplewood" : "Maplewood or Spring Hills");
			}
			return "Open Load Cargo at Base for one Runway Lighting System (10 cargo space). Fly it to " + text + " after its runway repairs, then choose Install lights on that airport's map card.";
		}
		if (Installed(site))
		{
			return "Runway lighting installed.";
		}
		if (!RegionalRecovery.IsRepaired(site))
		{
			if (!(site.id == "Village3DefaultContinentType"))
			{
				return "Deliver the shoring timbers, then bring a Runway Lighting System from Base.";
			}
			return "Clear the Maplewood drains, then bring a Runway Lighting System from Base.";
		}
		return "Load one Runway Lighting System at Base (10 cargo space). Park here with it aboard and select Install lights.";
	}

	internal static bool TryInstall(Airport site)
	{
		if (!CanInstall(site))
		{
			return false;
		}
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		CargoType cargoType = CampaignProgress.LightingCargo();
		int cargoCount = instance.GetCargoCount(cargoType);
		instance.RemoveCargo(cargoType, 1);
		if (instance.GetCargoCount(cargoType) != cargoCount - 1)
		{
			return false;
		}
		CampaignProgress.Complete(Milestone(site));
		return true;
	}
}
