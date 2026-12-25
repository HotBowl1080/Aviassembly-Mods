using System;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class StormBackdrop : IDisposable
{
	private static readonly Vector3 Direction = new Vector3(0.4f, 0.14f, 1f).normalized;

	private static readonly Vector3 Right = Vector3.Cross(Vector3.up, Direction).normalized;

	private const float DayPulseSeconds = 0.8f;

	private const float NightPulseSeconds = 1.6f;

	private GameObject root;

	private Camera owner;

	private CloudTerrainEnvelope ground;

	private float ceiling;

	private ParticleSystem glow;

	private ParticleSystemRenderer renderer;

	private readonly ParticleSystem.Particle[] puffs = new ParticleSystem.Particle[7];

	private Material material;

	private Texture2D texture;

	private AudioClip clip;

	private AudioSource audio;

	private double nextFlash = -1.0;

	private double flashAt = -100.0;

	private double thunderAt = -1.0;

	private float pulseSeconds = 0.8f;

	private bool paused;

	public float Flash { get; private set; }

	public Vector3 Position { get; private set; }

	public int ThunderCount { get; private set; }

	public float Distance { get; private set; }

	public static float Pulse(float age)
	{
		return Pulse(age, 0.8f);
	}

	private static float Pulse(float age, float duration)
	{
		if (age <= 0f || age >= duration)
		{
			return 0f;
		}
		float num = Mathf.Sin(age / duration * MathF.PI);
		return num * num;
	}

	internal static Color GlowTint(Color illumination, float daylight, float flash)
	{
		Color a = illumination * new Color(0.25f, 0.29f, 0.35f);
		Color b = illumination * new Color(0.68f, 0.72f, 0.8f);
		return Color.Lerp(a, b, flash * Mathf.Lerp(0.28f, 0.7f, daylight));
	}

	private void Create()
	{
		root = new GameObject("Atmosphere distant storm backdrop");
		texture = WeatherVisuals.SoftTexture(streak: false);
		material = new Material(Shader.Find("Sprites/Default"))
		{
			name = "Atmosphere distant storm",
			mainTexture = texture,
			renderQueue = 2985
		};
		glow = root.AddComponent<ParticleSystem>();
		glow.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = glow.main;
		main.playOnAwake = false;
		main.maxParticles = puffs.Length;
		main.simulationSpace = ParticleSystemSimulationSpace.Local;
		main.scalingMode = ParticleSystemScalingMode.Local;
		main.simulationSpeed = 0f;
		main.startSpeed = 0f;
		main.startSize3D = true;
		ParticleSystem.EmissionModule emission = glow.emission;
		emission.enabled = false;
		ParticleSystem.ShapeModule shape = glow.shape;
		shape.enabled = false;
		glow.useAutoRandomSeed = false;
		glow.randomSeed = 1701u;
		renderer = glow.GetComponent<ParticleSystemRenderer>();
		renderer.sharedMaterial = material;
		glow.Play();
		audio = root.AddComponent<AudioSource>();
		audio.playOnAwake = false;
		audio.loop = false;
		audio.spatialBlend = 0f;
		audio.volume = 0f;
		clip = WeatherVisuals.NoiseClip("Distant soft thunder", 4, thunder: true);
		audio.clip = clip;
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove(Camera.onPreCull, new Camera.CameraCallback(Align));
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine(Camera.onPreCull, new Camera.CameraCallback(Align));
	}

	private void Align(Camera camera)
	{
		if (!(camera != owner) && (bool)root && renderer.enabled)
		{
			Distance = Mathf.Max(1f, Mathf.Min(4500f, camera.farClipPlane * 0.85f));
			Vector3 position = camera.transform.position + Direction * Distance;
			float num = 0.38f * Distance;
			position.y = Mathf.Max(position.y, ground.UpperHeight(position, num) + ceiling + num);
			Position = position;
			root.transform.position = Position;
			root.transform.localScale = Vector3.one * Distance;
		}
	}

	public void Tick(Camera camera, AtmosphereModel model, float dt, float volume, CloudTerrainEnvelope terrain, float cloudCeiling, float visibility)
	{
		if (camera == null)
		{
			return;
		}
		float num = Mathf.Clamp01(model.State.Storm * model.EffectiveIntensity);
		if (nextFlash < 0.0)
		{
			nextFlash = model.Clock + 43.0;
		}
		if (num <= 0.001f)
		{
			if ((bool)root && renderer.enabled)
			{
				renderer.enabled = false;
				audio.Stop();
			}
			if (dt > 0f && model.Clock >= nextFlash)
			{
				nextFlash = model.Clock + 43.0 + (double)(13f * Mathf.Abs(Mathf.Sin((float)model.Clock * 0.13f)));
			}
			thunderAt = -1.0;
			Flash = 0f;
			return;
		}
		if (root == null)
		{
			Create();
		}
		renderer.enabled = true;
		owner = camera;
		ground = terrain;
		ceiling = cloudCeiling;
		Align(camera);
		double clock = model.Clock;
		float num2 = Plugin.Instance?.Clock?.Daylight ?? 1f;
		if (dt > 0f && clock >= nextFlash)
		{
			if (num > 0.15f)
			{
				flashAt = clock;
				thunderAt = clock + 5.0;
				pulseSeconds = Mathf.Lerp(1.6f, 0.8f, num2);
			}
			nextFlash = clock + 43.0 + (double)(13f * Mathf.Abs(Mathf.Sin((float)clock * 0.13f)));
		}
		Flash = Pulse((float)(clock - flashAt), pulseSeconds) * num;
		renderer.enabled = num > 0.001f;
		if (renderer.enabled)
		{
			Color color = GlowTint(DayClock.SkyTint, num2, Flash);
			color.a = num * 0.65f * LowCloudFogPass.Transmission(Vector3.Dot(Position - camera.transform.position, camera.transform.forward), visibility);
			for (int i = 0; i < puffs.Length; i++)
			{
				float num3 = (float)(i - 3) * 0.065f;
				puffs[i] = new ParticleSystem.Particle
				{
					position = Right * num3 + Vector3.up * Mathf.Sin((float)i * 1.7f) * 0.02f,
					startSize3D = new Vector3(0.23f, 0.13f, 0.15f),
					startColor = color,
					startLifetime = 1000f,
					remainingLifetime = 1000f,
					randomSeed = (uint)(i + 1)
				};
			}
			glow.SetParticles(puffs, puffs.Length);
		}
		audio.volume = Mathf.Clamp01(volume) * num * 0.12f;
		if (dt <= 0f)
		{
			if (!paused)
			{
				audio.Pause();
				paused = true;
			}
		}
		else
		{
			if (paused)
			{
				audio.UnPause();
				paused = false;
			}
			if (thunderAt >= 0.0 && clock >= thunderAt)
			{
				if (num > 0.05f)
				{
					audio.Play();
					ThunderCount++;
				}
				thunderAt = -1.0;
			}
		}
		if (num <= 0.001f)
		{
			audio.Stop();
			thunderAt = -1.0;
		}
	}

	public void Dispose()
	{
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove(Camera.onPreCull, new Camera.CameraCallback(Align));
		UnityEngine.Object[] array = new UnityEngine.Object[4] { root, material, texture, clip };
		foreach (UnityEngine.Object obj in array)
		{
			if (obj != null)
			{
				UnityEngine.Object.Destroy(obj);
			}
		}
		root = null;
		owner = null;
		glow = null;
		renderer = null;
		audio = null;
		material = null;
		texture = null;
		clip = null;
		nextFlash = -1.0;
		flashAt = -100.0;
		thunderAt = -1.0;
		Flash = 0f;
		pulseSeconds = 0.8f;
		paused = false;
	}
}
