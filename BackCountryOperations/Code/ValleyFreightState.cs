using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class ValleyFreightState
{
	private const int Accepted = 1;

	private const int HeavyOrder = 2;

	private const int Tracked = 16;

	internal static int ActiveJob { get; private set; } = -1;

	internal static int SavedCrates { get; private set; }

	internal static bool RestoreMarker { get; set; }

	internal static int CareerRevision { get; private set; }

	internal static ValleyStrip ReceivingStrip { get; set; }

	internal static void Reset()
	{
		CareerRevision++;
		End();
	}

	internal static void End()
	{
		ActiveJob = -1;
		SavedCrates = 0;
		RestoreMarker = false;
	}

	internal static void Begin(int job)
	{
		End();
		ActiveJob = job;
	}

	internal static int Reward(int job)
	{
		if (job != 6)
		{
			return 60;
		}
		return 100;
	}

	internal static bool IsNext(int job)
	{
		bool flag = CampaignProgress.IsDone(ValleyProgress.FirstSupply);
		if (job != 4)
		{
			if ((job == 6) & flag)
			{
				return !CampaignProgress.IsDone(ValleyProgress.LoadedSupply);
			}
			return false;
		}
		return !flag;
	}

	internal static int Encode(CargoType cargo)
	{
		if (!IsNext(ActiveJob))
		{
			return 0;
		}
		CargoInventory instance = Singleton<CargoInventory>.Instance;
		int value = (((bool)instance && (bool)cargo) ? instance.GetCargoCount(cargo) : SavedCrates);
		value = Mathf.Clamp(value, 0, RoughStripScout.FreightAmount(ActiveJob));
		return 1 | ((ActiveJob == 6) ? 2 : 0) | (value << 2) | ((MapJobPanel.TrackingValley || RestoreMarker) ? 16 : 0);
	}

	internal static void Decode(int value)
	{
		End();
		if ((value & 1) != 0)
		{
			int num = (((value & 2) != 0) ? 6 : 4);
			if (IsNext(num))
			{
				ActiveJob = num;
				SavedCrates = Mathf.Min((value >> 2) & 3, RoughStripScout.FreightAmount(num));
				RestoreMarker = (value & 0x10) != 0;
			}
		}
	}

	internal static bool CanLoadAtBase(CargoInventory inventory)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		if ((bool)inventory && (bool)instance && OpeningAirfields.CareerOpening && IsNext(ActiveJob))
		{
			ValleyStrip receivingStrip = ReceivingStrip;
			if (receivingStrip != null && receivingStrip.CargoBay.HasValue)
			{
				PlaneContainer instance2 = Singleton<PlaneContainer>.Instance;
				if (!HospitalRunwayRepair.Parked(instance.GetHomeBase(), instance2))
				{
					return false;
				}
				CargoType cargoType = CampaignProgress.ValleyCargo(HospitalMilestone.FindFirstDelivery(instance)?.cargoType);
				if ((bool)cargoType && inventory.GetCargoCount(cargoType) < RoughStripScout.FreightAmount(ActiveJob))
				{
					return inventory.CurrentVolume + (float)cargoType.cargoSpace <= inventory.MaxVolume;
				}
				return false;
			}
		}
		return false;
	}
}
