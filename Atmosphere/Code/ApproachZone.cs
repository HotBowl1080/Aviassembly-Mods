using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachZone
{
	internal readonly Vector3 Threshold;

	internal readonly Vector3 Inbound;

	internal readonly float HalfWidth;

	internal readonly float LightsLength;

	internal readonly bool Sequenced;

	internal const float Length = 1100f;

	internal const float Shoulder = 75f;

	internal ApproachZone(Vector3 threshold, Vector3 inbound, float width, bool sequenced)
	{
		Threshold = threshold;
		Inbound = inbound;
		HalfWidth = Mathf.Max(26f, width * 0.5f + 10f);
		Sequenced = sequenced;
		LightsLength = (float)(sequenced ? 12 : 7) * 60.96f;
	}

	private void Coordinates(Vector3 point, out float distance, out float lateral)
	{
		float num = point.x - Threshold.x;
		float num2 = point.z - Threshold.z;
		distance = 0f - (num * Inbound.x + num2 * Inbound.z);
		lateral = Mathf.Abs(num * Inbound.z - num2 * Inbound.x);
	}

	internal bool Overlaps(Vector3 p, float radius)
	{
		Coordinates(p, out var distance, out var lateral);
		if (distance >= 0f - radius && distance <= 1100f + radius)
		{
			return lateral <= HalfWidth + 0.085f * Mathf.Max(0f, distance) + radius;
		}
		return false;
	}
}
