using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class HospitalMilestone
{
	private const string FirstBatteryQuestId = "6";

	internal static DeliveryQuest FindFirstDelivery(AirportManager airports)
	{
		if (airports == null)
		{
			return null;
		}
		foreach (Airport airport in airports.airports)
		{
			if (airport?.data?.quests == null || (airport.position - new Vector3(0f, airport.position.y, 3000f)).sqrMagnitude > 1f)
			{
				continue;
			}
			foreach (Quest allQuest in airport.allQuests)
			{
				if (allQuest is DeliveryQuest result && !allQuest.randomGeneratedQuest && allQuest.questID == "6")
				{
					return result;
				}
			}
		}
		return null;
	}
}
