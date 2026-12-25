using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;

namespace Aviassembly.Atmosphere;

internal sealed class LowCloudFogPass : MonoBehaviour
{
	internal readonly struct FogCurve
	{
		internal readonly float LinearEnd;

		internal readonly float DepthScale;

		internal readonly float Visibility;

		internal float FadeEnd => LinearEnd * DepthScale / (1f - LinearEnd * (1f - DepthScale) / Visibility);

		internal FogCurve(float visibility)
		{
			visibility = Mathf.Max(2253.0815f, visibility);
			float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6800f, 2735.8848f, visibility));
			Visibility = visibility;
			DepthScale = Mathf.Lerp(1f, 0.35f, t);
			float t2 = (visibility - 2253.0815f) / 482.80322f;
			float b = WarpDepth(Mathf.LerpUnclamped(2500f, 3000f, t2), DepthScale, visibility);
			float a = FullFogDistance(visibility);
			LinearEnd = Mathf.Lerp(a, Mathf.Min(a, b), t);
		}

		private static float WarpDepth(float depth, float scale, float visibility)
		{
			return depth / (scale + (1f - scale) * depth / visibility);
		}

		internal float Transmission(float depth)
		{
			return 1f - Mathf.InverseLerp(12f, LinearEnd, WarpDepth(Mathf.Max(0f, depth), DepthScale, Visibility));
		}
	}

	private static readonly int FogParams = Shader.PropertyToID("_FogParams");

	private readonly PropertySheetFactory sheets = new PropertySheetFactory();

	private PropertySheet sheet;

	private CommandBuffer commands;

	private Camera view;

	private Color previousBackground;

	private Color fogBackground;

	private bool replacedSky;

	internal float VisibilityMetres;

	internal const float NearDistance = 12f;

	internal bool Available => sheet != null;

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

	internal static float FullFogDistance(float visibility)
	{
		return WeatherLimits.FogEndMetres(visibility);
	}

	internal static float Transmission(float depth, float visibility)
	{
		if (!(visibility >= 59999f))
		{
			return new FogCurve(visibility).Transmission(depth);
		}
		return 1f;
	}

	private void Awake()
	{
		view = GetComponent<Camera>();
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

	private void OnPreCull()
	{
		RestoreSky();
		if (sheet != null && view.clearFlags == CameraClearFlags.Skybox && !(VisibilityMetres >= 59999f) && !(new FogCurve(VisibilityMetres).Transmission(view.farClipPlane) > 0.001f))
		{
			Color tint = Tint;
			fogBackground = ((QualitySettings.activeColorSpace == ColorSpace.Linear) ? tint.gamma : tint);
			previousBackground = view.backgroundColor;
			view.backgroundColor = fogBackground;
			view.clearFlags = CameraClearFlags.Color;
			replacedSky = true;
		}
	}

	private void OnPostRender()
	{
		RestoreSky();
	}

	private void OnDisable()
	{
		RestoreSky();
	}

	private void RestoreSky()
	{
		if (replacedSky && (bool)view)
		{
			if (view.clearFlags == CameraClearFlags.Color)
			{
				view.clearFlags = CameraClearFlags.Skybox;
			}
			if (view.backgroundColor == fogBackground)
			{
				view.backgroundColor = previousBackground;
			}
			replacedSky = false;
		}
	}

	[ImageEffectOpaque]
	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		if (sheet == null || VisibilityMetres >= 59999f)
		{
			Graphics.Blit(source, destination);
			return;
		}
		FogCurve fogCurve = new FogCurve(VisibilityMetres);
		Vector4 globalVector = Shader.GetGlobalVector("_ZBufferParams");
		Vector4 globalVector2 = Shader.GetGlobalVector("_ProjectionParams");
		Vector4 value = globalVector * fogCurve.DepthScale;
		value.y += (1f - fogCurve.DepthScale) * globalVector2.z / fogCurve.Visibility;
		sheet.properties.SetVector("_ZBufferParams", value);
		sheet.properties.SetVector("_FogColor", Tint);
		sheet.properties.SetVector(FogParams, new Vector4(0f, 12f, fogCurve.LinearEnd, 0f));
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
