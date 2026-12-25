using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class LowCloudDeckPass : MonoBehaviour
{
	private Material material;

	private Texture3D cloudNoise;

	private void Awake()
	{
		CloudMaster component = GetComponent<CloudMaster>();
		Shader shader = (((bool)component && (bool)component.shader) ? component.shader : Shader.Find("Unlit/Clouds"));
		if ((bool)shader && shader.isSupported)
		{
			material = new Material(shader)
			{
				name = "Atmosphere cloud tops"
			};
			cloudNoise = new Texture3D(1, 1, 1, TextureFormat.RGBA32, mipChain: false);
			cloudNoise.SetPixels(new Color[1] { Color.white });
			cloudNoise.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			material.SetTexture("_Noise", cloudNoise);
			material.SetTexture("_DetailNoise", cloudNoise);
			material.SetVector("_DetailWeights", new Vector4(1f, 0f, 0f, 0f));
			material.SetFloat("_LightAbsorbtion", 1f);
			material.SetInt("_NumSteps", 48);
			material.SetInt("_LightSamples", 1);
		}
	}

	internal void SetBounds(Vector3 eye, float cloudBase, float coverage)
	{
		if ((bool)material)
		{
			Color tint = LowCloudFogPass.Tint;
			material.SetColor("_DarkColor", tint);
			material.SetColor("_LightColor", tint);
			material.SetVector("_BoundsMin", new Vector3(eye.x - 3500f, cloudBase + 120f, eye.z - 3500f));
			material.SetVector("_BoundsMax", new Vector3(eye.x + 3500f, cloudBase + 690f, eye.z + 3500f));
			material.SetFloat("_DensityMultiplier", 0.0085f * coverage);
		}
	}

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		if ((bool)material)
		{
			Graphics.Blit(source, destination, material);
		}
		else
		{
			Graphics.Blit(source, destination);
		}
	}

	private void OnDestroy()
	{
		if ((bool)material)
		{
			Object.Destroy(material);
		}
		if ((bool)cloudNoise)
		{
			Object.Destroy(cloudNoise);
		}
	}
}
