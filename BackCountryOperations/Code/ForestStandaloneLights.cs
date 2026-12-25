using System;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestStandaloneLights : MonoBehaviour
{
	private RunwayGenerator strip;

	private static int owners;

	private static ForestLightLayout lamps;

	private static Material opticalMaterial;

	private static Light sceneSun;

	private static float nextSunLookup;

	private static int daylightFrame = -1;

	private static float daylight;

	internal static void Attach(RunwayGenerator runway)
	{
		if ((bool)runway && !runway.TryGetComponent<ForestStandaloneLights>(out var _))
		{
			runway.gameObject.AddComponent<ForestStandaloneLights>();
		}
	}

	private void OnEnable()
	{
		strip = GetComponent<RunwayGenerator>();
		owners++;
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine(Camera.onPreCull, new Camera.CameraCallback(Draw));
	}

	private void Draw(Camera camera)
	{
		if (!strip || !strip.isActiveAndEnabled || !ForestRunwayLighting.ShowStandaloneFixtures(strip) || camera != (CameraController.cam ? CameraController.cam : Camera.main))
		{
			return;
		}
		Vector2 runwaySize = strip.runwaySize;
		if (runwaySize.x <= 0f || runwaySize.y <= 0f)
		{
			return;
		}
		float num = camera.farClipPlane + runwaySize.magnitude * transform.lossyScale.magnitude;
		if ((camera.transform.position - transform.position).sqrMagnitude > num * num)
		{
			return;
		}
		if (lamps == null)
		{
			Shader shader = Shader.Find("Sprites/Default");
			if (!shader)
			{
				return;
			}
			opticalMaterial = new Material(shader)
			{
				name = "Forest runway lens optics",
				renderQueue = 3004
			};
			lamps = new ForestLightLayout();
		}
		if (daylightFrame != Time.frameCount)
		{
			daylightFrame = Time.frameCount;
			daylight = Daylight();
		}
		lamps.Draw(strip, camera, opticalMaterial, 1f - daylight);
	}

	private static float Daylight()
	{
		Light sun = RenderSettings.sun;
		if (!sun)
		{
			if (!sceneSun && Time.unscaledTime >= nextSunLookup)
			{
				nextSunLookup = Time.unscaledTime + 2f;
				Light[] array = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
				foreach (Light light in array)
				{
					if (light.isActiveAndEnabled && light.type == LightType.Directional && (!sceneSun || light.intensity > sceneSun.intensity))
					{
						sceneSun = light;
					}
				}
			}
			sun = sceneSun;
		}
		if (!sun)
		{
			return 1f;
		}
		float value = (sun.isActiveAndEnabled ? (sun.intensity * Mathf.Clamp01(0f - sun.transform.forward.y)) : 0f);
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.2f, value));
	}

	private void OnDisable()
	{
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove(Camera.onPreCull, new Camera.CameraCallback(Draw));
		if ((object)strip != null)
		{
			lamps?.Release(strip);
		}
		if (--owners == 0)
		{
			lamps?.Dispose();
			lamps = null;
			if ((bool)opticalMaterial)
			{
				UnityEngine.Object.Destroy(opticalMaterial);
			}
			opticalMaterial = null;
			sceneSun = null;
			nextSunLookup = 0f;
			daylightFrame = -1;
		}
	}
}
