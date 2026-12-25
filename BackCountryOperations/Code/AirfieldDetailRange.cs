using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class AirfieldDetailRange : MonoBehaviour
{
	internal const float FullDetailRadius = 2011.6799f;

	private static int observerFrame = -1;

	private static bool hasCamera;

	private static bool hasPlane;

	private static Vector3 cameraEye;

	private static Vector3 planeEye;

	private readonly List<Renderer> near = new List<Renderer>();

	private readonly List<Renderer> far = new List<Renderer>();

	private Bounds footprint;

	private bool hasFootprint;

	private bool detailed = true;

	private float DetailRangeSquared
	{
		get
		{
			float num = 2011.6799f + (detailed ? 20f : 0f);
			return num * num;
		}
	}

	internal void Register(Renderer full, Renderer reduced)
	{
		Bounds bounds = full.GetComponent<MeshFilter>().sharedMesh.bounds;
		Matrix4x4 matrix4x = transform.worldToLocalMatrix * full.transform.localToWorldMatrix;
		for (int i = 0; i < 8; i++)
		{
			Vector3 point = bounds.center + Vector3.Scale(bounds.extents, new Vector3(((i & 1) != 0) ? 1 : (-1), ((i & 2) != 0) ? 1 : (-1), ((i & 4) != 0) ? 1 : (-1)));
			ExtendFootprint(matrix4x.MultiplyPoint3x4(point));
		}
		near.Add(full);
		far.Add(reduced);
		full.enabled = detailed;
		reduced.enabled = !detailed;
	}

	internal void IncludeRunway(Vector2 dimensions)
	{
		ExtendFootprint(new Vector3((0f - dimensions.x) * 0.5f, 0f, (0f - dimensions.y) * 0.5f));
		ExtendFootprint(new Vector3(dimensions.x * 0.5f, 0f, dimensions.y * 0.5f));
	}

	private void ExtendFootprint(Vector3 position)
	{
		if (hasFootprint)
		{
			footprint.Encapsulate(position);
			return;
		}
		footprint = new Bounds(position, Vector3.zero);
		hasFootprint = true;
	}

	private void LateUpdate()
	{
		if (near.Count == 0)
		{
			return;
		}
		if (observerFrame != Time.frameCount)
		{
			observerFrame = Time.frameCount;
			Camera main = Camera.main;
			PlaneContainer instance = Singleton<PlaneContainer>.Instance;
			hasCamera = main != null;
			hasPlane = instance != null;
			if (hasCamera)
			{
				cameraEye = main.transform.position;
			}
			if (hasPlane)
			{
				planeEye = instance.transform.position;
			}
		}
		if (hasCamera || hasPlane)
		{
			Transform transform = base.transform;
			Matrix4x4 worldToLocalMatrix = transform.worldToLocalMatrix;
			Matrix4x4 localToWorldMatrix = transform.localToWorldMatrix;
			float detailRangeSquared = DetailRangeSquared;
			SetDetail((hasCamera && DistanceSquared(cameraEye, worldToLocalMatrix, localToWorldMatrix) <= detailRangeSquared) || (hasPlane && DistanceSquared(planeEye, worldToLocalMatrix, localToWorldMatrix) <= detailRangeSquared));
		}
	}

	private float DistanceSquared(Vector3 eye, Matrix4x4 inverse, Matrix4x4 matrix)
	{
		Vector3 vector = inverse.MultiplyPoint3x4(eye);
		return matrix.MultiplyVector(vector - footprint.ClosestPoint(vector)).sqrMagnitude;
	}

	internal void SelectFor(Vector3 eye)
	{
		Transform transform = base.transform;
		SetDetail(DistanceSquared(eye, transform.worldToLocalMatrix, transform.localToWorldMatrix) <= DetailRangeSquared);
	}

	private void SetDetail(bool next)
	{
		if (detailed == next)
		{
			return;
		}
		detailed = next;
		for (int num = near.Count - 1; num >= 0; num--)
		{
			if (!near[num] || !far[num])
			{
				near.RemoveAt(num);
				far.RemoveAt(num);
			}
			else
			{
				near[num].enabled = detailed;
				far[num].enabled = !detailed;
			}
		}
	}
}
