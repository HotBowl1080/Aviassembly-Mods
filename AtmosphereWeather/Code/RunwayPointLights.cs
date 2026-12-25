using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class RunwayPointLights
{
	private struct Candidate
	{
		internal Vector3 Position;

		internal bool Green;

		internal float Distance;

		internal float Strength;

		internal float Range;
	}

	private readonly Candidate[] nearest = new Candidate[5];

	private readonly Light[] pool = new Light[4];

	private int count;

	private int budget;

	private float reach;

	internal float Reach => reach;

	internal void Begin(bool low)
	{
		count = 0;
		budget = (low ? 2 : pool.Length);
		reach = (low ? 16 : 22);
	}

	internal void Offer(Vector3 position, Vector3 eye, bool green, float range, float strength)
	{
		float sqrMagnitude = (position - eye).sqrMagnitude;
		if (sqrMagnitude >= reach * reach)
		{
			return;
		}
		float num = Mathf.Sqrt(sqrMagnitude);
		int i;
		for (i = 0; i < count && nearest[i].Distance <= num; i++)
		{
		}
		if (i <= budget)
		{
			count = Mathf.Min(count + 1, budget + 1);
			for (int num2 = count - 1; num2 > i; num2--)
			{
				nearest[num2] = nearest[num2 - 1];
			}
			nearest[i] = new Candidate
			{
				Position = position,
				Green = green,
				Distance = num,
				Range = range,
				Strength = strength
			};
		}
	}

	internal void Apply()
	{
		float num = ((count > budget) ? nearest[budget].Distance : reach);
		for (int i = 0; i < pool.Length; i++)
		{
			Light light = pool[i];
			if (i >= Mathf.Min(count, budget))
			{
				if ((bool)light)
				{
					light.enabled = false;
				}
				continue;
			}
			Candidate candidate = nearest[i];
			float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((num - candidate.Distance) / 3f));
			if (num2 <= 0.001f)
			{
				if ((bool)light)
				{
					light.enabled = false;
				}
				continue;
			}
			if (!light)
			{
				GameObject gameObject = new GameObject("Atmosphere runway lens light");
				gameObject.transform.SetParent(Plugin.Instance.transform, worldPositionStays: false);
				light = (pool[i] = gameObject.AddComponent<Light>());
				light.type = LightType.Point;
				light.shadows = LightShadows.None;
				light.renderMode = LightRenderMode.ForcePixel;
			}
			light.transform.position = candidate.Position;
			light.color = (candidate.Green ? new Color(0.35f, 0.86f, 0.51f) : new Color(1f, 0.93f, 0.82f));
			light.range = candidate.Range;
			light.intensity = candidate.Strength * num2;
			light.enabled = true;
		}
	}

	internal void Disable()
	{
		Light[] array = pool;
		foreach (Light light in array)
		{
			if ((bool)light)
			{
				light.enabled = false;
			}
		}
	}

	internal void Dispose()
	{
		Light[] array = pool;
		foreach (Light light in array)
		{
			if ((bool)light)
			{
				Object.Destroy(light.gameObject);
			}
		}
	}
}
