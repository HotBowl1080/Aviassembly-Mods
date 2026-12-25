using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class MissionApproach
{
	internal sealed class Entry
	{
		internal ArrivalEnd End;

		internal int Side;

		internal float Cost;

		internal List<ArrivalGate> Path;
	}

	private static QuestFeedbackManager source;

	private static Quest published;

	private static Vector3 objective;

	internal static Quest Tracked
	{
		get
		{
			if (!source || source.currentQuest != published || published == null || published.completed)
			{
				return null;
			}
			return published;
		}
	}

	internal static void Published(QuestFeedbackManager __instance, HighlightInstance ___questMarker)
	{
		source = __instance;
		published = ((___questMarker != null && ___questMarker.enabled) ? __instance.currentQuest : null);
		if (published != null)
		{
			objective = ___questMarker.position;
		}
	}

	internal static Airport Destination(IReadOnlyList<ArrivalEnd> survey)
	{
		Quest tracked = Tracked;
		if (tracked == null || (tracked is ContainerQuest containerQuest && (containerQuest.childQuests == null || !containerQuest.childQuests.Exists((Quest child) => child != null && !child.completed))))
		{
			return null;
		}
		foreach (ArrivalEnd item in survey)
		{
			if (item.Airport != null && item.IsRunway)
			{
				Vector3 vector = item.Airport.position - objective;
				if (vector.x * vector.x + vector.z * vector.z < 1f)
				{
					return item.Airport;
				}
			}
		}
		return null;
	}

	internal static float RunwayCost(ArrivalEnd end, float alignment, Vector3 wind)
	{
		float b = Vector3.Dot(wind, end.Forward);
		return alignment + Mathf.Max(0f, b) * 10f - (float)(end.BeginnerRunway ? 6 : 0);
	}

	internal static List<Entry> Candidates(IReadOnlyList<ArrivalEnd> survey, Airport destination, Vector3 aircraft, Vector3 wind)
	{
		List<Entry> list = new List<Entry>();
		foreach (ArrivalEnd item in survey)
		{
			if (item.Airport == destination)
			{
				float num = Vector3.Angle(Vector3.ProjectOnPlane(item.Threshold - aircraft, Vector3.up).normalized, item.Forward);
				float num2 = RunwayCost(item, num, wind);
				float num3 = Vector3.Dot(aircraft - item.Threshold, item.Right);
				int num4 = ((!(num3 < 0f)) ? 1 : (-1));
				bool flag = num > 25f && Mathf.Abs(num3) > 450f;
				list.Add(new Entry
				{
					End = item,
					Side = 0,
					Cost = num2 + (float)(flag ? 14 : 0)
				});
				list.Add(new Entry
				{
					End = item,
					Side = num4,
					Cost = num2 + (float)((!flag) ? 24 : 0)
				});
				list.Add(new Entry
				{
					End = item,
					Side = -num4,
					Cost = num2 + 42f
				});
			}
		}
		list.Sort((Entry a, Entry b) => a.Cost.CompareTo(b.Cost));
		return list;
	}

	internal static IEnumerable<Entry> Search(List<Entry> entries, Vector3 aircraft)
	{
		foreach (Entry entry in entries)
		{
			IEnumerable<List<ArrivalGate>> routes = ArrivalPath.Search(entry.End, entry.Side, RunwayGlide.Aim(entry.End.Size.y), NavigationSurface.Height);
			foreach (List<ArrivalGate> item in ArrivalPath.SizeRoutes(entry.End, routes, aircraft, NavigationSurface.Height, entry.Side == 0))
			{
				if (item == null)
				{
					yield return null;
					continue;
				}
				entry.Path = item;
				yield return entry;
			}
		}
	}
}
