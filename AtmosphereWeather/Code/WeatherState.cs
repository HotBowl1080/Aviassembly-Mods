using UnityEngine;

namespace Aviassembly.Atmosphere;

public struct WeatherState
{
	public Vector3 Wind;

	public float Gust;

	public float Cloud;

	public float Rain;

	public float Storm;

	public float TemperatureOffset;

	public float LowCloud;

	public float Turbulence;

	public float VisibilityMetres;

	public float CeilingMetresAgl;

	public static WeatherState Blend(WeatherState a, WeatherState b, float t)
	{
		return new WeatherState
		{
			Wind = Vector3.Lerp(a.Wind, b.Wind, t),
			Gust = Mathf.Lerp(a.Gust, b.Gust, t),
			Cloud = Mathf.Lerp(a.Cloud, b.Cloud, t),
			Rain = Mathf.Lerp(a.Rain, b.Rain, t),
			LowCloud = Mathf.Lerp(a.LowCloud, b.LowCloud, t),
			Turbulence = Mathf.Lerp(a.Turbulence, b.Turbulence, t),
			Storm = Mathf.Lerp(a.Storm, b.Storm, t),
			TemperatureOffset = Mathf.Lerp(a.TemperatureOffset, b.TemperatureOffset, t),
			VisibilityMetres = WeatherLimits.BlendVisibility(a.VisibilityMetres, b.VisibilityMetres, t),
			CeilingMetresAgl = Mathf.Lerp(a.CeilingMetresAgl, b.CeilingMetresAgl, t)
		};
	}
}
