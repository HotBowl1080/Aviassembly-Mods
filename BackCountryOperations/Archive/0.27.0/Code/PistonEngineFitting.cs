using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class PistonEngineFitting : MonoBehaviour
{
	[SerializeField]
	private PistonFittings fittings;

	[SerializeField]
	private float originalWeight;

	[SerializeField]
	private float propReferenceSpeed;

	[SerializeField]
	private bool initialized;

	internal PistonFittings Fittings => fittings;

	internal float OriginalWeight => originalWeight;

	internal void Apply(Engine engine, PistonFittings value)
	{
		if (!initialized)
		{
			originalWeight = engine.weight;
			propReferenceSpeed = ((engine.maxSpeed != null && engine.maxSpeed.length > 2) ? Mathf.Max(24f, engine.maxSpeed[1].time) : 45f);
			initialized = true;
		}
		fittings = value;
		float num = (((value & PistonFittings.Turbo) != 0) ? 0.12f : 0f);
		if ((value & PistonFittings.ClimbProp) != 0)
		{
			num += 0.025f;
		}
		engine.weight = originalWeight * (1f + num);
	}

	internal Vector2 GetPerformance(float altitude, float speed)
	{
		float num = 1f;
		float num2 = 1f;
		if ((fittings & PistonFittings.Turbo) != 0)
		{
			float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(160f, 1150f, altitude));
			num += 0.24f * num3;
			num2 += 0.22f * num3;
		}
		if ((fittings & PistonFittings.ClimbProp) != 0)
		{
			float t = Mathf.InverseLerp(propReferenceSpeed * 0.4f, propReferenceSpeed, speed);
			num *= Mathf.Lerp(1.16f, 0.84f, t);
		}
		return new Vector2(num, num2);
	}
}
