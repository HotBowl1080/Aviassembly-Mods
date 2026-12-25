using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class BushWingFlaps : MonoBehaviour
{
	[SerializeField]
	private BuildingPart part;

	[SerializeField]
	private Transform hinge;

	[SerializeField]
	private string partId;

	[SerializeField]
	private BushFlapKit kit;

	private float deflection;

	internal BuildingPart Part => part;

	internal string PartId => partId;

	internal BushFlapKit Kit => kit;

	internal float Deflection => deflection;

	internal void Configure(BuildingPart buildingPart, Transform pivot, string id)
	{
		part = buildingPart;
		hinge = pivot;
		partId = id;
	}

	internal void SetKit(BushFlapKit value)
	{
		kit = value;
		part.gameObject.name = partId + value switch
		{
			BushFlapKit.HighLift => "_HighLiftFlaps", 
			BushFlapKit.Utility => "_UtilityFlaps", 
			_ => "", 
		};
	}

	internal void MoveToStage(int stage)
	{
		float target;
		if (kit == BushFlapKit.Utility)
		{
			target = (float)stage * 10f;
		}
		else
		{
			target = ((kit == BushFlapKit.HighLift) ? Mathf.Min((float)stage * 15f, 40f) : 0f);
		}
		deflection = Mathf.MoveTowards(deflection, target, Time.deltaTime * 45f);
		hinge.localRotation = Quaternion.Euler(0f - deflection, 0f, 0f);
	}

	internal void ResetStage()
	{
		deflection = 0f;
		hinge.localRotation = Quaternion.identity;
	}
}
