using System;
using BepInEx.Configuration;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class DayClock
{
	private const int DayMinutes = 1440;

	internal static readonly float[] Rates = new float[6] { 0.25f, 0.5f, 1f, 2f, 4f, 8f };

	private readonly ConfigEntry<float> savedMinutes;

	private readonly ConfigEntry<float> rate;

	private readonly ConfigEntry<bool> locked;

	private double minutes;

	private float checkpoint;

	private bool dirty;

	internal float Minutes => (float)minutes;

	internal float Rate
	{
		get
		{
			if (!FlightTelemetry.Finite(rate.Value))
			{
				return 1f;
			}
			return rate.Value;
		}
	}

	internal bool Locked => locked.Value;

	internal string Display
	{
		get
		{
			int num = (int)minutes;
			return (num / 60).ToString("00") + ":" + (num % 60).ToString("00");
		}
	}

	internal float Phase => (Minutes - 720f) * MathF.PI / 720f;

	internal float Daylight => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.22f, 0.43f, Mathf.Cos(Phase)));

	internal Color Tint
	{
		get
		{
			float f = Mathf.Cos(Phase);
			return Color.Lerp(Color.Lerp(new Color(0.29f, 0.31f, 0.34f), Color.white, Daylight), t: (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Abs(f) / 0.43f))) * 0.68f, b: new Color(0.84f, 0.48f, 0.36f));
		}
	}

	internal static Color SkyTint
	{
		get
		{
			Plugin instance = Plugin.Instance;
			if (instance?.Clock == null || instance.Model == null)
			{
				return Color.white;
			}
			return instance.Clock.WeatherTint(instance.Model.State);
		}
	}

	internal DayClock(ConfigFile config)
	{
		savedMinutes = config.Bind("Time", "MinuteOfDay", 720f, new ConfigDescription("Local clock in minutes after midnight.", new AcceptableValueRange<float>(0f, 1440f)));
		rate = config.Bind("Time", "CycleSpeed", 1f, new ConfigDescription("Day cycle speed. At 1x a day lasts 24 minutes of play.", new AcceptableValueRange<float>(0.25f, 8f)));
		locked = config.Bind("Time", "LockTime", defaultValue: false, "Hold the current time until unlocked.");
		minutes = (FlightTelemetry.Finite(savedMinutes.Value) ? Mathf.Repeat(savedMinutes.Value, 1440f) : 720f);
	}

	internal void Tick(float seconds, bool playing)
	{
		if (!playing)
		{
			Save();
		}
		else if (!Locked && !(seconds <= 0f) && FlightTelemetry.Finite(seconds))
		{
			minutes = (minutes + (double)(seconds * Rate)) % 1440.0;
			dirty = true;
			checkpoint += seconds;
			if (checkpoint >= 30f)
			{
				Save();
			}
		}
	}

	internal void SetMinutes(float value)
	{
		if (FlightTelemetry.Finite(value))
		{
			minutes = Mathf.Repeat(value, 1440f);
			dirty = true;
			Save();
		}
	}

	internal void ChangeRate(int direction)
	{
		if (direction > 0)
		{
			float[] rates = Rates;
			foreach (float num in rates)
			{
				if (num > Rate)
				{
					rate.Value = num;
					break;
				}
			}
		}
		else
		{
			for (int num2 = Rates.Length - 1; num2 >= 0; num2--)
			{
				if (Rates[num2] < Rate)
				{
					rate.Value = Rates[num2];
					break;
				}
			}
		}
		Save();
	}

	internal void ToggleLock()
	{
		locked.Value = !Locked;
		Save();
	}

	internal void Save()
	{
		if (dirty)
		{
			savedMinutes.Value = Minutes;
			dirty = false;
			checkpoint = 0f;
		}
	}

	private static float CloudObscuration(WeatherState weather)
	{
		return Mathf.Clamp01(0.4f * weather.Cloud + 0.85f * weather.Rain);
	}

	internal float NightCloudCover(WeatherState weather)
	{
		return (1f - Daylight) * CloudObscuration(weather);
	}

	internal float ClearNightAmount(WeatherState weather)
	{
		return (1f - Daylight) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.6f, CloudObscuration(weather))));
	}

	private Color WeatherTint(WeatherState weather)
	{
		Color tint = Tint;
		float num = (1f - 0.57f * NightCloudCover(weather)) * (1f - 0.43f * ClearNightAmount(weather));
		return new Color(tint.r * num, tint.g * num, tint.b * num, tint.a);
	}

	internal Color TintHorizon(Color native, Color skyTint)
	{
		Color a = native * skyTint;
		float grayscale = a.grayscale;
		return Color.Lerp(a, new Color(grayscale * 0.92f, grayscale, grayscale * 1.07f, native.a), (1f - Daylight) * 0.86f);
	}
}
