using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class ValleyTerrainSkin
{
	private struct Corner
	{
		internal Vector3 point;

		internal Vector3 normal;
	}

	private readonly MeshFilter terrain;

	private readonly MeshFilter display;

	private readonly Rect[] regions;

	private readonly Rect extent;

	private readonly float lift;

	private readonly Texture2D map;

	private Mesh source;

	private Mesh overlay;

	internal ValleyTerrainSkin(MeshFilter terrain, MeshFilter display, Rect[] regions, float lift, Texture2D map = null)
	{
		this.terrain = terrain;
		this.display = display;
		this.regions = regions;
		this.lift = lift;
		this.map = map;
		Vector2 lhs = regions[0].min;
		Vector2 lhs2 = regions[0].max;
		for (int i = 0; i < regions.Length; i++)
		{
			Rect rect = regions[i];
			lhs = Vector2.Min(lhs, rect.min);
			lhs2 = Vector2.Max(lhs2, rect.max);
		}
		extent = Rect.MinMaxRect(lhs.x, lhs.y, lhs2.x, lhs2.y);
	}

	private static int Clip(Corner[] input, int count, Corner[] output, int axis, float limit, int sign)
	{
		if (count == 0)
		{
			return 0;
		}
		int result = 0;
		Corner corner = input[count - 1];
		float num = (corner.point[axis] - limit) * (float)sign;
		for (int i = 0; i < count; i++)
		{
			Corner corner2 = input[i];
			float num2 = (corner2.point[axis] - limit) * (float)sign;
			if ((num2 > 0f && num < 0f) || (num2 < 0f && num > 0f))
			{
				float t = num / (num - num2);
				output[result++] = new Corner
				{
					point = Vector3.LerpUnclamped(corner.point, corner2.point, t),
					normal = Vector3.LerpUnclamped(corner.normal, corner2.normal, t)
				};
			}
			if (num2 >= 0f)
			{
				output[result++] = corner2;
			}
			corner = corner2;
			num = num2;
		}
		return result;
	}

	internal bool Refresh()
	{
		Mesh mesh = (terrain ? terrain.sharedMesh : null);
		if (!mesh || !mesh.isReadable)
		{
			return false;
		}
		if (mesh == source && (bool)overlay)
		{
			return true;
		}
		Vector3[] world = mesh.vertices;
		Vector3[] normals = mesh.normals;
		int[] indices = mesh.triangles;
		Matrix4x4 localToWorldMatrix = terrain.transform.localToWorldMatrix;
		Matrix4x4 toLocal = display.transform.worldToLocalMatrix;
		for (int i = 0; i < world.Length; i++)
		{
			world[i] = localToWorldMatrix.MultiplyPoint3x4(world[i]);
		}
		List<Vector3> clipped = new List<Vector3>();
		List<Vector3> clippedNormals = new List<Vector3>();
		List<Vector2> uv = (map ? new List<Vector2>() : null);
		List<int> triangles = new List<int>();
		Corner[] polygon = new Corner[8];
		Corner[] scratch = new Corner[8];
		for (int j = 0; j < indices.Length; j += 3)
		{
			int num = indices[j];
			int num2 = indices[j + 1];
			int num3 = indices[j + 2];
			Vector3 vector = Vector3.Min(world[num], Vector3.Min(world[num2], world[num3]));
			Vector3 vector2 = Vector3.Max(world[num], Vector3.Max(world[num2], world[num3]));
			if (vector2.x <= extent.xMin || vector.x >= extent.xMax || vector2.z <= extent.yMin || vector.z >= extent.yMax)
			{
				continue;
			}
			Rect[] array = regions;
			for (int k = 0; k < array.Length; k++)
			{
				Rect bounds = array[k];
				if (vector2.x > bounds.xMin && vector.x < bounds.xMax && vector2.z > bounds.yMin && vector.z < bounds.yMax)
				{
					Append(j, bounds);
				}
			}
		}
		if (triangles.Count == 0)
		{
			return false;
		}
		Mesh mesh2 = new Mesh
		{
			name = (map ? "Valley Strip native terrain faces" : "Valley Strip ground markers")
		};
		if (clipped.Count > 65535)
		{
			mesh2.indexFormat = IndexFormat.UInt32;
		}
		mesh2.SetVertices(clipped);
		mesh2.SetNormals(clippedNormals);
		if (uv != null)
		{
			mesh2.SetUVs(0, uv);
		}
		mesh2.SetTriangles(triangles, 0);
		display.sharedMesh = mesh2;
		if ((bool)overlay)
		{
			Object.Destroy(overlay);
		}
		source = mesh;
		overlay = mesh2;
		return true;
		void Append(int triangle, Rect rect)
		{
			for (int l = 0; l < 3; l++)
			{
				int num4 = indices[triangle + l];
				polygon[l] = new Corner
				{
					point = world[num4],
					normal = ((normals.Length == world.Length) ? normals[num4] : Vector3.up)
				};
			}
			int count = Clip(polygon, 3, scratch, 0, rect.xMin, 1);
			count = Clip(scratch, count, polygon, 0, rect.xMax, -1);
			count = Clip(polygon, count, scratch, 2, rect.yMin, 1);
			count = Clip(scratch, count, polygon, 2, rect.yMax, -1);
			if (count >= 3)
			{
				int count2 = clipped.Count;
				for (int m = 0; m < count; m++)
				{
					Vector3 point = polygon[m].point;
					clipped.Add(toLocal.MultiplyPoint3x4(point + Vector3.up * lift));
					clippedNormals.Add(polygon[m].normal.normalized);
					if (uv != null)
					{
						float num5 = (point.x - rect.xMin) / rect.width;
						float num6 = (point.z - rect.yMin) / rect.height;
						uv.Add(new Vector2((num5 * (float)(map.width - 1) + 0.5f) / (float)map.width, (num6 * (float)(map.height - 1) + 0.5f) / (float)map.height));
					}
					if (m >= 2)
					{
						triangles.Add(count2);
						triangles.Add(count2 + m - 1);
						triangles.Add(count2 + m);
					}
				}
			}
		}
	}

	internal void Dispose()
	{
		if ((bool)overlay)
		{
			Object.Destroy(overlay);
		}
		overlay = null;
		source = null;
	}
}
