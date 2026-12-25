using System;
using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class TireSurface : MonoBehaviour
{
	internal Vector2 RunwaySize;

	internal BrokenPavement BrokenCourse;

	private SurfaceKind kind;

	private Vector3[] points;

	private int[] indices;

	private float[] coverage;

	private float[] earth;

	private Vector2[] rutGradients;

	private Bounds bounds;

	private readonly Dictionary<Vector2Int, List<int>> cells = new Dictionary<Vector2Int, List<int>>();

	internal int Priority
	{
		get
		{
			if (!(RunwaySize.x > 0f))
			{
				if (kind != SurfaceKind.Grass)
				{
					if (kind != SurfaceKind.LooseGravel && kind != SurfaceKind.FailedAsphalt && kind != SurfaceKind.RuttedEarth)
					{
						return 2;
					}
					return 3;
				}
				return 1;
			}
			return 0;
		}
	}

	private void OnEnable()
	{
		SurfaceHandling.Register(this, active: true);
	}

	private void OnDisable()
	{
		SurfaceHandling.Register(this, active: false);
	}

	internal void SetMesh(SurfaceKind type, float[] surfaceCoverage, float[] dirt)
	{
		Mesh sharedMesh = GetComponent<MeshFilter>().sharedMesh;
		kind = type;
		coverage = surfaceCoverage;
		earth = dirt;
		points = sharedMesh.vertices;
		indices = sharedMesh.triangles;
		bounds = sharedMesh.bounds;
		for (int i = 0; i < indices.Length; i += 3)
		{
			Vector3 lhs = points[indices[i]];
			Vector3 lhs2 = points[indices[i + 1]];
			Vector3 rhs = points[indices[i + 2]];
			Vector2Int vector2Int = Cell(Vector3.Min(lhs, Vector3.Min(lhs2, rhs)));
			Vector2Int vector2Int2 = Cell(Vector3.Max(lhs, Vector3.Max(lhs2, rhs)));
			for (int j = vector2Int.x; j <= vector2Int2.x; j++)
			{
				for (int k = vector2Int.y; k <= vector2Int2.y; k++)
				{
					Vector2Int key = new Vector2Int(j, k);
					if (!cells.TryGetValue(key, out var value))
					{
						cells.Add(key, value = new List<int>());
					}
					value.Add(i);
				}
			}
		}
	}

	private static Vector2Int Cell(Vector3 p)
	{
		return new Vector2Int(Mathf.FloorToInt(p.x / 3f), Mathf.FloorToInt(p.z / 3f));
	}

	internal void SetRutMesh(Vector2 center, Func<Vector2, float> ground)
	{
		SetMesh(SurfaceKind.RuttedEarth, null, null);
		Vector3[] array = (Vector3[])points.Clone();
		if (ground != null)
		{
			for (int i = 0; i < array.Length; i++)
			{
				array[i].y -= ground(center + new Vector2(array[i].x, array[i].z));
			}
		}
		rutGradients = new Vector2[indices.Length / 3];
		for (int j = 0; j < indices.Length; j += 3)
		{
			Vector3 vector = array[indices[j]];
			Vector3 vector2 = Vector3.Cross(array[indices[j + 1]] - vector, array[indices[j + 2]] - vector);
			if (Mathf.Abs(vector2.y) > 1E-05f)
			{
				rutGradients[j / 3] = new Vector2(0f - vector2.x, 0f - vector2.z) / vector2.y;
			}
		}
	}

	internal bool TryContact(Vector3 world, out SurfaceKind surface, out Vector3 factors, out Vector2 rutGradient)
	{
		surface = SurfaceKind.Stock;
		factors = Vector3.one;
		rutGradient = Vector2.zero;
		Vector3 vector = transform.InverseTransformPoint(world);
		if (RunwaySize.x > 0f)
		{
			if (Mathf.Abs(vector.y) > 1.2f)
			{
				return false;
			}
			float num = Mathf.Max(Mathf.Abs(vector.x) - RunwaySize.x * 0.5f, Mathf.Abs(vector.z) - RunwaySize.y * 0.5f);
			if (num > 9f)
			{
				return false;
			}
			surface = ((num <= 0f) ? SurfaceKind.Asphalt : ((num < 4.5f) ? SurfaceKind.LooseGravel : SurfaceKind.Grass));
			factors = SurfaceHandling.Coefficients(surface);
			return true;
		}
		if (points == null || vector.x < bounds.min.x || vector.x > bounds.max.x || vector.z < bounds.min.z || vector.z > bounds.max.z || vector.y < bounds.min.y - 1f || vector.y > bounds.max.y + 1f || !cells.TryGetValue(Cell(vector), out var value))
		{
			return false;
		}
		foreach (int item in value)
		{
			int num2 = indices[item];
			int num3 = indices[item + 1];
			int num4 = indices[item + 2];
			Vector3 vector2 = points[num3] - points[num2];
			Vector3 vector3 = points[num4] - points[num2];
			Vector3 vector4 = vector - points[num2];
			float num5 = vector2.x * vector3.z - vector2.z * vector3.x;
			if (Mathf.Abs(num5) < 1E-07f)
			{
				continue;
			}
			float num6 = (vector4.x * vector3.z - vector4.z * vector3.x) / num5;
			float num7 = (vector2.x * vector4.z - vector2.z * vector4.x) / num5;
			float num8 = 1f - num6 - num7;
			if (Mathf.Min(num8, Mathf.Min(num6, num7)) < -0.0001f || Mathf.Abs(vector4.y - num6 * vector2.y - num7 * vector3.y) > 1f)
			{
				continue;
			}
			surface = kind;
			factors = SurfaceHandling.Coefficients(kind);
			if (rutGradients != null)
			{
				rutGradient = rutGradients[item / 3];
			}
			if (coverage == null)
			{
				return true;
			}
			float num9 = num8 * coverage[num2] + num6 * coverage[num3] + num7 * coverage[num4];
			if (num9 < 0.03f)
			{
				continue;
			}
			if (earth != null)
			{
				float num10 = Mathf.Clamp01(num8 * earth[num2] + num6 * earth[num3] + num7 * earth[num4]);
				factors = Vector3.Lerp(factors, SurfaceHandling.Coefficients(SurfaceKind.Dirt), num10);
				if (num10 > 0.5f)
				{
					surface = SurfaceKind.Dirt;
				}
			}
			else
			{
				float num11 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.95f, num9));
				factors = Vector3.Lerp(SurfaceHandling.Coefficients(SurfaceKind.LooseGravel), factors, num11);
				if (num11 < 0.5f)
				{
					surface = SurfaceKind.LooseGravel;
				}
			}
			return true;
		}
		return false;
	}
}
