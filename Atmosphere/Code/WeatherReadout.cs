using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class WeatherReadout
{
	private static readonly string[] Directions = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

	public static Vector3 LocalWind(PlaneContainer plane, AtmosphereModel model)
	{
		Vector3 position = plane.transform.position;
		Vector3 result = model.WindAt(position, TerrainField.Clearance(position));
		result.y = 0f;
		if (!FlightTelemetry.Finite(result.x) || !FlightTelemetry.Finite(result.z))
		{
			return Vector3.zero;
		}
		return result;
	}

	public static string Toward(Vector3 wind)
	{
		return CompassPoint(HudProjection.Heading(wind));
	}

	internal static string CompassPoint(float degrees)
	{
		return Directions[Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 45f) % Directions.Length];
	}

	public static string Speed(Vector3 wind)
	{
		return Mathf.RoundToInt(wind.magnitude) + " kt";
	}

	internal static float ArrowReference(PlaneContainer plane)
	{
		if (!plane)
		{
			return 0f;
		}
		AircraftAttitude aircraftAttitude = FlightTelemetry.Orientation(plane.Forward, plane.transform.up);
		if (!aircraftAttitude.HeadingValid)
		{
			return float.NaN;
		}
		return aircraftAttitude.Heading;
	}

	public static float FromHeading(Vector3 wind)
	{
		return Mathf.Repeat(HudProjection.Heading(wind) + 180f, 360f);
	}

	public static string Wind(WeatherState state, float intensity)
	{
		Vector3 wind = state.Wind * intensity;
		if (wind.magnitude < 0.5f)
		{
			return "Calm";
		}
		float num = FromHeading(wind);
		string text = Directions[Mathf.RoundToInt(num / 45f) % Directions.Length];
		return "Wind from " + text + " · " + Mathf.RoundToInt(wind.magnitude) + " kt";
	}

	public static string Gust(WeatherState state, float intensity, float clearance = 100f)
	{
		float num = Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(clearance / 80f)));
		float num2 = Mathf.Sqrt(2f) * state.Gust * num * intensity;
		if (num2 < 0.75f)
		{
			return "";
		}
		return "Gusts up to " + Mathf.CeilToInt(state.Wind.magnitude * intensity + num2) + " kt";
	}

	public static string Active(AtmosphereModel model)
	{
		string text = FlightHud.WeatherName(model.CurrentKind);
		if (!model.Transitioning || model.CurrentKind == model.TargetKind)
		{
			return text;
		}
		return text + " → " + FlightHud.WeatherName(model.TargetKind);
	}

	internal static string Schedule(AtmosphereModel model)
	{
		if (!model.Automatic)
		{
			return "Apply to enable automatic weather.";
		}
		if (model.Transitioning)
		{
			return "Blending to " + FlightHud.WeatherName(model.TargetKind) + "\nSettles in " + Countdown(model.TransitionRemaining);
		}
		return "Next change in " + Countdown(model.AutomaticChangeIn) + " of flight time.";
	}

	private static string Countdown(int seconds)
	{
		return seconds / 60 + ":" + (seconds % 60).ToString("00");
	}
}
