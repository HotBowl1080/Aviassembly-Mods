using System;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class RunwayUpgrades
{
	private static readonly string[] Fields = new string[4] { "Village2DefaultContinentType", "Village3DefaultContinentType", "FarmDefaultContinentType", "LumbercampDefaultContinentType" };

	private static readonly string[] ConstructionGoals = new string[4] { "Establish a reinforced grass lane", "Build the foundation for concrete", "Finish the concrete deck over the delivered aggregate", "Pave the concrete deck with asphalt" };

	internal static readonly string[] CargoNames = new string[8] { "Airfield Turf Rolls", "Graded Runway Aggregate", "Runway Cement", "Asphalt Binder", "Village Machine Parts", "Rebuilt Water Pump", "Farm Produce Pallet", "Sawn Timber Bundle" };

	private const int FirstFreight = 4;

	private const int FreightPaid = 8;

	private const int Reward = 65;

	internal const int FreightSpace = 25;

	internal const float FreightWeight = 2.8f;

	internal static int Works;

	private static bool Open
	{
		get
		{
			if (OpeningAirfields.CareerOpening && (bool)Singleton<StoryState>.Instance)
			{
				return Singleton<StoryState>.Instance.postEarthquake;
			}
			return false;
		}
	}

	internal static float CargoWeight(int index)
	{
		return index switch
		{
			0 => 0.7f, 
			1 => 2.4f, 
			2 => 1.6f, 
			3 => 1.1f, 
			_ => 2.8f, 
		};
	}

	private static int Index(Airport site)
	{
		return Array.IndexOf(Fields, site?.id);
	}

	private static int Level(int field)
	{
		return (Works >> 4 * field) & 7;
	}

	private static bool CompletedFreight(int field)
	{
		return (Works & (8 << 4 * field)) != 0;
	}

	private static bool Base(Airport site)
	{
		return site?.id == "DefaultBaseDefaultContinentType";
	}

	internal static RunwayGrade Stage(Airport site)
	{
		int num = Index(site);
		if (num < 0)
		{
			return RunwayGrade.Dirt;
		}
		int num2 = Level(num);
		if (num2 >= 4)
		{
			return RunwayGrade.Asphalt;
		}
		if (num2 == 3)
		{
			return RunwayGrade.Concrete;
		}
		if (num2 <= 0 && num < 2)
		{
			return RunwayGrade.Dirt;
		}
		return RunwayGrade.Grass;
	}

	private static int NextMaterial(int field)
	{
		int num = Level(field);
		if (num == 0)
		{
			return (field >= 2) ? 1 : 0;
		}
		if (num < 4)
		{
			return num;
		}
		return -1;
	}

	internal static bool Offers(Airport site, int cargo)
	{
		if (!Open || site == null)
		{
			return false;
		}
		if (cargo < 4)
		{
			if (!Base(site))
			{
				return false;
			}
			for (int i = 0; i < Fields.Length; i++)
			{
				if (NextMaterial(i) == cargo)
				{
					return true;
				}
			}
			return false;
		}
		int num = Index(site);
		if (num >= 0 && cargo == 4 + num && Level(num) >= 3)
		{
			return !CompletedFreight(num);
		}
		return false;
	}

	internal static bool ShowsCard(Airport site)
	{
		if (Open)
		{
			if (!Base(site))
			{
				return Index(site) >= 0;
			}
			return true;
		}
		return false;
	}

	internal static string Title(Airport site)
	{
		if (!Base(site))
		{
			return "Runway improvements";
		}
		return "Runway works depot";
	}

	private static bool Holds(int index)
	{
		CargoType cargoType = CampaignProgress.UpgradeCargo(index);
		if ((bool)cargoType && (bool)Singleton<CargoInventory>.Instance)
		{
			return Singleton<CargoInventory>.Instance.GetCargoCount(cargoType) > 0;
		}
		return false;
	}

	private static int ReturningFreight()
	{
		for (int i = 0; i < Fields.Length; i++)
		{
			if (Level(i) >= 3 && !CompletedFreight(i) && Holds(4 + i))
			{
				return 4 + i;
			}
		}
		return -1;
	}

	internal static string Describe(Airport site)
	{
		if (Base(site))
		{
			int num = ReturningFreight();
			if (num >= 0)
			{
				return CargoNames[num] + " aboard. Park at Base to unload for " + 65 + " coins.";
			}
			return "Open Load Cargo for the materials requested on each airfield's map card. Bring completed heavy freight orders back here for 65 coins each.";
		}
		int num2 = Index(site);
		if (num2 < 0)
		{
			return "";
		}
		int num3 = NextMaterial(num2);
		string text = "";
		if (num3 >= 0)
		{
			text = ConstructionGoals[num3] + ". Load " + CargoNames[num3] + " at Base (10 cargo space), then park here to install.";
			if (num3 == 3)
			{
				text = text + " Asphalt opens the strip to aircraft above " + RunwayRatings.Limit(RunwayGrade.Concrete).ToString("0.#") + " gross weight.";
			}
		}
		if (Level(num2) >= 3 && !CompletedFreight(num2))
		{
			text = text + ((text.Length > 0) ? "\n" : "") + "Heavy freight: carry " + CargoNames[4 + num2] + " from here to Base for " + 65 + " coins. Requires " + 25 + " cargo space.";
		}
		if (text.Length == 0)
		{
			return "Asphalt runway in service. Heavy freight order delivered.";
		}
		return text;
	}

	private static bool Parked(Airport site)
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		GameManager instance2 = Singleton<GameManager>.Instance;
		AirportManager instance3 = Singleton<AirportManager>.Instance;
		if (site?.flatnessObject != null && (bool)instance2 && !instance2.Loading && !instance2.inMenu && GameManager.gameMode == GameMode.Flying && (bool)instance && instance.FlightModeInitialized && (bool)instance3 && instance3.GetClosestAirport(instance.transform.position) == site && instance.IsAtAirport(site) && instance.IsGrounded() && instance.TryGetComponent<Rigidbody>(out var component))
		{
			return component.linearVelocity.sqrMagnitude <= 0.25f;
		}
		return false;
	}

	private static int ActionCargo(Airport site)
	{
		if (!ShowsCard(site) || !Parked(site))
		{
			return -1;
		}
		if (Base(site))
		{
			if (!Singleton<MoneyManager>.Instance)
			{
				return -1;
			}
			return ReturningFreight();
		}
		int num = Index(site);
		int num2 = NextMaterial(num);
		if (num2 >= 0 && Holds(num2))
		{
			return num2;
		}
		int num3 = 4 + num;
		if (!Offers(site, num3) || Holds(num3))
		{
			return -1;
		}
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		CargoType cargoType = CampaignProgress.UpgradeCargo(num3);
		if (!instance || !cargoType || !instance.EnoughSpace(cargoType))
		{
			return -1;
		}
		return num3;
	}

	internal static bool CanInstall(Airport site)
	{
		return ActionCargo(site) >= 0;
	}

	internal static string ActionLabel(Airport site)
	{
		int num = ActionCargo(site);
		if (num < 0)
		{
			return "";
		}
		if (num >= 4)
		{
			if (!Base(site))
			{
				return "Load freight";
			}
			return "Unload freight";
		}
		return num switch
		{
			0 => "Lay turf", 
			1 => "Deliver aggregate", 
			2 => "Finish concrete", 
			_ => "Pave asphalt", 
		};
	}

	internal static bool TryInstall(Airport site)
	{
		int num = ActionCargo(site);
		if (num < 0)
		{
			return false;
		}
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		CargoType cargoType = CampaignProgress.UpgradeCargo(num);
		if (num >= 4 && !Base(site))
		{
			instance.AddCargo(cargoType, playsound: false);
			return instance.GetCargoCount(cargoType) == 1;
		}
		int cargoCount = instance.GetCargoCount(cargoType);
		instance.RemoveCargo(cargoType, 1);
		if (instance.GetCargoCount(cargoType) != cargoCount - 1)
		{
			return false;
		}
		if (num >= 4)
		{
			Works |= 8 << 4 * (num - 4);
			Singleton<MoneyManager>.Instance.ChangeMoneyAmount(65f);
		}
		else
		{
			int num2 = 4 * Index(site);
			Works = (Works & ~(7 << num2)) | (num + 1 << num2);
			RunwayWorkFeedback.Play(site, num <= 1);
		}
		return true;
	}
}
