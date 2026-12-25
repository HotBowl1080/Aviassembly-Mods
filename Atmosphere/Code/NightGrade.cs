using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Aviassembly.Atmosphere;

internal sealed class NightGrade
{
	private Camera owner;

	private PostProcessVolume volume;

	private PostProcessVolume native;

	private PostProcessProfile profile;

	internal void Apply(Camera camera, float darkness)
	{
		if (owner != camera)
		{
			Release();
		}
		if (darkness <= 0f && !volume)
		{
			return;
		}
		if (owner != camera)
		{
			owner = camera;
			native = camera.GetComponent<PostProcessVolume>();
			PostProcessLayer component = camera.GetComponent<PostProcessLayer>();
			if (!native || !native.isActiveAndEnabled || !component || !component.isActiveAndEnabled || (component.volumeLayer.value & (1 << native.gameObject.layer)) == 0 || !native.sharedProfile || !native.sharedProfile.TryGetSettings<ColorGrading>(out var outSetting) || !outSetting.active || outSetting.gradingMode.value != GradingMode.LowDefinitionRange)
			{
				return;
			}
			profile = ScriptableObject.CreateInstance<PostProcessProfile>();
			ColorGrading colorGrading = profile.AddSettings<ColorGrading>();
			colorGrading.lift.Override(new Vector4(1f, 1f, 1f, 0.002f));
			colorGrading.gamma.Override(new Vector4(1f, 1f, 1f, 0f));
			colorGrading.tint.Override(0f);
			colorGrading.saturation.Override(0f);
			GameObject gameObject = new GameObject("Atmosphere night color grading");
			gameObject.SetActive(value: false);
			gameObject.layer = native.gameObject.layer;
			gameObject.transform.SetParent(camera.transform, worldPositionStays: false);
			volume = gameObject.AddComponent<PostProcessVolume>();
			volume.isGlobal = true;
			volume.priority = native.priority + 1f;
			volume.weight = darkness;
			volume.sharedProfile = profile;
			gameObject.SetActive(value: true);
		}
		if ((bool)volume)
		{
			volume.weight = darkness;
			volume.enabled = (bool)native && native.isActiveAndEnabled;
		}
	}

	internal void Release()
	{
		if ((bool)volume)
		{
			volume.enabled = false;
			Object.Destroy(volume.gameObject);
		}
		if ((bool)profile)
		{
			foreach (PostProcessEffectSettings setting in profile.settings)
			{
				if ((bool)setting)
				{
					Object.Destroy(setting);
				}
			}
			Object.Destroy(profile);
		}
		owner = null;
		native = null;
		volume = null;
		profile = null;
	}
}
