using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aviassembly.Atmosphere;

public sealed class WeatherVisuals : IDisposable
{
	private GameObject root;

	private ParticleSystem clouds;

	private ParticleSystem rain;

	private ParticleSystem distantRain;

	private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[81];

	private readonly ParticleSystem.Particle[] drops = new ParticleSystem.Particle[1900];

	private readonly ParticleSystem.Particle[] distantDrops = new ParticleSystem.Particle[3000];

	private float rainRefreshTime;

	private Vector3 lastRainEye;

	private bool rainFieldActive;

	private Material cloudMaterial;

	private Material rainMaterial;

	private Texture2D cloudTexture;

	private Texture2D rainTexture;

	private AudioSource rainAudio;

	private AudioClip rainClip;

	private Vector3 drift;

	private Light sun;

	private float originalSun;

	private float lastSun;

	private float originalAmbientStrength;

	private float lastAmbientStrength;

	private float originalReflection;

	private float lastReflection;

	private Quaternion originalRotation;

	private Quaternion lastRotation;

	private Color originalSunColor;

	private Color lastSunColor;

	private float nextSunLookup;

	private Color originalAmbient;

	private Color lastAmbient;

	private Color nativeSky;

	private Color nativeFog;

	private Color lastSky;

	private Color lastFog;

	private bool hasNativeFog;

	private bool hasLighting;

	private Harmony harmony;

	private readonly NightGrade nightGrade = new NightGrade();

	private readonly NightFoliage foliage = new NightFoliage();

	private readonly AirportWindsocks windsocks = new AirportWindsocks();

	private readonly SolarDisc solarDisc = new SolarDisc();

	private readonly StormBackdrop storm = new StormBackdrop();

	private LowCloudMist mist;

	private readonly CloudTerrainEnvelope ground = new CloudTerrainEnvelope();

	private LowCloudFogPass.FogCurve fogCurve;

	public float VisibilityMetres { get; private set; } = 60000f;

	public float CeilingWorldY { get; private set; }

	public float RainAmount { get; private set; }

	public int CloudParticleCount
	{
		get
		{
			if (!clouds)
			{
				return 0;
			}
			return clouds.particleCount;
		}
	}

	internal void TrackGrass(RunwayGenerator[] strips)
	{
		foliage.Track(strips);
	}

	internal static float ShadowSunAmount(float elevation)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.18f, elevation));
	}

	internal static Vector3 SolarDirection(Vector3 bearing, float phase)
	{
		return Vector3.up * Mathf.Cos(phase) + bearing * Mathf.Sin(phase);
	}

	internal float Transmission(float depth)
	{
		if (!(VisibilityMetres >= 59999f))
		{
			return fogCurve.Transmission(depth);
		}
		return 1f;
	}

	public void Install()
	{
		harmony = new Harmony("rylan.aviassembly.atmosphere.weather.visuals");
		WeatherDrawDistance.Install(harmony);
		harmony.Patch(AccessTools.Method(typeof(CustomFog), "Update"), null, new HarmonyMethod(typeof(WeatherVisuals), "FogTint"));
		harmony.Patch(AccessTools.Method(typeof(Chunk), "SpawnAirport"), null, new HarmonyMethod(typeof(WeatherVisuals), "TrackAirportProps"));
		SceneManager.sceneUnloaded += OnSceneUnloaded;
	}

	private static void TrackAirportProps(Chunk __instance)
	{
		Plugin.Instance?.Visuals?.TrackAirport(__instance);
	}

	private void TrackAirport(Chunk chunk)
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		AirportData airportData = (instance ? instance.GetClosestAirport(chunk.transform.position) : null)?.data;
		GameObject gameObject = (((bool)airportData && (bool)airportData.airportPrefab) ? airportData.airportPrefab : chunk.airportPrefab);
		Transform transform = (gameObject ? chunk.transform.Find(gameObject.name + "(Clone)") : null);
		if (!transform)
		{
			transform = chunk.transform;
		}
		foliage.Track(transform);
		windsocks.Track(transform);
	}

	private void OnSceneUnloaded(Scene scene)
	{
		ClearScene();
	}

	private static void FogTint(CustomFog __instance)
	{
		WeatherVisuals weatherVisuals = Plugin.Instance?.Visuals;
		if (weatherVisuals != null && !(weatherVisuals.root == null) && Plugin.InFlight)
		{
			weatherVisuals.nativeSky = __instance.skyColor;
			weatherVisuals.nativeFog = __instance.fogColor;
			weatherVisuals.hasNativeFog = true;
			WeatherState state = Plugin.Instance.Model.State;
			float t = Mathf.Clamp01(state.Cloud * 0.5f + state.Rain * 0.25f);
			Color skyTint = DayClock.SkyTint;
			Shader.SetGlobalColor("_CustomSkyColor", weatherVisuals.lastSky = Plugin.Instance.Clock.TintHorizon(Color.Lerp(weatherVisuals.nativeSky, new Color(0.32f, 0.39f, 0.45f), t), skyTint));
			Shader.SetGlobalColor("_CustomFogColor", weatherVisuals.lastFog = Plugin.Instance.Clock.TintHorizon(Color.Lerp(weatherVisuals.nativeFog, new Color(0.67f, 0.7f, 0.72f), t), skyTint));
		}
	}

	private void Create()
	{
		Chunk[] array = UnityEngine.Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None);
		foreach (Chunk chunk in array)
		{
			if (chunk.airport)
			{
				TrackAirport(chunk);
			}
		}
		Shader shader = Shader.Find("Sprites/Default");
		if (shader == null)
		{
			throw new InvalidOperationException("Required native Sprites/Default shader is unavailable");
		}
		root = new GameObject("Atmosphere Weather");
		cloudTexture = SoftTexture(streak: false);
		rainTexture = SoftTexture(streak: true);
		cloudMaterial = new Material(shader)
		{
			name = "Atmosphere cloud material",
			mainTexture = cloudTexture
		};
		rainMaterial = new Material(shader)
		{
			name = "Atmosphere rain material",
			mainTexture = rainTexture,
			renderQueue = 3010
		};
		clouds = CreateParticles("Cloud deck", cloudMaterial, 81);
		ParticleSystem.MainModule main = clouds.main;
		main.startSize3D = true;
		main.simulationSpeed = 0f;
		clouds.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.View;
		clouds.Play();
		rain = CreateRain("Light rain", drops.Length, 32.5f, 0.16f, 1.45f);
		ParticleSystem.CollisionModule collision = rain.collision;
		collision.enabled = true;
		collision.type = ParticleSystemCollisionType.World;
		collision.mode = ParticleSystemCollisionMode.Collision3D;
		collision.quality = ParticleSystemCollisionQuality.Low;
		collision.lifetimeLoss = 1f;
		collision.enableDynamicColliders = true;
		collision.collidesWith = -1;
		collision.colliderForce = 0f;
		distantRain = CreateRain("Distant rain", distantDrops.Length, 120f, 0.44f, 2.8f);
		rainAudio = root.AddComponent<AudioSource>();
		rainAudio.playOnAwake = false;
		rainAudio.loop = true;
		rainAudio.spatialBlend = 0f;
		rainAudio.volume = 0f;
		rainClip = NoiseClip("Soft rain", 2, thunder: false);
		rainAudio.clip = rainClip;
		rainAudio.Play();
		originalAmbient = (lastAmbient = RenderSettings.ambientLight);
		originalAmbientStrength = (lastAmbientStrength = RenderSettings.ambientIntensity);
		originalReflection = (lastReflection = RenderSettings.reflectionIntensity);
		hasLighting = true;
		nextSunLookup = 0f;
	}

	private ParticleSystem CreateParticles(string name, Material material, int count)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(root.transform, worldPositionStays: false);
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.playOnAwake = false;
		main.maxParticles = count;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.startLifetime = 1000f;
		main.startSpeed = 0f;
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.enabled = false;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.enabled = false;
		particleSystem.useAutoRandomSeed = false;
		particleSystem.randomSeed = 1701u;
		particleSystem.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
		return particleSystem;
	}

	private ParticleSystem CreateRain(string name, int capacity, float radius, float size, float lifetime)
	{
		ParticleSystem particleSystem = CreateParticles(name, rainMaterial, capacity);
		ParticleSystem.MainModule main = particleSystem.main;
		main.startLifetime = lifetime;
		main.startSize = size;
		main.startColor = Color.clear;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.enabled = true;
		shape.shapeType = ParticleSystemShapeType.Box;
		shape.scale = new Vector3(radius * 2f, 2f, radius * 2f);
		ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
		component.renderMode = ParticleSystemRenderMode.Stretch;
		component.lengthScale = 2.2f;
		component.velocityScale = 0.018f;
		component.cameraVelocityScale = 0.012f;
		ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
		velocityOverLifetime.enabled = true;
		velocityOverLifetime.space = ParticleSystemSimulationSpace.World;
		return particleSystem;
	}

	public void Tick(Camera camera, AtmosphereModel model, float dt, float volume)
	{
		if (camera == null)
		{
			return;
		}
		if (root == null)
		{
			Create();
		}
		WeatherState state = model.State;
		drift += state.Wind * model.EffectiveIntensity * Mathf.Max(0f, dt) * 0.2f;
		windsocks.Tick(model, dt);
		Vector3 position = camera.transform.position;
		float num = Mathf.Clamp01(state.LowCloud * model.EffectiveIntensity);
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (!ground.Refresh(instance ? instance.transform.position : position, state.Cloud > 0f || state.Storm > 0f))
		{
			ClearScene();
			return;
		}
		float num2 = (CeilingWorldY = ground.LocalHeight + state.CeilingMetresAgl);
		float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(660f, 950f, position.y - num2));
		VisibilityMetres = Mathf.Max(2253.0815f, WeatherLimits.BlendVisibility(60000f, state.VisibilityMetres, t));
		fogCurve = new LowCloudFogPass.FogCurve(VisibilityMetres);
		storm.Tick(camera, model, dt, volume, ground, state.CeilingMetresAgl, VisibilityMetres);
		if (state.Cloud > 0f)
		{
			DrawClouds(camera, state, position, num);
		}
		else if (clouds.particleCount != 0)
		{
			clouds.Clear();
		}
		if ((VisibilityMetres < 59999f || DayClock.SkyTint != Color.white) && mist == null)
		{
			mist = new LowCloudMist();
		}
		mist?.Draw(camera, VisibilityMetres);
		RainAmount = state.Rain * model.EffectiveIntensity * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((num2 + Mathf.Lerp(230f, 920f, num) - position.y) / 100f));
		if (rain.collision.enabled == Plugin.LowQuality)
		{
			ParticleSystem.CollisionModule collision = rain.collision;
			collision.enabled = !Plugin.LowQuality;
		}
		if (RainAmount > 0.0001f || rain.particleCount > 0 || distantRain.particleCount > 0 || rain.emission.enabled)
		{
			Vector3 fall = model.WindAt(position, TerrainField.Clearance(position)) + Vector3.down * Mathf.Lerp(60f, 76f, num);
			rainRefreshTime += dt;
			bool flag = !rainFieldActive || dt <= 0f || rainRefreshTime >= (Plugin.LowQuality ? (1f / 15f) : (1f / 30f)) || (position - lastRainEye).sqrMagnitude >= 16f || (RainAmount <= 0.0001f && rain.emission.enabled);
			if (flag)
			{
				rainRefreshTime = 0f;
				lastRainEye = position;
			}
			rainFieldActive = true;
			UpdateRain(rain, drops, position, fall, num, distant: false, flag);
			UpdateRain(distantRain, distantDrops, position, fall, num, distant: true, flag);
		}
		else
		{
			rainFieldActive = false;
		}
		rainAudio.volume = Mathf.Clamp01(volume) * RainAmount * Mathf.Lerp(0.15f, 0.32f, num);
		float num4 = 1f - state.Cloud * 0.2f - state.Rain * 0.08f;
		DayClock dayClock = Plugin.Instance?.Clock;
		float num5 = dayClock?.Daylight ?? 1f;
		Color color = dayClock?.Tint ?? Color.white;
		float num6 = dayClock?.NightCloudCover(state) ?? 0f;
		float num7 = dayClock?.ClearNightAmount(state) ?? 0f;
		foliage.Apply(num5);
		nightGrade.Apply(camera, 1f - num5);
		RenderSettings.ambientLight = (lastAmbient = Color.Lerp(new Color(0.112f, 0.125f, 0.15f), originalAmbient * color, num5) * (num4 * (1f - 0.12f * num6) * (1f - 0.35f * num7)));
		RenderSettings.ambientIntensity = (lastAmbientStrength = originalAmbientStrength * Mathf.Lerp(0.67f, 1f, num5));
		RenderSettings.reflectionIntensity = (lastReflection = originalReflection * Mathf.Lerp(0.35f, 1f, num5) * (1f - 0.29f * num7));
		Light light = RenderSettings.sun;
		if ((bool)light && light.type == LightType.Directional && light != sun)
		{
			BindSun(light);
		}
		if (!sun && Time.unscaledTime >= nextSunLookup)
		{
			nextSunLookup = Time.unscaledTime + 2f;
			Light light2 = null;
			Light[] array = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
			foreach (Light light3 in array)
			{
				if (light3.isActiveAndEnabled && light3.type == LightType.Directional && (!light2 || light3.intensity > light2.intensity))
				{
					light2 = light3;
				}
			}
			if ((bool)light2)
			{
				BindSun(light2);
			}
		}
		if ((bool)sun)
		{
			Vector3 vector = Vector3.ProjectOnPlane(originalRotation * Vector3.forward, Vector3.up);
			vector = ((vector.sqrMagnitude > 0.001f) ? vector.normalized : Vector3.forward);
			Vector3 toSun = SolarDirection(vector, dayClock?.Phase ?? 0f);
			float y = toSun.y;
			solarDisc.Set(camera, toSun, Mathf.Clamp01(num + state.Cloud * 0.44f), Color.Lerp(new Color(1f, 0.55f, 0.32f), new Color(1f, 0.97f, 0.85f), num5));
			Vector3 vector2 = Vector3.Lerp(b: new Vector3(toSun.x, Mathf.Max(0.12f, toSun.y), toSun.z), a: new Vector3(0.45f, 0.78f, -0.47f), t: num5);
			sun.transform.rotation = (lastRotation = Quaternion.LookRotation(-vector2, vector));
			sun.color = (lastSunColor = originalSunColor * Color.Lerp(new Color(0.64f, 0.695f, 0.8f), color, num5));
			sun.intensity = (lastSun = originalSun * num4 * Mathf.Max(0.194f * (1f - num5) * (1f - 0.28f * num6) * (1f - 0.44f * num7), ShadowSunAmount(y)));
		}
	}

	private void DrawClouds(Camera camera, WeatherState state, Vector3 eye, float heavy)
	{
		Vector3 forward = camera.transform.forward;
		int num = Mathf.FloorToInt((eye.x - drift.x) / 650f);
		int num2 = Mathf.FloorToInt((eye.z - drift.z) / 650f);
		int num3 = 0;
		float num4 = Mathf.Lerp(110f, 240f, heavy);
		float num5 = Mathf.Lerp(0.35f, 0.82f, heavy);
		Vector3 startSize3D = new Vector3(1050f, Mathf.Lerp(320f, 460f, heavy), 650f);
		float radius = new Vector2(startSize3D.x, startSize3D.y).magnitude * 0.5f;
		Transform transform = camera.transform;
		float num6 = (Mathf.Abs(transform.right.y) * startSize3D.x + Mathf.Abs(transform.up.y) * startSize3D.y) * 0.5f;
		Color color = DayClock.SkyTint * Color.Lerp(new Color(0.94f, 0.94f, 0.9f), new Color(0.62f, 0.67f, 0.71f), state.Rain * 0.5f);
		for (int i = -4; i <= 4; i++)
		{
			for (int j = -4; j <= 4; j++)
			{
				int num7 = num + i;
				int num8 = num2 + j;
				float num9 = Mathf.PerlinNoise((float)num7 * 0.73f + 12f, (float)num8 * 0.69f + 27f);
				Vector3 vector = new Vector3(((float)num7 + 0.5f) * 650f + drift.x, 0f, ((float)num8 + 0.5f) * 650f + drift.z);
				float magnitude = new Vector2(vector.x - eye.x, vector.z - eye.z).magnitude;
				float num10 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2000f, 2850f, magnitude));
				float num11 = state.Cloud * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(num9 * 0.7f - 0.1f, num9 * 0.7f + 0.25f, state.Cloud));
				if (!(num11 * num10 <= 0f))
				{
					vector.y = ground.UpperHeight(vector, radius) + state.CeilingMetresAgl + num6 + num9 * num4;
					float num12 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(50f, 300f, Vector3.Distance(vector, eye)));
					float num13 = Transmission(Vector3.Dot(vector - eye, forward));
					color.a = num11 * num10 * num12 * num5 * num13;
					particles[num3++] = new ParticleSystem.Particle
					{
						position = vector,
						startSize3D = startSize3D,
						startColor = color,
						remainingLifetime = 1000f,
						startLifetime = 1000f,
						randomSeed = (uint)(num3 + 1)
					};
				}
			}
		}
		clouds.SetParticles(particles, num3);
	}

	private void BindSun(Light light)
	{
		ReleaseSun();
		sun = light;
		originalRotation = (lastRotation = sun.transform.rotation);
		originalSunColor = (lastSunColor = sun.color);
		originalSun = (lastSun = sun.intensity);
	}

	private void ReleaseSun()
	{
		if ((bool)sun)
		{
			if (Quaternion.Angle(sun.transform.rotation, lastRotation) < 0.05f)
			{
				sun.transform.rotation = originalRotation;
			}
			if (sun.color == lastSunColor)
			{
				sun.color = originalSunColor;
			}
			if (Mathf.Approximately(sun.intensity, lastSun))
			{
				sun.intensity = originalSun;
			}
			sun = null;
		}
	}

	private void UpdateRain(ParticleSystem field, ParticleSystem.Particle[] buffer, Vector3 eye, Vector3 fall, float heavy, bool distant, bool refresh)
	{
		float num = (distant ? 120f : 32.5f);
		float num2 = (distant ? 76 : 35);
		field.transform.position = eye + Vector3.up * (num2 - 5f);
		ParticleSystem.EmissionModule emission = field.emission;
		emission.enabled = RainAmount > 0.0001f;
		emission.rateOverTime = (Plugin.LowQuality ? 0.32f : 1f) * RainAmount * (distant ? Mathf.Lerp(850f, 1680f, heavy) : Mathf.Lerp(880f, 1550f, heavy));
		ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = field.velocityOverLifetime;
		velocityOverLifetime.x = fall.x;
		velocityOverLifetime.y = fall.y;
		velocityOverLifetime.z = fall.z;
		if (emission.enabled && !field.isPlaying)
		{
			field.Play();
		}
		if (!refresh)
		{
			return;
		}
		int num3 = field.GetParticles(buffer);
		if (RainAmount <= 0.0001f)
		{
			field.Clear();
			return;
		}
		float num4 = (distant ? Mathf.Lerp(0.15f, 0.24f, heavy) : Mathf.Lerp(0.23f, 0.36f, heavy)) * Mathf.Clamp01(RainAmount * 2f);
		Color color = DayClock.SkyTint * new Color(0.8f, 0.88f, 0.94f);
		float num5 = (distant ? 22f : Mathf.Lerp(2f, 8f, heavy));
		float num6 = (distant ? 42f : Mathf.Lerp(5f, 16f, heavy));
		float a = num5 * num5;
		float b = num6 * num6;
		for (int i = 0; i < num3; i++)
		{
			Vector3 vector = WrapRain(buffer[i].position - eye, num, num2);
			buffer[i].position = eye + vector;
			float num7 = Mathf.Max(Mathf.Abs(vector.x), Mathf.Abs(vector.z));
			float num8 = Mathf.Clamp01(Mathf.Min(num - num7, num2 - Mathf.Abs(vector.y)) / (distant ? 22f : 8f));
			float sqrMagnitude = vector.sqrMagnitude;
			num8 *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, sqrMagnitude));
			color.a = num4 * num8;
			buffer[i].startColor = color;
		}
		if (num3 > 0)
		{
			field.SetParticles(buffer, num3);
		}
	}

	private static Vector3 WrapRain(Vector3 p, float radius, float height)
	{
		return new Vector3(Mathf.Repeat(p.x + radius, 2f * radius) - radius, Mathf.Repeat(p.y + height, 2f * height) - height, Mathf.Repeat(p.z + radius, 2f * radius) - radius);
	}

	public static Vector3 WrapRain(Vector3 local)
	{
		return WrapRain(local, 32.5f, 35f);
	}

	public static Texture2D SoftTexture(bool streak)
	{
		int num = (streak ? 8 : 96);
		int num2 = (streak ? 64 : 96);
		Texture2D texture2D = new Texture2D(num, num2, TextureFormat.RGBA32, mipChain: false)
		{
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			name = (streak ? "Rain streak" : "Soft cloud")
		};
		Color[] array = new Color[num * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = ((float)j + 0.5f) / (float)num * 2f - 1f;
				float num4 = ((float)i + 0.5f) / (float)num2 * 2f - 1f;
				float num5 = Mathf.Clamp01(1f - num3 * num3 - num4 * num4);
				float a = (streak ? (Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(num3)), 2f) * Mathf.Clamp01(1f - Mathf.Abs(num4))) : (num5 * num5 * Mathf.Lerp(0.6f, 1f, Mathf.PerlinNoise(num3 * 3f + 8f, num4 * 3f + 8f))));
				array[i * num + j] = new Color(1f, 1f, 1f, a);
			}
		}
		texture2D.SetPixels(array);
		texture2D.Apply();
		return texture2D;
	}

	public static AudioClip NoiseClip(string name, int seconds, bool thunder)
	{
		float[] array = new float[22050 * seconds];
		System.Random random = new System.Random(1701);
		float num = 0f;
		for (int i = 0; i < array.Length; i++)
		{
			float b = (float)random.NextDouble() * 2f - 1f;
			num = Mathf.Lerp(num, b, thunder ? 0.015f : 0.25f);
			float num2 = (thunder ? Mathf.Sin(MathF.PI * (float)i / (float)array.Length) : Mathf.Min(1f, Mathf.Min((float)i / 200f, (float)(array.Length - 1 - i) / 200f)));
			array[i] = num * num2 * 0.35f;
		}
		AudioClip audioClip = AudioClip.Create(name, array.Length, 1, 22050, stream: false);
		audioClip.SetData(array, 0);
		return audioClip;
	}

	public void ClearScene()
	{
		if ((object)root == null)
		{
			return;
		}
		nightGrade.Release();
		foliage.Restore();
		solarDisc.Release();
		storm.Dispose();
		windsocks.Clear();
		mist?.Dispose();
		mist = null;
		VisibilityMetres = 60000f;
		CeilingWorldY = 0f;
		ground.Clear();
		if (hasLighting)
		{
			if (RenderSettings.ambientLight == lastAmbient)
			{
				RenderSettings.ambientLight = originalAmbient;
			}
			if (Mathf.Approximately(RenderSettings.ambientIntensity, lastAmbientStrength))
			{
				RenderSettings.ambientIntensity = originalAmbientStrength;
			}
			if (Mathf.Approximately(RenderSettings.reflectionIntensity, lastReflection))
			{
				RenderSettings.reflectionIntensity = originalReflection;
			}
			ReleaseSun();
			hasLighting = false;
		}
		if (hasNativeFog)
		{
			if (Shader.GetGlobalColor("_CustomSkyColor") == lastSky)
			{
				Shader.SetGlobalColor("_CustomSkyColor", nativeSky);
			}
			if (Shader.GetGlobalColor("_CustomFogColor") == lastFog)
			{
				Shader.SetGlobalColor("_CustomFogColor", nativeFog);
			}
			hasNativeFog = false;
		}
		UnityEngine.Object[] array = new UnityEngine.Object[6] { root, cloudMaterial, rainMaterial, cloudTexture, rainTexture, rainClip };
		foreach (UnityEngine.Object obj in array)
		{
			if (obj != null)
			{
				UnityEngine.Object.Destroy(obj);
			}
		}
		root = null;
		clouds = (rain = (distantRain = null));
		rainAudio = null;
		sun = null;
		drift = Vector3.zero;
		RainAmount = 0f;
		rainFieldActive = false;
		rainRefreshTime = 0f;
		cloudMaterial = (rainMaterial = null);
		cloudTexture = (rainTexture = null);
		rainClip = null;
	}

	public void Dispose()
	{
		SceneManager.sceneUnloaded -= OnSceneUnloaded;
		ClearScene();
		harmony?.UnpatchSelf();
	}
}
