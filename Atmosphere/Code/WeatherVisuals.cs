using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class WeatherVisuals : IDisposable
{
	private GameObject root;

	private GameObject veilRoot;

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

	private Image veil;

	private AudioSource rainAudio;

	private AudioClip rainClip;

	private Vector3 drift;

	private Light sun;

	private Light twilightFill;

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

	private readonly SolarDisc solarDisc = new SolarDisc();

	private readonly StormBackdrop storm = new StormBackdrop();

	private LowCloudMist mist;

	public float LowVisibility { get; private set; }

	public float InteriorOpacity { get; private set; }

	public float RainAmount { get; private set; }

	public int CloudParticleCount
	{
		get
		{
			if (!(clouds == null))
			{
				return clouds.particleCount;
			}
			return 0;
		}
	}

	public Canvas VeilCanvas
	{
		get
		{
			if (!(veilRoot == null))
			{
				return veilRoot.GetComponent<Canvas>();
			}
			return null;
		}
	}

	public static float CloudBase(Vector3 p)
	{
		return CloudBase(p, 0f);
	}

	public static float CloudBase(Vector3 p, float lowCloud)
	{
		return Mathf.Max(-4f, TerrainField.SmoothHeight(p)) + Mathf.Lerp(450f, 100f, lowCloud);
	}

	public static float Interior(float height, float cloudBase, float coverage)
	{
		return 0f;
	}

	public void Install()
	{
		harmony = new Harmony("rylan.aviassembly.atmosphere.visuals");
		harmony.Patch(AccessTools.Method(typeof(CustomFog), "Update"), null, new HarmonyMethod(typeof(WeatherVisuals), "FogTint"));
		SceneManager.sceneUnloaded += OnSceneUnloaded;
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
			Shader.SetGlobalColor("_CustomSkyColor", weatherVisuals.lastSky = Plugin.Instance.Clock.TintHorizon(Color.Lerp(weatherVisuals.nativeSky, new Color(0.32f, 0.39f, 0.45f), t)));
			Shader.SetGlobalColor("_CustomFogColor", weatherVisuals.lastFog = Plugin.Instance.Clock.TintHorizon(Color.Lerp(weatherVisuals.nativeFog, new Color(0.67f, 0.7f, 0.72f), t)));
		}
	}

	private void Create()
	{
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
		veilRoot = new GameObject("Atmosphere cloud interior", typeof(RectTransform), typeof(Canvas));
		Canvas component = veilRoot.GetComponent<Canvas>();
		component.renderMode = RenderMode.ScreenSpaceOverlay;
		component.sortingOrder = -20;
		GameObject gameObject = new GameObject("Cloud scattering", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		gameObject.transform.SetParent(veilRoot.transform, worldPositionStays: false);
		RectTransform rectTransform = (RectTransform)gameObject.transform;
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		veil = gameObject.GetComponent<Image>();
		veil.raycastTarget = false;
		veil.color = Color.clear;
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
		component.lengthScale = 4.3f;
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
		storm.Tick(camera, model, dt, volume);
		WeatherState state = model.State;
		drift += state.Wind * model.EffectiveIntensity * Mathf.Max(0f, dt) * 0.2f;
		Vector3 position = camera.transform.position;
		float num = Mathf.Clamp01(state.LowCloud * model.EffectiveIntensity);
		float num2 = CloudBase(position, num);
		LowVisibility = num * LowCloudMist.Density(position.y - num2);
		Vector3 forward = camera.transform.forward;
		int num3 = Mathf.FloorToInt((position.x - drift.x) / 650f);
		int num4 = Mathf.FloorToInt((position.z - drift.z) / 650f);
		int num5 = 0;
		float num6 = Mathf.Lerp(110f, 270f, num);
		float num7 = Mathf.Lerp(60f, 250f, num);
		float a = Mathf.Lerp(900f, 20f, num);
		float b = Mathf.Lerp(1600f, 480f, num);
		float num8 = Mathf.Lerp(0.35f, 0.82f, num);
		Vector3 startSize3D = new Vector3(1050f, Mathf.Lerp(320f, 650f, num), 650f);
		Color color = DayClock.SkyTint * Color.Lerp(new Color(0.94f, 0.94f, 0.9f), new Color(0.62f, 0.67f, 0.71f), state.Rain * 0.5f);
		for (int i = -4; i <= 4; i++)
		{
			for (int j = -4; j <= 4; j++)
			{
				int num9 = num3 + i;
				int num10 = num4 + j;
				float num11 = Mathf.PerlinNoise((float)num9 * 0.73f + 12f, (float)num10 * 0.69f + 27f);
				Vector3 vector = new Vector3(((float)num9 + 0.5f) * 650f + drift.x, 0f, ((float)num10 + 0.5f) * 650f + drift.z);
				vector.y = CloudBase(vector, num) + num6 + (num11 - 0.5f) * num7;
				float magnitude = new Vector2(vector.x - position.x, vector.z - position.z).magnitude;
				float num12 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2000f, 2850f, magnitude));
				float num13 = state.Cloud * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(num11 * 0.7f - 0.1f, num11 * 0.7f + 0.25f, state.Cloud));
				float num14 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, Vector3.Distance(vector, position)));
				float num15 = LowCloudFogPass.Transmission(Vector3.Dot(vector - position, forward), LowVisibility);
				color.a = num13 * num12 * num14 * num8 * num15;
				particles[num5++] = new ParticleSystem.Particle
				{
					position = vector,
					startSize3D = startSize3D,
					startColor = color,
					remainingLifetime = 1000f,
					startLifetime = 1000f,
					randomSeed = (uint)(num5 + 1)
				};
			}
		}
		clouds.SetParticles(particles, num5);
		if ((num > 0.001f || DayClock.SkyTint != Color.white) && mist == null)
		{
			mist = new LowCloudMist();
		}
		mist?.Draw(camera, num2, num);
		InteriorOpacity = Interior(position.y, num2, state.Cloud);
		veil.color = new Color(0.7f, 0.75f, 0.79f, InteriorOpacity);
		RainAmount = state.Rain * model.EffectiveIntensity * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((num2 + Mathf.Lerp(230f, 920f, num) - position.y) / 100f));
		if (RainAmount > 0.0001f || rain.particleCount > 0 || distantRain.particleCount > 0 || rain.emission.enabled)
		{
			Vector3 fall = model.WindAt(position, TerrainField.Clearance(position)) + Vector3.down * Mathf.Lerp(60f, 76f, num);
			rainRefreshTime += dt;
			bool flag = !rainFieldActive || dt <= 0f || rainRefreshTime >= 1f / 30f || (position - lastRainEye).sqrMagnitude >= 16f || (RainAmount <= 0.0001f && rain.emission.enabled);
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
		float num16 = 1f - state.Cloud * 0.2f - state.Rain * 0.08f;
		if (RenderSettings.ambientLight != lastAmbient)
		{
			originalAmbient = RenderSettings.ambientLight;
		}
		DayClock dayClock = Plugin.Instance?.Clock;
		float num17 = dayClock?.Daylight ?? 1f;
		Color skyTint = DayClock.SkyTint;
		foliage.Apply(num17);
		nightGrade.Apply(camera, 1f - num17);
		if (!Mathf.Approximately(RenderSettings.ambientIntensity, lastAmbientStrength))
		{
			originalAmbientStrength = RenderSettings.ambientIntensity;
		}
		if (!Mathf.Approximately(RenderSettings.reflectionIntensity, lastReflection))
		{
			originalReflection = RenderSettings.reflectionIntensity;
		}
		RenderSettings.ambientLight = (lastAmbient = originalAmbient * skyTint * num16);
		RenderSettings.ambientIntensity = (lastAmbientStrength = originalAmbientStrength * Mathf.Lerp(0.44f, 1f, num17));
		RenderSettings.reflectionIntensity = (lastReflection = originalReflection * Mathf.Lerp(0.19f, 1f, num17));
		Light light = RenderSettings.sun;
		if ((bool)light && light != sun)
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
				if (light3 != twilightFill && light3.isActiveAndEnabled && light3.type == LightType.Directional && (!light2 || light3.intensity > light2.intensity))
				{
					light2 = light3;
				}
			}
			if ((bool)light2)
			{
				BindSun(light2);
			}
		}
		if (!sun)
		{
			if ((bool)twilightFill)
			{
				twilightFill.intensity = 0f;
			}
			return;
		}
		if (!Mathf.Approximately(sun.intensity, lastSun))
		{
			originalSun = sun.intensity;
		}
		if (sun.color != lastSunColor)
		{
			originalSunColor = sun.color;
		}
		if (Quaternion.Angle(sun.transform.rotation, lastRotation) > 0.05f)
		{
			originalRotation = sun.transform.rotation;
		}
		Quaternion quaternion = originalRotation;
		if ((quaternion * Vector3.forward).y > -0.1f)
		{
			quaternion = Quaternion.Euler(50f, originalRotation.eulerAngles.y, 0f);
		}
		Vector3 vector2 = Vector3.ProjectOnPlane(quaternion * Vector3.forward, Vector3.up);
		vector2 = ((vector2.sqrMagnitude > 0.001f) ? vector2.normalized : Vector3.forward);
		Quaternion quaternion2 = Quaternion.AngleAxis((dayClock?.Phase ?? 0f) * 57.29578f, vector2) * quaternion;
		Vector3 vector3 = -(quaternion2 * Vector3.forward);
		float y = vector3.y;
		solarDisc.Set(camera, vector3, Mathf.Clamp01(num + state.Cloud * 0.44f), Color.Lerp(new Color(1f, 0.55f, 0.32f), new Color(1f, 0.97f, 0.85f), num17));
		sun.transform.rotation = (lastRotation = quaternion2);
		sun.color = (lastSunColor = originalSunColor * skyTint);
		float num18 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.16f, y));
		sun.intensity = (lastSun = originalSun * num16 * Mathf.Lerp(0.32f, 1f, num17) * num18);
		float num19 = 0.54f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.16f, 0f - y));
		float num20 = (1f - num17) * (0.27f + 0.37f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Abs(y) / 0.38f))));
		if (!twilightFill)
		{
			GameObject gameObject = new GameObject("Twilight skylight");
			gameObject.transform.SetParent(root.transform, worldPositionStays: false);
			twilightFill = gameObject.AddComponent<Light>();
			twilightFill.type = LightType.Directional;
			twilightFill.shadows = LightShadows.None;
			twilightFill.renderMode = LightRenderMode.ForcePixel;
		}
		float num21 = num20 + num19;
		float num22 = ((num21 > 0f) ? (num19 / num21) : 0f);
		Quaternion quaternion3 = Quaternion.Euler(68f, 25f, 0f);
		twilightFill.transform.rotation = ((num22 > 0f) ? Quaternion.Slerp(quaternion3, Quaternion.LookRotation(vector3), num22) : quaternion3);
		twilightFill.cullingMask = sun.cullingMask;
		Color a2 = Color.Lerp(new Color(0.85f, 0.9f, 1f), new Color(0.94f, 0.72f, 0.63f), num17);
		twilightFill.color = Color.Lerp(a2, originalSunColor * new Color(0.88f, 0.93f, 1f), num22);
		twilightFill.intensity = originalSun * num16 * num21;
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
		emission.rateOverTime = RainAmount * (distant ? Mathf.Lerp(850f, 1680f, heavy) : Mathf.Lerp(880f, 1550f, heavy));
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
		float num4 = (distant ? Mathf.Lerp(0.3f, 0.48f, heavy) : Mathf.Lerp(0.4f, 0.62f, heavy)) * Mathf.Clamp01(RainAmount * 2f);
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
		mist?.Dispose();
		mist = null;
		LowVisibility = 0f;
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
		if ((bool)twilightFill)
		{
			twilightFill.enabled = false;
		}
		twilightFill = null;
		UnityEngine.Object[] array = new UnityEngine.Object[7] { root, veilRoot, cloudMaterial, rainMaterial, cloudTexture, rainTexture, rainClip };
		foreach (UnityEngine.Object obj in array)
		{
			if (obj != null)
			{
				UnityEngine.Object.Destroy(obj);
			}
		}
		root = (veilRoot = null);
		clouds = (rain = (distantRain = null));
		veil = null;
		rainAudio = null;
		sun = null;
		drift = Vector3.zero;
		float interiorOpacity = (RainAmount = 0f);
		InteriorOpacity = interiorOpacity;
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
