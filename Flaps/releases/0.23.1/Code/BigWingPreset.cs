using UnityEngine;

internal static class BigWingPreset
{
	internal static readonly float[] FlapAngles = new float[4] { 0f, 10f, 20f, 30f };

	internal static float Angle(int stage)
	{
		return FlapAngles[Mathf.Clamp(stage, 0, FlapAngles.Length - 1)];
	}

	internal static float SlatExtension(float angle)
	{
		return Mathf.Clamp01((angle - 10f) / 10f);
	}

	internal static float LeadingEdgeExtension(float angle)
	{
		return Mathf.Clamp01((angle - 20f) / 10f);
	}
}
