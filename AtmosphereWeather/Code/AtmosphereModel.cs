using System;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public sealed class AtmosphereModel
{
	public const float SeaLevelY = -9f;

	public const float ReferenceDensity = 1.225f;

	public float TransitionSeconds = 120f;

	public float Intensity = 1f;

	public bool Automatic = true;

	private bool selected;

	private readonly System.Random random;

	private readonly System.Random previewRandom;

	private readonly float phase;

	private WeatherState from;

	private WeatherState target;

	private WeatherState blended;

	private double transitionStart;

	private double nextChange;

	private float activeDuration = 120f;

	private const int PresetCount = 8;

	public WeatherState State { get; private set; }

	public WeatherKind TargetKind { get; private set; }

	public WeatherKind CurrentKind
	{
		get
		{
			WeatherState state = State;
			state.Wind *= EffectiveIntensity;
			state.Gust *= EffectiveIntensity;
			state.Rain *= EffectiveIntensity;
			state.LowCloud *= EffectiveIntensity;
			state.Storm *= EffectiveIntensity;
			return Classify(state);
		}
	}

	public WeatherState TargetState => WeatherLimits.Apply(target, EffectiveIntensity);

	public int TargetVariation { get; private set; }

	public float TargetWindDirection { get; private set; }

	public float ActiveTransitionSeconds => activeDuration;

	public double Clock { get; private set; }

	public float EffectiveIntensity { get; private set; } = 1f;

	public bool Transitioning
	{
		get
		{
			if (selected)
			{
				return Clock < transitionStart + (double)activeDuration;
			}
			return false;
		}
	}

	internal int TransitionRemaining
	{
		get
		{
			if (!Transitioning)
			{
				return 0;
			}
			return (int)Math.Ceiling(transitionStart + (double)activeDuration - Clock);
		}
	}

	internal int AutomaticChangeIn => (int)Math.Ceiling(Math.Max(0.0, nextChange - Clock));

	internal bool Calm
	{
		get
		{
			if (EffectiveIntensity != 0f)
			{
				if (State.Gust == 0f && State.Turbulence == 0f)
				{
					return State.Wind.sqrMagnitude == 0f;
				}
				return false;
			}
			return true;
		}
	}

	public AtmosphereModel(int seed)
	{
		random = new System.Random(seed);
		phase = (float)random.NextDouble() * 100f;
		previewRandom = new System.Random((seed * 397) ^ 0x447B);
		State = (blended = (from = (target = Preset(WeatherKind.Clear, 0f))));
		TargetKind = WeatherKind.Clear;
		nextChange = 600.0;
	}

	public static WeatherState Preset(WeatherKind kind, float directionDegrees)
	{
		float num = 0f;
		float gust = 0f;
		float cloud = 0f;
		float rain = 0f;
		float storm = 0f;
		float temperatureOffset = 0f;
		float lowCloud = 0f;
		float turbulence = 0f;
		float visibilityMetres = 60000f;
		float ceilingMetresAgl = 600f;
		switch (kind)
		{
		case WeatherKind.PartlyCloudy:
			num = 2f;
			gust = 0.4f;
			cloud = 0.35f;
			break;
		case WeatherKind.Overcast:
			num = 3f;
			gust = 0.5f;
			cloud = 1f;
			temperatureOffset = -2f;
			ceilingMetresAgl = 450f;
			break;
		case WeatherKind.Breezy:
			num = 6f;
			gust = 1f;
			cloud = 0.25f;
			break;
		case WeatherKind.Gusty:
			num = 7f;
			gust = 2f;
			cloud = 0.45f;
			turbulence = 0.55f;
			break;
		case WeatherKind.LightRain:
			num = 4f;
			gust = 0.7f;
			cloud = 0.85f;
			rain = 0.6f;
			temperatureOffset = -3f;
			visibilityMetres = 10000f;
			ceilingMetresAgl = 500f;
			break;
		case WeatherKind.DistantStorm:
			num = 5f;
			gust = 1f;
			cloud = 0.7f;
			rain = 0.2f;
			storm = 1f;
			temperatureOffset = -2f;
			turbulence = 0.45f;
			visibilityMetres = 14000f;
			ceilingMetresAgl = 520f;
			break;
		case WeatherKind.MarginalVfr:
			num = 13f;
			gust = 4f;
			cloud = 1f;
			rain = 1f;
			temperatureOffset = -5f;
			lowCloud = 1f;
			turbulence = 3.6f;
			visibilityMetres = 2494.4832f;
			ceilingMetresAgl = 304.80002f;
			break;
		}
		float f = directionDegrees * (MathF.PI / 180f);
		return new WeatherState
		{
			Wind = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * num,
			Gust = gust,
			Cloud = cloud,
			Rain = rain,
			Storm = storm,
			TemperatureOffset = temperatureOffset,
			LowCloud = lowCloud,
			Turbulence = turbulence,
			VisibilityMetres = visibilityMetres,
			CeilingMetresAgl = ceilingMetresAgl
		};
	}

	public void Select(WeatherKind kind, float directionDegrees)
	{
		Select(kind, directionDegrees, 0);
	}

	public void Select(WeatherKind kind, float directionDegrees, int variation)
	{
		selected = true;
		kind = NormalizeKind(kind);
		if (!FlightTelemetry.Finite(directionDegrees))
		{
			directionDegrees = 0f;
		}
		from = blended;
		target = Pattern(kind, directionDegrees, variation);
		TargetKind = kind;
		TargetWindDirection = Mathf.Repeat(directionDegrees, 360f);
		TargetVariation = variation;
		activeDuration = ((float.IsNaN(TransitionSeconds) || float.IsInfinity(TransitionSeconds)) ? 120f : Mathf.Clamp(TransitionSeconds, 30f, 600f));
		transitionStart = Clock;
		nextChange = Clock + (double)Math.Max(480f, activeDuration + 300f) + random.NextDouble() * 480.0;
	}

	public void ApplyManual(WeatherKind kind, float direction, int variation, float intensity)
	{
		Select(kind, direction, variation);
		Intensity = intensity;
		EffectiveIntensity = (FlightTelemetry.Finite(intensity) ? Mathf.Clamp(intensity, 0f, 1.5f) : 1f);
		from = (blended = target);
		State = WeatherLimits.Apply(blended, EffectiveIntensity);
		activeDuration = 0f;
	}

	public static WeatherKind NormalizeKind(WeatherKind kind)
	{
		if (kind < WeatherKind.Clear || kind >= (WeatherKind)8)
		{
			return WeatherKind.Clear;
		}
		return kind;
	}

	public static WeatherKind Cycle(WeatherKind current, int step)
	{
		return (WeatherKind)(((int)(current + step) % 8 + 8) % 8);
	}

	public void PickRandom(out WeatherKind kind, out float direction)
	{
		kind = (WeatherKind)random.Next(8);
		direction = (float)random.NextDouble() * 360f;
	}

	public void PreviewRandom(out WeatherKind kind, out float direction, out int variation)
	{
		kind = (WeatherKind)previewRandom.Next(8);
		direction = (float)previewRandom.NextDouble() * 360f;
		variation = previewRandom.Next(1, int.MaxValue);
	}

	public static WeatherState Pattern(WeatherKind kind, float direction, int variation)
	{
		WeatherState result = Preset(kind, direction);
		if (variation == 0 || kind == WeatherKind.Clear)
		{
			return result;
		}
		System.Random random = new System.Random(variation);
		float num = Mathf.Lerp(0.65f, 1.15f, (float)random.NextDouble());
		result.Wind *= num;
		result.Turbulence *= num;
		result.Gust *= Mathf.Lerp(0.7f, 1.15f, (float)random.NextDouble());
		result.Cloud *= Mathf.Lerp(0.9f, 1f, (float)random.NextDouble());
		result.Rain *= Mathf.Lerp(0.5f, 1f, (float)random.NextDouble());
		if (kind == WeatherKind.DistantStorm)
		{
			result.Wind = result.Wind.normalized * Mathf.Lerp(5f, 7f, (float)random.NextDouble());
			result.Gust = Mathf.Lerp(1f, 2f, (float)random.NextDouble());
		}
		if (kind == WeatherKind.MarginalVfr)
		{
			result.VisibilityMetres = Mathf.Lerp(2253.0815f, 2735.8848f, (float)random.NextDouble());
		}
		return result;
	}

	public static WeatherKind Classify(WeatherState state)
	{
		if (state.LowCloud > 0.25f)
		{
			return WeatherKind.MarginalVfr;
		}
		if (state.Storm > 0.2f)
		{
			return WeatherKind.DistantStorm;
		}
		if (state.Rain > 0.08f)
		{
			return WeatherKind.LightRain;
		}
		if (state.Cloud > 0.65f)
		{
			return WeatherKind.Overcast;
		}
		if (state.Gust > 1.3f)
		{
			return WeatherKind.Gusty;
		}
		if (state.Wind.magnitude > 3.5f)
		{
			return WeatherKind.Breezy;
		}
		if (!(state.Cloud > 0.12f))
		{
			return WeatherKind.Clear;
		}
		return WeatherKind.PartlyCloudy;
	}

	public void Tick(float dt)
	{
		if (!float.IsNaN(dt) && !float.IsInfinity(dt) && !(dt <= 0f))
		{
			Clock += dt;
			float b = ((float.IsNaN(Intensity) || float.IsInfinity(Intensity)) ? 1f : Mathf.Clamp(Intensity, 0f, 1.5f));
			EffectiveIntensity = Mathf.Lerp(EffectiveIntensity, b, 1f - Mathf.Exp((0f - dt) / 10f));
			if (Automatic && Clock >= nextChange)
			{
				Select((WeatherKind)random.Next(8), (float)random.NextDouble() * 360f, random.Next(1, int.MaxValue));
			}
			if (activeDuration > 0f)
			{
				float num = Mathf.Clamp01((float)((Clock - transitionStart) / (double)activeDuration));
				blended = WeatherState.Blend(from, target, num * num * (3f - 2f * num));
			}
			State = WeatherLimits.Apply(blended, EffectiveIntensity);
		}
	}

	public AirSample Sample(Vector3 position, float groundClearance = 100f)
	{
		AirSample result = StandardAir(position.y - -9f, State.TemperatureOffset);
		result.Wind = WindAt(position, groundClearance);
		return result;
	}

	public static AirSample StandardAir(float altitudeMetres, float offsetKelvin)
	{
		if (float.IsNaN(altitudeMetres) || float.IsInfinity(altitudeMetres))
		{
			altitudeMetres = 0f;
		}
		if (float.IsNaN(offsetKelvin) || float.IsInfinity(offsetKelvin))
		{
			offsetKelvin = 0f;
		}
		double num = Math.Max(-500f, Math.Min(80000f, altitudeMetres));
		double num2 = 288.15 - 0.0065 * Math.Min(11000.0, num);
		double num3 = 101325.0 * Math.Pow(num2 / 288.15, 5.25588);
		if (num > 11000.0)
		{
			num3 *= Math.Exp((0.0 - (num - 11000.0)) * 9.80665 / 62189.38250000001);
		}
		num2 += (double)Math.Max(-30f, Math.Min(30f, offsetKelvin));
		return new AirSample
		{
			TemperatureKelvin = (float)num2,
			PressurePa = (float)num3,
			DensityRatio = (float)(num3 / (287.05 * num2) / 1.225000023841858)
		};
	}

	public Vector3 WindAt(Vector3 p, float clearance = 100f)
	{
		float num = (float)(Clock % 1000000.0);
		float num2 = phase;
		float num3 = Mathf.Sin(num * 0.19f + p.x * 0.0015f + p.z * 0.0007f + num2);
		float num4 = Mathf.Sin(num * 0.13f + p.z * 0.0013f - p.x * 0.0005f + num2 * 2f);
		float num5 = Mathf.Sin(num * 0.11f + p.x * 0.0008f + p.z * 0.0011f + num2 * 3f) * 0.18f;
		float num6 = Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(clearance / 80f)));
		Vector3 vector = new Vector3(num3, num5, num4) * State.Gust;
		if (State.Turbulence > 0f)
		{
			float f = p.x * 0.029f + p.z * 0.017f + p.y * 0.012f + num * 0.87f + num2;
			float f2 = (0f - p.x) * 0.014f + p.z * 0.031f - p.y * 0.018f - num * 0.56f + num2 * 1.7f;
			float f3 = p.x * 0.047f - p.z * 0.022f + p.y * 0.026f + num * 1.32f;
			float num7 = Mathf.Min(1f, State.Turbulence);
			vector.x = State.Gust * (num3 * (1f - 0.45f * num7) + 0.31f * num7 * Mathf.Sin(f2));
			vector.z = State.Gust * (num4 * (1f - 0.45f * num7) + 0.31f * num7 * Mathf.Cos(f));
			vector.y = num5 * State.Gust * (1f - num7) + State.Turbulence * (0.52f * Mathf.Sin(f) + 0.33f * Mathf.Sin(f2) + 0.15f * Mathf.Sin(f3));
		}
		return (State.Wind + vector * num6) * EffectiveIntensity;
	}
}
