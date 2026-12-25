using System;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class LowCloudMist : IDisposable
{
	private Camera owner;

	private LowCloudFogPass fog;

	private WaterFog water;

	private LowCloudDeckPass deck;

	private bool requestedDepth;

	internal static float Density(float aboveBase)
	{
		return Mathf.SmoothStep(0.4f, 1f, Mathf.InverseLerp(-90f, 70f, aboveBase)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(740f, 990f, aboveBase)));
	}

	internal void Draw(Camera camera, float cloudBase, float strength)
	{
		if (owner != camera)
		{
			Dispose();
		}
		owner = camera;
		float num = camera.transform.position.y - cloudBase;
		float num2 = strength * Density(num);
		float num3 = strength * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(740f, 975f, num));
		bool flag = num2 > 0.0001f;
		bool flag2 = num3 > 0.0001f && CanSeeBelow(camera, num - 690f);
		if (flag | flag2)
		{
			if ((camera.depthTextureMode & DepthTextureMode.Depth) == 0)
			{
				camera.depthTextureMode |= DepthTextureMode.Depth;
				requestedDepth = true;
			}
		}
		else
		{
			ReleaseDepth();
		}
		if (flag)
		{
			if (!fog)
			{
				fog = camera.gameObject.AddComponent<LowCloudFogPass>();
			}
			fog.Strength = num2;
		}
		if ((bool)fog)
		{
			fog.enabled = flag;
		}
		bool flag3 = DayClock.SkyTint != Color.white;
		if ((flag | flag3) && !water)
		{
			water = camera.gameObject.AddComponent<WaterFog>();
		}
		if ((bool)water)
		{
			water.Strength = num2;
			water.enabled = flag | flag3;
		}
		if (flag2)
		{
			if (!deck)
			{
				deck = camera.gameObject.AddComponent<LowCloudDeckPass>();
			}
			deck.SetBounds(camera.transform.position, cloudBase, num3);
		}
		if ((bool)deck)
		{
			deck.enabled = flag2;
		}
	}

	private static bool CanSeeBelow(Camera camera, float distanceBelow)
	{
		Transform transform = camera.transform;
		float num = Mathf.Tan(camera.fieldOfView * (MathF.PI / 180f) * 0.5f);
		return (0f - transform.forward.y + num * (Mathf.Abs(transform.up.y) + camera.aspect * Mathf.Abs(transform.right.y))) * camera.farClipPlane > distanceBelow;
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
		if ((bool)deck)
		{
			deck.enabled = false;
			UnityEngine.Object.Destroy(deck);
		}
		if ((bool)water)
		{
			water.enabled = false;
			UnityEngine.Object.Destroy(water);
			water = null;
		}
		fog = null;
		deck = null;
		ReleaseDepth();
		owner = null;
	}
}
