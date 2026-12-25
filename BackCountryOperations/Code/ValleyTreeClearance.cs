using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class ValleyTreeClearance
{
	internal const float Side = 1.524f;

	internal const float End = 6.096f;

	private static readonly Vector2 Limit = new Vector2(13.524f, 56.096f);

	private static readonly AccessTools.FieldRef<Chunk, List<Tree>> Decorations = AccessTools.FieldRefAccess<Chunk, List<Tree>>("trees");

	internal static HashSet<Tree> ColliderOverlaps()
	{
		HashSet<Tree> hashSet = new HashSet<Tree>();
		Collider[] array = Physics.OverlapBox(ValleyStrip.Center + Vector3.up * 8f, new Vector3(Limit.x, 16f, Limit.y), Quaternion.identity, -5, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			Tree componentInParent = array[i].GetComponentInParent<Tree>();
			if ((bool)componentInParent && (bool)componentInParent.surfaceDecorationType && componentInParent.surfaceDecorationType.name == "Tree")
			{
				hashSet.Add(componentInParent);
			}
		}
		return hashSet;
	}

	internal static bool CanopyOverlaps(Tree tree)
	{
		if ((bool)tree && (bool)tree.surfaceDecorationType && tree.surfaceDecorationType.name == "Tree" && (bool)tree.LOD0 && (bool)tree.LOD0.sharedMesh)
		{
			return Overhangs(tree.LOD0);
		}
		return false;
	}

	internal static bool Blocked(Terrain tile)
	{
		List<Tree> list = (tile.chunk ? Decorations(tile.chunk) : null);
		if (tile.TryGetComponent<ValleyDecorationSurvey>(out var component))
		{
			list = component.Trees;
		}
		if (list == null)
		{
			return true;
		}
		foreach (Tree item in list)
		{
			if ((bool)item && item.gameObject.activeInHierarchy && CanopyOverlaps(item))
			{
				return true;
			}
		}
		return ColliderOverlaps().Count != 0;
	}

	internal static bool Overhangs(MeshFilter filter)
	{
		Mesh sharedMesh = filter.sharedMesh;
		Bounds bounds = sharedMesh.bounds;
		Matrix4x4 localToWorldMatrix = filter.transform.localToWorldMatrix;
		Vector3 vector = localToWorldMatrix.MultiplyPoint3x4(bounds.center) - ValleyStrip.Center;
		Vector3 vector2 = localToWorldMatrix.MultiplyVector(Vector3.right * bounds.extents.x);
		Vector3 vector3 = localToWorldMatrix.MultiplyVector(Vector3.up * bounds.extents.y);
		Vector3 vector4 = localToWorldMatrix.MultiplyVector(Vector3.forward * bounds.extents.z);
		if (Mathf.Abs(vector.x) > Limit.x + Mathf.Abs(vector2.x) + Mathf.Abs(vector3.x) + Mathf.Abs(vector4.x) || Mathf.Abs(vector.z) > Limit.y + Mathf.Abs(vector2.z) + Mathf.Abs(vector3.z) + Mathf.Abs(vector4.z))
		{
			return false;
		}
		if (!sharedMesh.isReadable)
		{
			return true;
		}
		Vector3[] vertices = sharedMesh.vertices;
		int[] triangles = sharedMesh.triangles;
		for (int i = 0; i < vertices.Length; i++)
		{
			vertices[i] = localToWorldMatrix.MultiplyPoint3x4(vertices[i]) - ValleyStrip.Center;
		}
		for (int j = 0; j < triangles.Length; j += 3)
		{
			if (Intersects(vertices[triangles[j]], vertices[triangles[j + 1]], vertices[triangles[j + 2]]))
			{
				return true;
			}
		}
		return false;
	}

	private static bool Intersects(Vector3 a, Vector3 b, Vector3 c)
	{
		if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > Limit.x || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < 0f - Limit.x || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > Limit.y || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < 0f - Limit.y)
		{
			return false;
		}
		if (!Separated(a, b, c) && !Separated(b, c, a))
		{
			return !Separated(c, a, b);
		}
		return false;
	}

	private static bool Separated(Vector3 a, Vector3 b, Vector3 c)
	{
		float num = b.z - a.z;
		float num2 = a.x - b.x;
		float a2 = a.x * num + a.z * num2;
		float b2 = c.x * num + c.z * num2;
		float num3 = Limit.x * Mathf.Abs(num) + Limit.y * Mathf.Abs(num2);
		if (!(Mathf.Min(a2, b2) > num3))
		{
			return Mathf.Max(a2, b2) < 0f - num3;
		}
		return true;
	}
}
