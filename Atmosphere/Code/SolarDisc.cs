using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Atmosphere;

internal sealed class SolarDisc
{
	private static readonly AccessTools.FieldRef<Fog, Material> nativeMaterial = AccessTools.FieldRefAccess<Fog, Material>("fogMat");

	private Camera owner;

	private Fog fog;

	private Material native;

	private Material disc;

	private Mesh quad;

	private Texture2D texture;

	private Vector3 direction;

	private float visibility;

	private Color color;

	internal void Set(Camera camera, Vector3 toSun, float cloud, Color tint)
	{
		if (owner != camera)
		{
			Release();
			owner = camera;
			fog = owner.GetComponent<Fog>();
			Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine(Camera.onPreCull, new Camera.CameraCallback(Draw));
		}
		if ((bool)fog && native != nativeMaterial(fog))
		{
			Restore();
			native = nativeMaterial(fog);
			if ((bool)native)
			{
				native.SetVector("_SunColor", Color.clear);
				native.SetVector("_SunGlowColor", Color.clear);
				native.SetFloat("_SunGlowStrength", 0f);
				native.SetFloat("_SunRadius", 0f);
			}
		}
		direction = toSun;
		visibility = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.025f, 0.055f, toSun.y)) * (1f - Mathf.SmoothStep(0f, 1f, cloud));
		color = tint;
	}

	private void Draw(Camera camera)
	{
		if (camera != owner || visibility < 0.005f || Vector3.Dot(camera.transform.forward, direction) < 0f)
		{
			return;
		}
		if (!disc)
		{
			Shader shader = Shader.Find("Sprites/Default");
			if (!shader)
			{
				return;
			}
			texture = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
			{
				wrapMode = TextureWrapMode.Clamp
			};
			Color32[] array = new Color32[4096];
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num = new Vector2(((float)j + 0.5f) / 64f - 0.5f, ((float)i + 0.5f) / 64f - 0.5f).magnitude * 2f;
					float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.21f, 0.29f, num));
					float b = Mathf.Pow(Mathf.Clamp01(1f - num), 3f) * 0.55f;
					array[i * 64 + j] = new Color(1f, 1f, 1f, Mathf.Max(a, b));
				}
			}
			texture.SetPixels32(array);
			texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			disc = new Material(shader)
			{
				name = "Atmosphere solar disc",
				mainTexture = texture,
				renderQueue = 2980
			};
			quad = new Mesh
			{
				name = "Atmosphere solar quad",
				vertices = new Vector3[4]
				{
					new Vector3(-1f, -1f),
					new Vector3(1f, -1f),
					new Vector3(1f, 1f),
					new Vector3(-1f, 1f)
				},
				uv = new Vector2[4]
				{
					Vector2.zero,
					Vector2.right,
					Vector2.one,
					Vector2.up
				},
				triangles = new int[6] { 0, 1, 2, 0, 2, 3 }
			};
		}
		float num2 = camera.farClipPlane * 0.96f;
		Matrix4x4 matrix = Matrix4x4.TRS(camera.transform.position + direction * num2, Quaternion.LookRotation(direction), Vector3.one * (num2 * 0.052f));
		Color color = this.color;
		color.a = visibility;
		disc.color = color;
		Graphics.DrawMesh(quad, matrix, disc, 0, camera, 0, null, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
	}

	private void Restore()
	{
		if ((bool)native && (bool)fog)
		{
			native.SetVector("_SunColor", fog.sunColor);
			native.SetVector("_SunGlowColor", fog.sunGlowColor);
			native.SetFloat("_SunGlowStrength", fog.sunGlowStrength);
			native.SetFloat("_SunRadius", fog.sunRadius);
		}
		native = null;
	}

	internal void Release()
	{
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove(Camera.onPreCull, new Camera.CameraCallback(Draw));
		Restore();
		owner = null;
		fog = null;
		if ((bool)disc)
		{
			UnityEngine.Object.Destroy(disc);
		}
		if ((bool)quad)
		{
			UnityEngine.Object.Destroy(quad);
		}
		if ((bool)texture)
		{
			UnityEngine.Object.Destroy(texture);
		}
		disc = null;
		quad = null;
		texture = null;
	}
}
