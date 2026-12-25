using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class WingUpgrades : MonoBehaviour
{
	[SerializeField]
	private bool initialized;

	[SerializeField]
	private float basePrice;

	[SerializeField]
	private byte purchased;

	[SerializeField]
	private Mesh stockMesh;

	private Wing wing;

	private BuildingPart part;

	internal WingUpgradeOptions Options => (WingUpgradeOptions)purchased;

	internal bool HasFlaps => (Options & WingUpgradeOptions.Flaps) != 0;

	internal bool HasSpoilers => FlapsPlugin.SupportsSpoilers(wing) && (Options & WingUpgradeOptions.Spoilers) != 0;

	internal float BasePrice => basePrice;

	internal float UnitPrice => WingUpgradeEconomy.UnitPrice(basePrice);

	internal Mesh StockMesh => stockMesh;

	internal BuildingPart Part => part;

	internal Wing Wing => wing;

	internal static WingUpgrades Ensure(Wing wing)
	{
		if (!FlapsPlugin.Supports(wing))
		{
			return null;
		}
		WingUpgrades wingUpgrades = wing.GetComponent<WingUpgrades>();
		if (!wingUpgrades)
		{
			wingUpgrades = wing.gameObject.AddComponent<WingUpgrades>();
		}
		wingUpgrades.Initialize();
		return wingUpgrades;
	}

	private void Awake()
	{
		if (initialized)
		{
			Initialize();
		}
	}

	private void Start()
	{
		Initialize();
		if (Options != WingUpgradeOptions.None)
		{
			ApplyRuntime();
		}
	}

	private void Initialize()
	{
		wing = GetComponent<Wing>();
		part = GetComponentInParent<BuildingPart>();
		if (!wing || !part)
		{
			throw new InvalidOperationException("Wing upgrade has no building part");
		}
		if (!initialized)
		{
			basePrice = part.price;
			MeshFilter component = wing.GetComponent<MeshFilter>();
			stockMesh = (component ? component.sharedMesh : null);
			initialized = true;
		}
		part.price = WingUpgradeEconomy.TotalPrice(basePrice, Options);
	}

	internal bool TrySet(WingUpgradeOptions option, bool selected, out string error)
	{
		return TrySetGroup(new WingUpgrades[1] { this }, option, selected, out error);
	}

	internal static bool TrySetGroup(IList<WingUpgrades> states, WingUpgradeOptions option, bool selected, out string error)
	{
		error = null;
		if (!Singleton<MoneyManager>.Instance || !Singleton<GameManager>.Instance || !Singleton<PlaneStorage>.Instance)
		{
			error = "Change upgrades in the aircraft editor";
			return false;
		}
		List<WingUpgrades> list = new List<WingUpgrades>();
		HashSet<WingUpgrades> hashSet = new HashSet<WingUpgrades>();
		foreach (WingUpgrades state in states)
		{
			if ((bool)state && hashSet.Add(state))
			{
				state.Initialize();
				list.Add(state);
			}
		}
		WingUpgradeEconomy.Request[] array = new WingUpgradeEconomy.Request[list.Count];
		byte[] array2 = new byte[list.Count];
		float[] array3 = new float[list.Count];
		FlapMarker[] array4 = new FlapMarker[list.Count];
		bool flag = false;
		bool flag2 = false;
		for (int i = 0; i < list.Count; i++)
		{
			WingUpgrades wingUpgrades = list[i];
			PlaneContainer componentInParent = wingUpgrades.wing.GetComponentInParent<PlaneContainer>();
			if ((bool)componentInParent && componentInParent.FlightModeInitialized)
			{
				error = "Change upgrades in the aircraft editor";
				return false;
			}
			WingUpgradeOptions wingUpgradeOptions = (selected ? (wingUpgrades.Options | option) : ((WingUpgradeOptions)((uint)wingUpgrades.Options & (uint)(byte)(~(int)option))));
			array[i] = new WingUpgradeEconomy.Request
			{
				basePrice = wingUpgrades.basePrice,
				before = wingUpgrades.Options,
				after = wingUpgradeOptions,
				spoilersSupported = FlapsPlugin.SupportsSpoilers(wingUpgrades.wing),
				placed = wingUpgrades.part.hasBeenPlaced
			};
			array2[i] = wingUpgrades.purchased;
			array3[i] = wingUpgrades.part.price;
			if (wingUpgradeOptions != wingUpgrades.Options)
			{
				flag = true;
				flag2 |= wingUpgrades.part.hasBeenPlaced;
			}
		}
		if (!flag)
		{
			return true;
		}
		bool creativeMode = Singleton<GameManager>.Instance.gameModeData.creativeMode;
		if (!WingUpgradeEconomy.TryGroupPlan(array, creativeMode, Singleton<MoneyManager>.Instance.money, out var plans, out var cashChange, out error))
		{
			if (list.Count == 1 && error == "Not enough money for both wings")
			{
				error = "Not enough money";
			}
			return false;
		}
		for (int j = 0; j < list.Count; j++)
		{
			array4[j] = list[j].wing.GetComponent<FlapMarker>();
			if (array[j].after == WingUpgradeOptions.None)
			{
				continue;
			}
			if (!array4[j])
			{
				array4[j] = list[j].wing.gameObject.AddComponent<FlapMarker>();
			}
			if (array4[j].InitializeGeometry())
			{
				continue;
			}
			FlapMarker[] array5 = array4;
			foreach (FlapMarker flapMarker in array5)
			{
				if ((bool)flapMarker)
				{
					flapMarker.SynchronizeOwnership();
				}
			}
			error = "This wing mesh cannot be modified";
			return false;
		}
		float money = Singleton<MoneyManager>.Instance.money;
		try
		{
			for (int l = 0; l < list.Count; l++)
			{
				list[l].purchased = (byte)array[l].after;
				list[l].part.price = plans[l].price;
			}
			FlapMarker[] array6 = array4;
			foreach (FlapMarker flapMarker2 in array6)
			{
				if ((bool)flapMarker2)
				{
					flapMarker2.SynchronizeOwnership();
				}
			}
			Singleton<MoneyManager>.Instance.ChangeMoneyAmount(cashChange);
			if (flag2)
			{
				Singleton<PlaneStorage>.Instance.UpdateHistory();
			}
			return true;
		}
		catch (Exception ex)
		{
			for (int n = 0; n < list.Count; n++)
			{
				list[n].purchased = array2[n];
				list[n].part.price = array3[n];
			}
			Singleton<MoneyManager>.Instance.money = money;
			FlapMarker[] array7 = array4;
			foreach (FlapMarker flapMarker3 in array7)
			{
				if ((bool)flapMarker3)
				{
					flapMarker3.SynchronizeOwnership();
				}
			}
			FlapsPlugin.LogDetail("Upgrade transaction rolled back: " + ex);
			error = "Upgrade could not be changed";
			return false;
		}
	}

	internal void Restore(float savedBasePrice, WingUpgradeOptions options)
	{
		Initialize();
		basePrice = savedBasePrice;
		purchased = (byte)options;
		part.price = WingUpgradeEconomy.TotalPrice(basePrice, Options);
		ApplyRuntime();
	}

	private void ApplyRuntime()
	{
		FlapMarker flapMarker = wing.GetComponent<FlapMarker>();
		if (Options != WingUpgradeOptions.None)
		{
			if (!flapMarker)
			{
				flapMarker = wing.gameObject.AddComponent<FlapMarker>();
			}
			if (!flapMarker.InitializeGeometry())
			{
				FlapsPlugin.LogDetail("Saved wing upgrades retained, but the current mesh could not be modified");
			}
		}
		if ((bool)flapMarker)
		{
			flapMarker.SynchronizeOwnership();
		}
	}
}
