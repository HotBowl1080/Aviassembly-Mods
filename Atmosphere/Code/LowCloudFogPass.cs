using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;

namespace Aviassembly.Atmosphere;

internal sealed class LowCloudFogPass : MonoBehaviour
{
	private static readonly int FogParams = Shader.PropertyToID("_FogParams");

	private readonly PropertySheetFactory sheets = new PropertySheetFactory();

	private PropertySheet sheet;

	private CommandBuffer commands;

	internal float Strength;

	internal const float NearDistance = 12f;

	internal static Color Tint
	{
		get
		{
			Color result = DayClock.SkyTint * new Color(0.58f, 0.62f, 0.66f);
			if (QualitySettings.activeColorSpace != ColorSpace.Linear)
			{
				return result;
			}
			return result.linear;
		}
	}

	internal static float FullFogDistance(float strength)
	{
		return 120f / Mathf.Max(0.0001f, strength);
	}

	internal static float Transmission(float eyeDepth, float strength)
	{
		if (!(strength <= 0.0001f))
		{
			return 1f - Mathf.InverseLerp(12f, FullFogDistance(strength), eyeDepth);
		}
		return 1f;
	}

	private void Awake()
	{
		Shader shader = Shader.Find("Hidden/PostProcessing/DeferredFog");
		if (!shader || !shader.isSupported)
		{
			Debug.LogWarning("Atmosphere: the game's depth fog shader is unavailable on this renderer.");
			return;
		}
		sheet = sheets.Get(shader);
		sheet.EnableKeyword("FOG_LINEAR");
		sheet.properties.SetFloat("_RenderViewportScaleFactor", 1f);
		commands = new CommandBuffer
		{
			name = "Atmosphere low cloud"
		};
	}

	[ImageEffectOpaque]
	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		if (sheet == null || Strength <= 0.0001f)
		{
			Graphics.Blit(source, destination);
			return;
		}
		sheet.properties.SetVector("_FogColor", Tint);
		sheet.properties.SetVector(FogParams, new Vector4(0f, 12f, FullFogDistance(Strength), 0f));
		if ((bool)destination && destination != source)
		{
			RenderFog(source, destination, preserveDepth: true);
			RenderTexture.active = destination;
			return;
		}
		RenderTextureDescriptor descriptor = source.descriptor;
		descriptor.depthBufferBits = 0;
		descriptor.msaaSamples = 1;
		RenderTexture temporary = RenderTexture.GetTemporary(descriptor);
		try
		{
			RenderFog(source, temporary, preserveDepth: false);
			Graphics.Blit(temporary, destination);
		}
		finally
		{
			RenderTexture.ReleaseTemporary(temporary);
		}
	}

	private void RenderFog(RenderTexture source, RenderTexture destination, bool preserveDepth)
	{
		commands.Clear();
		CommandBuffer cmd = commands;
		RenderTargetIdentifier source2 = source;
		RenderTargetIdentifier destination2 = destination;
		PropertySheet propertySheet = sheet;
		bool preserveDepth2 = preserveDepth;
		cmd.BlitFullscreenTriangle(source2, destination2, propertySheet, 0, clear: false, null, preserveDepth2);
		Graphics.ExecuteCommandBuffer(commands);
	}

	private void OnDestroy()
	{
		if (commands != null)
		{
			commands.Release();
		}
		sheets.Release();
	}
}
