using System.Collections.Generic;
using System.IO;

internal static class WingUpgradePersistence
{
	internal static byte WingType(Wing wing)
	{
		return WingFlapIds.Of(wing.name);
	}

	internal static List<WingUpgradeSaveCodec.Record> Capture(PlaneStorage storage)
	{
		List<WingUpgradeSaveCodec.Record> list = new List<WingUpgradeSaveCodec.Record>();
		for (int i = 0; i < storage.transform.childCount; i++)
		{
			Wing[] componentsInChildren = storage.transform.GetChild(i).GetComponentsInChildren<Wing>(includeInactive: true);
			for (int j = 0; j < componentsInChildren.Length; j++)
			{
				WingUpgrades component = componentsInChildren[j].GetComponent<WingUpgrades>();
				if ((bool)component && component.Options != WingUpgradeOptions.None)
				{
					list.Add(new WingUpgradeSaveCodec.Record
					{
						partIndex = i,
						wingIndex = j,
						wingType = WingType(componentsInChildren[j]),
						basePrice = component.BasePrice,
						options = component.Options
					});
				}
			}
		}
		return list;
	}

	internal static void Restore(PlaneStorage storage, List<WingUpgradeSaveCodec.Record> records)
	{
		List<Wing> list = new List<Wing>();
		foreach (WingUpgradeSaveCodec.Record record in records)
		{
			if (record.partIndex >= storage.transform.childCount)
			{
				throw new InvalidDataException("Saved upgrade part is missing");
			}
			Wing[] componentsInChildren = storage.transform.GetChild(record.partIndex).GetComponentsInChildren<Wing>(includeInactive: true);
			if (record.wingIndex >= componentsInChildren.Length || !FlapsPlugin.Supports(componentsInChildren[record.wingIndex]) || WingType(componentsInChildren[record.wingIndex]) != record.wingType)
			{
				throw new InvalidDataException("Saved upgrade wing does not match");
			}
			list.Add(componentsInChildren[record.wingIndex]);
		}
		for (int i = 0; i < records.Count; i++)
		{
			WingUpgrades.Ensure(list[i]).Restore(records[i].basePrice, records[i].options);
		}
	}
}
