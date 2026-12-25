using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class BushShockStrut : MonoBehaviour
{
	[SerializeField]
	private BushWheelPart wheel;

	[SerializeField]
	private Vector3 brace;

	[SerializeField]
	private Vector3 knuckle;

	[SerializeField]
	private Vector3 front;

	[SerializeField]
	private Vector3 rear;

	[SerializeField]
	private Transform body;

	[SerializeField]
	private Transform shaft;

	[SerializeField]
	private Transform mainLeg;

	[SerializeField]
	private Transform trailingLeg;

	[SerializeField]
	private Transform pin;

	private Vector3? previousEnd;

	internal void Configure(BushWheelPart tire, Vector3 inboard, Vector3 outboard, Vector3 frontMount, Vector3 rearMount, Transform shockBody, Transform shockRod, Transform leading, Transform trailing, Transform spindle)
	{
		wheel = tire;
		brace = inboard;
		knuckle = outboard;
		front = frontMount;
		rear = rearMount;
		body = shockBody;
		shaft = shockRod;
		mainLeg = leading;
		trailingLeg = trailing;
		pin = spindle;
	}

	private void LateUpdate()
	{
		Vector3 vector = knuckle + wheel.SuspensionOffset;
		if (!(previousEnd == vector))
		{
			previousEnd = vector;
			Vector3 normalized = (vector - brace).normalized;
			Vector3 vector2 = brace + normalized * (Vector3.Distance(brace, knuckle) * 0.5f);
			BushLandingGear.PositionRod(body, brace, vector2);
			BushLandingGear.PositionRod(shaft, vector2 - normalized * 0.045f, vector);
			BushLandingGear.PositionRod(mainLeg, front, vector);
			BushLandingGear.PositionRod(trailingLeg, rear, vector);
			BushLandingGear.PositionRod(pin, vector - Vector3.right * 0.04f, vector + Vector3.right * 0.145f);
		}
	}
}
