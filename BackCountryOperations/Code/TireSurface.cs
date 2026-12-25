using System;
using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class TireSurface : MonoBehaviour
{
	private Vector2 RunwaySize;

	private SurfaceKind kind;

	private SurfaceKind? grade;

	private Vector2 laneSize;

	private MeshCollider valleyGround;

	private Vector3[] points;

	private int[] indices;

	private float[] coverage;

	private float[] earth;

	private Vector2[] rutGradients;

	private Bounds bounds;

	private Rect worldFootprint;

	private readonly Dictionary<Vector2Int, List<int>> cells = new Dictionary<Vector2Int, List<int>>();

	internal int Priority
	{
		get
		{
			if (grade != SurfaceKind.Concrete && grade != SurfaceKind.Asphalt)
			{
				if (!(RunwaySize.x > 0f))
				{
					if (!grade.HasValue && kind != SurfaceKind.Grass)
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
			return 4;
		}
	}

	internal Airport RatedAirport { get; private set; }

	internal RunwayGrade LoadGrade
	{
		get
		{
			if (!valleyGround && grade != SurfaceKind.Grass)
			{
				if (grade != SurfaceKind.Concrete)
				{
					if (grade != SurfaceKind.Asphalt)
					{
						return RunwayGrade.Dirt;
					}
					return RunwayGrade.Asphalt;
				}
				return RunwayGrade.Concrete;
			}
			return RunwayGrade.Grass;
		}
	}

	internal void SetRunwayLane(Airport field, Vector2 size)
	{
		RatedAirport = field;
		laneSize = size;
		grade = SurfaceKind.Dirt;
	}

	internal void SetValleyLane(MeshCollider ground)
	{
		valleyGround = ground;
	}

	internal void SetGrade(SurfaceKind finish)
	{
		grade = finish;
	}

	private bool WithinLane(Vector3 world, Vector3 local)
	{
		if (!valleyGround)
		{
			if (RatedAirport != null)
			{
				if (!(laneSize.x <= 0f))
				{
					if (Mathf.Abs(local.x) <= laneSize.x * 0.5f)
					{
						return Mathf.Abs(local.z) <= laneSize.y * 0.5f;
					}
					return false;
				}
				return true;
			}
			return false;
		}
		if (Mathf.Abs(world.x - ValleyStrip.Center.x) <= 12f)
		{
			return Mathf.Abs(world.z - ValleyStrip.Center.z) <= 50f;
		}
		return false;
	}

	internal bool SupportsRunwayContact(RaycastHit hit)
	{
		if (RatedAirport == null && (!valleyGround || hit.collider != valleyGround))
		{
			return false;
		}
		if (!WithinLane(hit.point, transform.InverseTransformPoint(hit.point)))
		{
			return false;
		}
		SurfaceKind surface;
		Vector3 factors;
		Vector2 rutGradient;
		return TryContact(hit.point, out surface, out factors, out rutGradient);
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
		SetFootprint(bounds);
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

	internal void SetRunway(Vector2 size)
	{
		RunwaySize = size;
		SetFootprint(new Bounds(Vector3.zero, new Vector3(size.x + 9f, 0f, size.y + 9f)));
	}

	private void SetFootprint(Bounds local)
	{
		Vector2 lhs = new Vector2(float.MaxValue, float.MaxValue);
		Vector2 lhs2 = new Vector2(float.MinValue, float.MinValue);
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector = transform.TransformPoint(new Vector3(((i & 1) == 0) ? local.min.x : local.max.x, local.center.y, ((i & 2) == 0) ? local.min.z : local.max.z));
			Vector2 rhs = new Vector2(vector.x, vector.z);
			lhs = Vector2.Min(lhs, rhs);
			lhs2 = Vector2.Max(lhs2, rhs);
		}
		worldFootprint = Rect.MinMaxRect(lhs.x - 0.02f, lhs.y - 0.02f, lhs2.x + 0.02f, lhs2.y + 0.02f);
	}

	private static Vector2Int Cell(Vector3 p)
	{
		return new Vector2Int(Mathf.FloorToInt(p.x / 3f), Mathf.FloorToInt(p.z / 3f));
	}

	internal bool TryGetHeight(Vector2 position, out float height)
	{
		Vector3 p = new Vector3(position.x, 0f, position.y);
		if (cells.TryGetValue(Cell(p), out var value))
		{
			foreach (int item in value)
			{
				if (HeightInTriangle(p, item, out var _, out height))
				{
					return true;
				}
			}
		}
		height = 0f;
		return false;
	}

	private bool HeightInTriangle(Vector3 p, int triangle, out Vector3 weights, out float height)
	{
		Vector3 vector = points[indices[triangle]];
		Vector3 vector2 = points[indices[triangle + 1]] - vector;
		Vector3 vector3 = points[indices[triangle + 2]] - vector;
		Vector3 vector4 = p - vector;
		float num = vector2.x * vector3.z - vector2.z * vector3.x;
		weights = default;
		height = 0f;
		if (Mathf.Abs(num) < 1E-07f)
		{
			return false;
		}
		float num2 = (vector4.x * vector3.z - vector4.z * vector3.x) / num;
		float num3 = (vector2.x * vector4.z - vector2.z * vector4.x) / num;
		float num4 = 1f - num2 - num3;
		if (Mathf.Min(num4, Mathf.Min(num2, num3)) < -0.0001f)
		{
			return false;
		}
		weights = new Vector3(num4, num2, num3);
		height = vector.y + num2 * vector2.y + num3 * vector3.y;
		return true;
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
		if (!worldFootprint.Contains(new Vector2(world.x, world.z)))
		{
			return false;
		}
		Vector3 vector = transform.InverseTransformPoint(world);
		if (RunwaySize.x > 0f)
		{
			if (Mathf.Abs(vector.y) > 1.2f)
			{
				return false;
			}
			float num = Mathf.Max(Mathf.Abs(vector.x) - RunwaySize.x * 0.5f, Mathf.Abs(vector.z) - RunwaySize.y * 0.5f);
			if (num >= 4.5f)
			{
				return false;
			}
			surface = ((num <= 0f) ? SurfaceKind.Asphalt : SurfaceKind.LooseGravel);
			factors = SurfaceHandling.Coefficients(surface);
			return true;
		}
		if (points == null || vector.x < bounds.min.x || vector.x > bounds.max.x || vector.z < bounds.min.z || vector.z > bounds.max.z || vector.y < bounds.min.y - 1f || vector.y > bounds.max.y + 1f || !cells.TryGetValue(Cell(vector), out var value))
		{
			return false;
		}
		foreach (int item in value)
		{
			if (!HeightInTriangle(vector, item, out var weights, out var height) || Mathf.Abs(vector.y - height) > 1f)
			{
				continue;
			}
			int num2 = indices[item];
			int num3 = indices[item + 1];
			int num4 = indices[item + 2];
			surface = kind;
			factors = SurfaceHandling.Coefficients(kind);
			bool flag = WithinLane(world, vector);
			if (grade.HasValue & flag)
			{
				surface = grade.Value;
				factors = SurfaceHandling.Coefficients(surface);
				return true;
			}
			if (rutGradients != null)
			{
				rutGradient = rutGradients[item / 3];
			}
			if (coverage == null)
			{
				return true;
			}
			float num5 = weights.x * coverage[num2] + weights.y * coverage[num3] + weights.z * coverage[num4];
			if (num5 < 0.03f)
			{
				continue;
			}
			if (earth != null)
			{
				float num6 = Mathf.Clamp01(weights.x * earth[num2] + weights.y * earth[num3] + weights.z * earth[num4]);
				if (!flag)
				{
					if (!valleyGround || num6 <= 0.5f)
					{
						return false;
					}
					surface = SurfaceKind.Dirt;
					factors = SurfaceHandling.Coefficients(surface);
					return true;
				}
				factors = Vector3.Lerp(factors, SurfaceHandling.Coefficients(SurfaceKind.Dirt), num6);
				if (num6 > 0.5f)
				{
					surface = SurfaceKind.Dirt;
				}
			}
			else
			{
				float num7 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.95f, num5));
				factors = Vector3.Lerp(SurfaceHandling.Coefficients(SurfaceKind.LooseGravel), factors, num7);
				if (num7 < 0.5f)
				{
					surface = SurfaceKind.LooseGravel;
				}
			}
			return true;
		}
		return false;
	}
}
