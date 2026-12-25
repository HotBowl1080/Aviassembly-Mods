using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class AirfieldDetailRange : MonoBehaviour
{
	internal const float FullDetailRadius = 2011.6799f;

	private readonly List<Renderer> near = new List<Renderer>();

	private readonly List<Renderer> far = new List<Renderer>();

	private Bounds footprint;

	private bool detailed = true;

	internal void Register(Renderer full, Renderer reduced)
	{
		Bounds bounds = full.GetComponent<MeshFilter>().sharedMesh.bounds;
		for (int i = 0; i < 8; i++)
		{
			Vector3 position = bounds.center + Vector3.Scale(bounds.extents, new Vector3(((i & 1) != 0) ? 1 : (-1), ((i & 2) != 0) ? 1 : (-1), ((i & 4) != 0) ? 1 : (-1)));
			Vector3 vector = transform.InverseTransformPoint(full.transform.TransformPoint(position));
			if (near.Count == 0 && i == 0)
			{
				footprint = new Bounds(vector, Vector3.zero);
			}
			else
			{
				footprint.Encapsulate(vector);
			}
		}
		near.Add(full);
		far.Add(reduced);
		full.enabled = detailed;
		reduced.enabled = !detailed;
	}

	internal void IncludeRunway(Vector2 dimensions)
	{
		footprint.Encapsulate(new Vector3((0f - dimensions.x) * 0.5f, 0f, (0f - dimensions.y) * 0.5f));
		footprint.Encapsulate(new Vector3(dimensions.x * 0.5f, 0f, dimensions.y * 0.5f));
	}

	private void LateUpdate()
	{
		Camera main = Camera.main;
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if ((bool)main || (bool)instance)
		{
			Vector3 eye = (main ? main.transform.position : instance.transform.position);
			if ((bool)instance && DistanceSquared(instance.transform.position) < DistanceSquared(eye))
			{
				eye = instance.transform.position;
			}
			SelectFor(eye);
		}
	}

	private float DistanceSquared(Vector3 eye)
	{
		Vector3 vector = transform.TransformPoint(footprint.ClosestPoint(transform.InverseTransformPoint(eye)));
		return (eye - vector).sqrMagnitude;
	}

	internal void SelectFor(Vector3 eye)
	{
		float num = 2011.6799f + (detailed ? 20f : 0f);
		bool flag = DistanceSquared(eye) <= num * num;
		if (detailed != flag)
		{
			detailed = flag;
			for (int i = 0; i < near.Count; i++)
			{
				near[i].enabled = detailed;
				far[i].enabled = !detailed;
			}
		}
	}
}
