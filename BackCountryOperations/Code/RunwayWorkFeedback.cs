using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class RunwayWorkFeedback : MonoBehaviour
{
	private const float Duration = 2.6f;

	private static Material dustMaterial;

	private static Texture2D dustTexture;

	private static AudioClip rollerSound;

	internal static void Play(Airport site, bool grading = false)
	{
		if (site != null && (bool)Singleton<PlaneContainer>.Instance && (RegionalRunwayWorks.TryWorkPoint(site, out var point) || OpeningAirfields.TryRunwayPoint(site, new Vector3(0f, 0f, 18f), out point)))
		{
			RunwayWorkFeedback runwayWorkFeedback = Create(point);
			runwayWorkFeedback.StartCoroutine(runwayWorkFeedback.WaitForMap(grading));
		}
	}

	internal static void PlayAt(Vector3 position, bool grading = false, bool sound = true)
	{
		Create(position).Begin(grading, sound);
	}

	private static RunwayWorkFeedback Create(Vector3 position)
	{
		GameObject gameObject = new GameObject("Runway crew at work");
		gameObject.transform.SetPositionAndRotation(position + Vector3.up * 0.49f, Quaternion.Euler(-90f, 0f, 0f));
		return gameObject.AddComponent<RunwayWorkFeedback>();
	}

	private IEnumerator WaitForMap(bool grading)
	{
		float deadline = Time.unscaledTime + 30f;
		while ((bool)Singleton<GameManager>.Instance && Singleton<GameManager>.Instance.modalsOpen && Time.unscaledTime < deadline && GameManager.gameMode == GameMode.Flying)
		{
			yield return null;
		}
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (GameManager.gameMode == GameMode.Flying && (bool)instance && Time.unscaledTime < deadline && (instance.transform.position - transform.position).sqrMagnitude < 176400f)
		{
			Begin(grading, sound: true);
		}
		else
		{
			UnityEngine.Object.Destroy(gameObject);
		}
	}

	private void Begin(bool grading, bool sound)
	{
		if ((bool)DustMaterial())
		{
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.loop = false;
			main.playOnAwake = false;
			main.duration = 0.8f;
			main.maxParticles = 42;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.65f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.72f, 1.45f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.62f, 1.34f);
			main.startRotation = new ParticleSystem.MinMaxCurve(-MathF.PI, MathF.PI);
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			Color color = (grading ? new Color(0.76f, 0.64f, 0.46f, 0.6f) : new Color(0.78f, 0.7f, 0.57f, 0.54f));
			Light sun = RenderSettings.sun;
			float num = (((bool)sun && sun.enabled) ? (sun.intensity * Mathf.Max(0f, 0f - sun.transform.forward.y)) : 0f);
			float num2 = Mathf.Lerp(0.34f, 1f, Mathf.Clamp01(num + RenderSettings.ambientLight.grayscale));
			main.startColor = new Color(color.r * num2, color.g * num2, color.b * num2, color.a);
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 0f;
			emission.SetBursts(new ParticleSystem.Burst[2]
			{
				new ParticleSystem.Burst(0f, (short)(grading ? 24 : 16)),
				new ParticleSystem.Burst(0.48f, (short)(grading ? 14 : 10))
			});
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.shapeType = ParticleSystemShapeType.Box;
			shape.scale = new Vector3(grading ? 6.5f : 4.8f, grading ? 3f : 2.2f, 0.12f);
			shape.randomDirectionAmount = 0.38f;
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(0f, 0f),
				new GradientAlphaKey(0.88f, 0.19f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.42f, 1.13f), new Keyframe(1f, 1.78f)));
			ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
			component.sharedMaterial = dustMaterial;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			particleSystem.Play();
		}
		if (sound && !AudioListener.pause && AudioListener.volume > 0.001f)
		{
			if (!rollerSound)
			{
				rollerSound = MakeRollerSound();
			}
			AudioSource audioSource = gameObject.AddComponent<AudioSource>();
			audioSource.playOnAwake = false;
			audioSource.clip = rollerSound;
			audioSource.spatialBlend = 1f;
			audioSource.dopplerLevel = 0f;
			audioSource.rolloffMode = AudioRolloffMode.Linear;
			audioSource.minDistance = 18f;
			audioSource.maxDistance = 160f;
			audioSource.volume = (grading ? 0.28f : 0.23f);
			audioSource.Play();
		}
		UnityEngine.Object.Destroy(gameObject, 2.6f);
	}

	private static Material DustMaterial()
	{
		if ((bool)dustMaterial)
		{
			return dustMaterial;
		}
		Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Sprites/Default");
		}
		if (!shader || !shader.isSupported)
		{
			return null;
		}
		Color[] array = new Color[2304];
		for (int i = 0; i < 48; i++)
		{
			for (int j = 0; j < 48; j++)
			{
				Vector2 vector = new Vector2(((float)j + 0.5f) * (1f / 24f) - 1f, ((float)i + 0.5f) * (1f / 24f) - 1f);
				float num = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - vector.magnitude));
				float num2 = Mathf.PerlinNoise(vector.x * 2.7f + 4.3f, vector.y * 3.1f + 8.7f);
				array[i * 48 + j] = new Color(1f, 1f, 1f, num * (0.6f + 0.4f * num2));
			}
		}
		dustTexture = new Texture2D(48, 48, TextureFormat.RGBA32, mipChain: false)
		{
			name = "Runway dust",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear
		};
		dustTexture.SetPixels(array);
		dustTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		dustMaterial = new Material(shader)
		{
			name = "Runway work dust",
			mainTexture = dustTexture,
			renderQueue = 3020
		};
		if (dustMaterial.HasProperty("_TintColor"))
		{
			dustMaterial.SetColor("_TintColor", Color.white);
		}
		return dustMaterial;
	}

	private static AudioClip MakeRollerSound()
	{
		float[] array = new float[43200];
		System.Random random = new System.Random(1627);
		float num = 0f;
		float num2 = 0f;
		for (int i = 0; i < array.Length; i++)
		{
			float value = (float)i / 24000f;
			float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, value));
			float num4 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.8f, 1.1f, value));
			float num5 = (float)random.NextDouble() * 2f - 1f;
			num += (num5 - num) * 0.14f;
			num2 += MathF.PI * 2f * (47f + 9f * num3 - 4f * (1f - num4)) / 24000f;
			float num6 = Mathf.Sin(num2) * 0.22f + Mathf.Sin(num2 * 2f) * 0.1f;
			float num7 = num * (0.32f + 0.22f * Mathf.Sin(num2 * 0.36f));
			array[i] = (num6 + num7) * num3 * num4;
		}
		AudioClip audioClip = AudioClip.Create("Runway crew compactor", array.Length, 1, 24000, stream: false);
		audioClip.SetData(array, 0);
		return audioClip;
	}

	internal static void Clear()
	{
		if ((bool)dustMaterial)
		{
			UnityEngine.Object.Destroy(dustMaterial);
		}
		if ((bool)dustTexture)
		{
			UnityEngine.Object.Destroy(dustTexture);
		}
		if ((bool)rollerSound)
		{
			UnityEngine.Object.Destroy(rollerSound);
		}
		dustMaterial = null;
		dustTexture = null;
		rollerSound = null;
	}
}
