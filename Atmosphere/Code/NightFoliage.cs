using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class NightFoliage
{
	private sealed class GrassMaterial
	{
		internal Material Material;

		internal Color Original;

		internal Color Applied;
	}

	private readonly List<GrassMaterial> grass = new List<GrassMaterial>();

	private float nextLookup;

	private static readonly int ColorId = Shader.PropertyToID("_Color");

	internal void Apply(float daylight)
	{
		if (daylight >= 0.9999f)
		{
			if (grass.Count > 0)
			{
				Restore();
			}
			return;
		}
		if (Time.unscaledTime >= nextLookup)
		{
			nextLookup = Time.unscaledTime + 15f;
			Material[] array = Resources.FindObjectsOfTypeAll<Material>();
			foreach (Material material in array)
			{
				if ((bool)material.shader && !(material.shader.name != "Unlit/Grass") && material.HasProperty(ColorId) && !grass.Exists((GrassMaterial item) => item.Material == material))
				{
					Color color = material.GetColor(ColorId);
					grass.Add(new GrassMaterial
					{
						Material = material,
						Original = color,
						Applied = color
					});
				}
			}
		}
		float num = Mathf.Lerp(0.22f, 1f, daylight);
		for (int num2 = grass.Count - 1; num2 >= 0; num2--)
		{
			GrassMaterial grassMaterial = grass[num2];
			if (!grassMaterial.Material)
			{
				grass.RemoveAt(num2);
			}
			else
			{
				Color color2 = grassMaterial.Material.GetColor(ColorId);
				if (color2 != grassMaterial.Applied)
				{
					grassMaterial.Original = color2;
				}
				Color color3 = grassMaterial.Original * num;
				color3.a = grassMaterial.Original.a;
				if (color3 != color2)
				{
					grassMaterial.Material.SetColor(ColorId, color3);
				}
				grassMaterial.Applied = color3;
			}
		}
	}

	internal void Restore()
	{
		foreach (GrassMaterial item in grass)
		{
			if ((bool)item.Material && item.Material.GetColor(ColorId) == item.Applied)
			{
				item.Material.SetColor(ColorId, item.Original);
			}
		}
		grass.Clear();
		nextLookup = 0f;
	}
}
