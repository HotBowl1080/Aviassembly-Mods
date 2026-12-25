using HarmonyLib;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class FlightGps
{
	private static readonly AccessTools.FieldRef<QuestFeedbackManager, HighlightInstance> questMarker = AccessTools.FieldRefAccess<QuestFeedbackManager, HighlightInstance>("questMarker");

	private static AiportHighlighterManager pins;

	private static QuestFeedbackManager quests;

	private static float nextLookup;

	public static bool TryGet(Vector3 aircraft, out GpsFix fix)
	{
		if ((!pins || !quests) && Time.unscaledTime >= nextLookup)
		{
			if (!pins)
			{
				pins = Singleton<AiportHighlighterManager>.Instance;
			}
			if (!quests)
			{
				quests = Singleton<QuestFeedbackManager>.Instance;
			}
			nextLookup = Time.unscaledTime + 0.5f;
		}
		return TryResolve(aircraft, pins, quests, out fix);
	}

	public static bool TryResolve(Vector3 aircraft, AiportHighlighterManager pinManager, QuestFeedbackManager questManager, out GpsFix fix)
	{
		if ((bool)pinManager && pinManager.waypointEnabled && TryMeasure(aircraft, pinManager.wayPointPosition, waypoint: true, out fix))
		{
			return true;
		}
		if ((bool)questManager && questManager.currentQuest != null && !questManager.currentQuest.completed)
		{
			HighlightInstance highlightInstance = questMarker(questManager);
			if (highlightInstance != null && highlightInstance.enabled && TryMeasure(aircraft, highlightInstance.position, waypoint: false, out fix))
			{
				return true;
			}
		}
		fix = default;
		return false;
	}

	internal static bool TryMeasure(Vector3 aircraft, Vector3 target, bool waypoint, out GpsFix fix)
	{
		Vector3 forward = new Vector3(target.x - aircraft.x, 0f, target.z - aircraft.z);
		float magnitude = forward.magnitude;
		if (!FlightTelemetry.Finite(magnitude))
		{
			fix = default;
			return false;
		}
		float bearing = ((magnitude <= 10f) ? float.NaN : HudProjection.Heading(forward));
		fix = new GpsFix(waypoint, bearing, magnitude);
		return true;
	}
}
