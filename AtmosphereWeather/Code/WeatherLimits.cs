using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class WeatherLimits
{
	public const float MetresPerStatuteMile = 1609.344f;

	public const float MinVisibilityMetres = 2253.0815f;

	internal const float MaxMarginalVisibilityMetres = 2735.8848f;

	internal const float DefaultMarginalVisibilityMetres = 2494.4832f;

	internal const float MinMarginalFadeMetres = 2500f;

	internal const float MaxMarginalFadeMetres = 3000f;

	public const float MinCeilingMetres = 304.80002f;

	public const float ClearVisibilityMetres = 60000f;

	internal const float NearFogMetres = 12f;

	internal const float ContrastAtVisibility = 0.08f;

	public static WeatherState Apply(WeatherState blended, float intensity)
	{
		intensity = (FlightTelemetry.Finite(intensity) ? Mathf.Clamp(intensity, 0f, 1.5f) : 1f);
		float num = (FlightTelemetry.Finite(blended.VisibilityMetres) ? Mathf.Clamp(blended.VisibilityMetres, 1f, 60000f) : 2253.0815f);
		float b = Mathf.LerpUnclamped(1.6666667E-05f, 1f / num, intensity);
		blended.VisibilityMetres = Mathf.Clamp(1f / Mathf.Max(1.6666667E-05f, b), 2253.0815f, 60000f);
		blended.CeilingMetresAgl = (FlightTelemetry.Finite(blended.CeilingMetresAgl) ? Mathf.Max(304.80002f, blended.CeilingMetresAgl) : 304.80002f);
		return blended;
	}

	internal static float BlendVisibility(float from, float to, float t)
	{
		return 1f / Mathf.Lerp(1f / Mathf.Max(1f, from), 1f / Mathf.Max(1f, to), t);
	}

	internal static float FogEndMetres(float visibility)
	{
		return 12f + (Mathf.Max(2253.0815f, visibility) - 12f) / 0.92f;
	}
}
