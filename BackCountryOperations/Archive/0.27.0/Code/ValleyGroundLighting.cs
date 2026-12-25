using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class ValleyGroundLighting : MonoBehaviour
{
	private Material turf;

	private Material paint;

	private Color paintColor;

	private Light directional;

	private float nextLookup;

	private float applied = -1f;

	internal void SetSurfaces(Material surface, Material markings)
	{
		turf = surface;
		paint = markings;
		paintColor = paint.color;
		LateUpdate();
	}

	private void LateUpdate()
	{
		if (!turf || !paint)
		{
			return;
		}
		Light sun = RenderSettings.sun;
		if (!sun)
		{
			if (!directional && Time.unscaledTime >= nextLookup)
			{
				nextLookup = Time.unscaledTime + 2f;
				int num = 1 << gameObject.layer;
				Light[] array = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
				foreach (Light light in array)
				{
					if (light.type == LightType.Directional && light.isActiveAndEnabled && (light.cullingMask & num) != 0 && (!directional || light.intensity > directional.intensity))
					{
						directional = light;
					}
				}
			}
			sun = directional;
		}
		float value;
		if ((bool)sun)
		{
			value = (sun.isActiveAndEnabled ? (sun.intensity * Mathf.Max(0f, 0f - sun.transform.forward.y)) : 0f);
		}
		else
		{
			value = RenderSettings.ambientLight.grayscale;
		}
		float num2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.38f, value));
		if (!(Mathf.Abs(num2 - applied) < 0.001f))
		{
			applied = num2;
			turf.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.1f, 1f, num2));
			Color color = paintColor * Mathf.Lerp(0.42f, 1f, num2);
			color.a = paintColor.a;
			paint.color = color;
		}
	}
}
