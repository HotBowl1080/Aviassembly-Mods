using System;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Aviassembly.Atmosphere;

internal sealed class LowCloudMist : IDisposable
{
	private Camera owner;

	private LowCloudFogPass fog;

	private WaterFog water;

	private bool requestedDepth;

	private int savedSamples;

	private int savedQuality = -1;

	private PostProcessLayer post;

	private bool enabledSmaa;

	internal void Draw(Camera camera, float visibility)
	{
		if (owner != camera)
		{
			Dispose();
		}
		owner = camera;
		bool flag = visibility < 59999f;
		if (flag && (camera.depthTextureMode & DepthTextureMode.Depth) == 0)
		{
			camera.depthTextureMode |= DepthTextureMode.Depth;
			requestedDepth = true;
		}
		if (!flag)
		{
			ReleaseDepth();
		}
		if (flag && !fog)
		{
			fog = camera.gameObject.AddComponent<LowCloudFogPass>();
		}
		if ((bool)fog)
		{
			fog.VisibilityMetres = visibility;
			fog.enabled = flag;
		}
		float num = 2735.8848f * ((savedSamples > 0) ? 1.5f : 1.35f);
		if (flag && (bool)fog && fog.Available && visibility <= num)
		{
			StabilizeEdges();
		}
		else
		{
			RestoreEdgeSampling();
		}
		if (!water)
		{
			water = camera.gameObject.AddComponent<WaterFog>();
		}
		water.VisibilityMetres = visibility;
	}

	private void StabilizeEdges()
	{
		int qualityLevel = QualitySettings.GetQualityLevel();
		if (savedQuality != qualityLevel)
		{
			RestorePostAntialiasing();
			savedSamples = 0;
			savedQuality = qualityLevel;
		}
		int antiAliasing = QualitySettings.antiAliasing;
		if (antiAliasing > 0)
		{
			savedSamples = antiAliasing;
			QualitySettings.antiAliasing = 0;
		}
		if (savedSamples != 0 && !enabledSmaa)
		{
			if (!post)
			{
				post = owner.GetComponent<PostProcessLayer>();
			}
			if ((bool)post && post.isActiveAndEnabled && post.antialiasingMode == PostProcessLayer.Antialiasing.None)
			{
				post.antialiasingMode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
				enabledSmaa = true;
			}
		}
	}

	private void RestorePostAntialiasing()
	{
		if (enabledSmaa && (bool)post && post.antialiasingMode == PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing)
		{
			post.antialiasingMode = PostProcessLayer.Antialiasing.None;
		}
		enabledSmaa = false;
	}

	private void RestoreEdgeSampling()
	{
		RestorePostAntialiasing();
		if (savedSamples > 0 && savedQuality == QualitySettings.GetQualityLevel() && QualitySettings.antiAliasing == 0)
		{
			QualitySettings.antiAliasing = savedSamples;
		}
		savedSamples = 0;
		savedQuality = -1;
	}

	private void ReleaseDepth()
	{
		if ((bool)owner && requestedDepth)
		{
			Fog component = owner.GetComponent<Fog>();
			if (!component || !component.enabled)
			{
				owner.depthTextureMode &= ~DepthTextureMode.Depth;
			}
		}
		requestedDepth = false;
	}

	public void Dispose()
	{
		if ((bool)fog)
		{
			fog.enabled = false;
			UnityEngine.Object.Destroy(fog);
		}
		if ((bool)water)
		{
			water.enabled = false;
			UnityEngine.Object.Destroy(water);
			water = null;
		}
		fog = null;
		ReleaseDepth();
		RestoreEdgeSampling();
		post = null;
		owner = null;
	}
}
