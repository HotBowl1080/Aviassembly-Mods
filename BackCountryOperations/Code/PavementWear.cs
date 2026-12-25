using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class PavementWear
{
	private readonly List<Vector3> vertices = new List<Vector3>();

	private readonly List<int>[] faces = new List<int>[4]
	{
		new List<int>(),
		new List<int>(),
		new List<int>(),
		new List<int>()
	};

	private Func<Vector3, Vector2> soilUv;

	private void Triangle(Vector3 a, Vector3 b, Vector3 c, int tone)
	{
		if (Vector3.Cross(b - a, c - a).y < 0f)
		{
			Vector3 vector = b;
			b = c;
			c = vector;
		}
		int count = vertices.Count;
		vertices.Add(a);
		vertices.Add(b);
		vertices.Add(c);
		faces[tone].Add(count);
		faces[tone].Add(count + 1);
		faces[tone].Add(count + 2);
	}

	private void Band(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tone)
	{
		Triangle(a, b, c, tone);
		Triangle(a, c, d, tone);
	}

	internal void DisplacedFault(PavementFault fault, bool distant)
	{
		int num = fault.Spans(distant);
		Vector3[] array = new Vector3[10];
		Vector3[] array2 = new Vector3[10];
		fault.Section(0f, array, contact: false);
		for (int i = 1; i <= num; i++)
		{
			float num2 = fault.Section((float)i / (float)num, array2, contact: false);
			for (int j = 0; j < array2.Length - 1; j++)
			{
				int tone = FaultTone(j, num2);
				Band(array[j], array[j + 1], array2[j + 1], array2[j], tone);
			}
			if (!distant && num2 > 0.38f)
			{
				FaultChips(array, array2, i, num2);
			}
			Vector3[] array3 = array;
			array = array2;
			array2 = array3;
		}
	}

	private static int FaultTone(int band, float exposed)
	{
		switch (band)
		{
		case 2:
			if (!(exposed > 0.51f))
			{
				return 3;
			}
			return 2;
		case 3:
			return 1;
		case 4:
			if (!(exposed > 0.57f))
			{
				return 1;
			}
			return 2;
		case 5:
			if (!(exposed > 0.42f))
			{
				return 2;
			}
			return 0;
		case 6:
			if (!(exposed > 0.31f))
			{
				return 3;
			}
			return 2;
		case 7:
			if (!(exposed > 0.56f))
			{
				return 3;
			}
			return 2;
		default:
			return 3;
		}
	}

	private void FaultChips(Vector3[] previous, Vector3[] section, int station, float exposed)
	{
		float num = Mathf.PerlinNoise((float)station * 2.31f, section[5].z * 0.7f + 82f);
		Vector3 a = Vector3.Lerp(previous[5], previous[7], 0.1f + num * 0.47f);
		Vector3 b = Vector3.Lerp(section[5], section[7], 0.12f + num * 0.55f);
		Vector3 vector = Vector3.Lerp(previous[7] - previous[5], section[7] - section[5], 0.5f);
		Vector3 vector2 = Vector3.Lerp(a, b, 0.23f + 0.49f * num) + Vector3.up * 0.01f;
		float num2 = Mathf.Min(0.22f, vector.magnitude * 0.19f);
		Vector3 vector3 = vector.normalized * num2;
		Vector3 vector4 = vector2 + new Vector3(0f, 0f, 0.14f + exposed * 0.17f);
		Vector3 c = vector2 + vector3 * 0.29f + Vector3.up * (0.022f + 0.051f * num);
		Triangle(vector2 - vector3, vector4, c, 2);
		Triangle(vector4, vector2 + vector3, c, 0);
	}

	internal void SawCut(float width, float length, int site, float shoulder, bool sealedEdges = true, float minX = float.NegativeInfinity, float maxX = float.PositiveInfinity)
	{
		float num = width * 0.5f;
		float num2 = length * 0.5f;
		float num3 = Mathf.Max(0f - num, minX);
		float num4 = Mathf.Min(num, maxX);
		float num5 = Mathf.Min(num * 0.68f, num4);
		float num6 = ((site % 2 == 0) ? 0.44f : 0.64f);
		float num7 = Mathf.Max((0f - num) * num6, num3);
		List<Vector2> list = new List<Vector2>
		{
			new Vector2(num3, (0f - num2) * 0.91f),
			new Vector2(num5, (0f - num2) * 0.91f),
			new Vector2(num5, (0f - num2) * 0.27f),
			new Vector2(num4, (0f - num2) * 0.27f),
			new Vector2(num4, num2),
			new Vector2(num7, num2),
			new Vector2(num7, num2 * 0.51f),
			new Vector2(num3, num2 * 0.51f)
		};
		Panel(num3, num5, (0f - num2) * 0.91f, (0f - num2) * 0.27f, 0);
		Panel(num3, num4, (0f - num2) * 0.27f, num2 * 0.51f, 0);
		Panel(num7, num4, num2 * 0.51f, num2, 0);
		shoulder = Mathf.Max(shoulder, minX);
		if (shoulder < num3)
		{
			list.Add(new Vector2(num3, num2 * 0.22f));
			list.Add(new Vector2(shoulder, num2 * 0.22f));
			list.Add(new Vector2(shoulder, (0f - num2) * 0.73f));
			list.Add(new Vector2(num3, (0f - num2) * 0.73f));
			Panel(shoulder, num3, (0f - num2) * 0.73f, num2 * 0.22f, 0);
		}
		if (!sealedEdges)
		{
			return;
		}
		for (int i = 0; i < list.Count; i++)
		{
			Vector2 vector = list[i];
			Vector2 vector2 = list[(i + 1) % list.Count] - vector;
			Vector2 normalized = new Vector2(0f - vector2.y, vector2.x).normalized;
			int num8 = Mathf.Max(1, Mathf.CeilToInt(vector2.magnitude / 0.72f));
			for (int j = 0; j < num8; j++)
			{
				Vector2 vector3 = vector + vector2 * ((float)j / (float)num8);
				Vector2 vector4 = vector + vector2 * (((float)j + 1f) / (float)num8);
				float num9 = 0.041f + 0.065f * Mathf.PerlinNoise(vector3.x * 2.7f + (float)site, vector3.y * 1.9f);
				float num10 = 0.041f + 0.065f * Mathf.PerlinNoise(vector4.x * 2.7f + (float)site, vector4.y * 1.9f);
				Band(OnSurface(vector3 - normalized * num9, 0.01f), OnSurface(vector4 - normalized * num10, 0.01f), OnSurface(vector4 + normalized * num10 * 0.51f, 0.012f), OnSurface(vector3 + normalized * num9 * 0.51f, 0.012f), 1);
			}
		}
	}

	private static Vector3 OnSurface(Vector2 point, float height)
	{
		return new Vector3(point.x, height, point.y);
	}

	private void Panel(float left, float right, float start, float end, int tone)
	{
		Band(new Vector3(left, 0.008f, start), new Vector3(left, 0.008f, end), new Vector3(right, 0.008f, end), new Vector3(right, 0.008f, start), tone);
	}

	internal void EarthSlip(float width, float length, int seed, bool filled, bool distant, float crossfall)
	{
		soilUv = (Vector3 p) =>
		{
			float num6 = Mathf.Clamp01(p.z / length + 0.5f);
			Bank(num6, out var bend2, out var span2, out var _);
			return new Vector2(0.5f + (p.x - bend2) / Mathf.Max(0.0001f, span2 * 1.14f), num6);
		};
		int num = (distant ? 12 : 42);
		Vector3[] array = new Vector3[5];
		Vector3[] array2 = new Vector3[5];
		for (int num2 = 0; num2 <= num; num2++)
		{
			float num3 = (float)num2 / (float)num;
			float z = (num3 - 0.5f) * length;
			Bank(num3, out var bend, out var span, out var grain);
			float num4 = span / width;
			if (filled)
			{
				array2[0] = new Vector3(bend - span * 0.57f, 0.009f, z);
				array2[1] = new Vector3(bend - span * 0.45f, 0.014f, z);
				array2[2] = new Vector3(bend - span * 0.05f, 0.018f, z);
				array2[3] = new Vector3(bend + span * 0.4f, 0.014f, z);
				array2[4] = new Vector3(bend + span * 0.54f, 0.009f, z);
			}
			else
			{
				array2[0] = new Vector3(bend - span * 0.46f, 0.008f, z);
				array2[1] = new Vector3(bend - span * 0.23f, 0.016f + num4 * (0.12f + grain * 0.19f), z);
				array2[2] = new Vector3(bend - span * 0.04f, 0.009f, z);
				array2[3] = new Vector3(bend + span * 0.21f, 0.011f, z);
				array2[4] = new Vector3(bend + span * 0.46f, 0.017f + num4 * 0.041f, z);
			}
			if (num2 > 0)
			{
				for (int num5 = 0; num5 < 4; num5++)
				{
					Band(array[num5], array2[num5], array2[num5 + 1], array[num5 + 1], 0);
				}
			}
			Vector3[] array3 = array;
			array = array2;
			array2 = array3;
		}
		void Bank(float t, out float reference2, out float reference3, out float reference)
		{
			reference = Mathf.PerlinNoise((t - 0.5f) * length * 0.49f + 18f, (float)seed * 0.71f + 3f);
			reference2 = width * (0.13f * Mathf.Sin(t * 4.7f + (float)seed) + 0.28f * (t - 0.5f)) + crossfall * (t - 0.5f);
			float num6 = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * MathF.PI)), 0.56f);
			float a = Mathf.Abs(t - (0.29f + 0.027f * (float)seed));
			float b = Mathf.Abs(t - (0.68f + 0.017f * (float)seed));
			float num7 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.018f, 0.137f, Mathf.Min(a, b)));
			reference3 = width * num6 * (0.62f + 0.38f * reference) * (filled ? (0.56f + 0.44f * num7) : (0.39f + 0.61f * num7));
		}
	}

	internal void FollowSurface(Vector2 center, Func<Vector2, float> height)
	{
		if (height != null)
		{
			for (int i = 0; i < vertices.Count; i++)
			{
				Vector3 value = vertices[i];
				value.y += height(center + new Vector2(value.x, value.z));
				vertices[i] = value;
			}
		}
	}

	internal static Mesh BuildContact(PavementFault fault, string name, List<Mesh> owned)
	{
		int contactSpans = fault.ContactSpans;
		Vector3[] grid = new Vector3[(contactSpans + 1) * 10];
		List<int> order = new List<int>(contactSpans * 9 * 6);
		Vector3[] array = new Vector3[10];
		for (int i = 0; i <= contactSpans; i++)
		{
			fault.Section((float)i / (float)contactSpans, array, contact: true);
			array.CopyTo(grid, i * 10);
		}
		for (int j = 10; j < grid.Length; j++)
		{
			if (j % 10 != 0)
			{
				Face(j - 10 - 1, j - 10, j);
				Face(j - 10 - 1, j, j - 1);
			}
		}
		Mesh mesh = new Mesh
		{
			name = name
		};
		mesh.SetVertices(grid);
		mesh.SetTriangles(order, 0);
		owned.Add(mesh);
		return mesh;
		void Face(int a, int b, int c)
		{
			Vector3 vector = Vector3.Cross(grid[b] - grid[a], grid[c] - grid[a]);
			if (!(Mathf.Abs(vector.y) < 1E-05f))
			{
				order.Add(a);
				order.Add((vector.y < 0f) ? c : b);
				order.Add((vector.y < 0f) ? b : c);
			}
		}
	}

	internal GameObject Build(string name, Transform parent, Material[] palette, List<Mesh> owned)
	{
		Mesh mesh = new Mesh
		{
			name = name
		};
		mesh.SetVertices(vertices);
		List<Vector2> list = new List<Vector2>(vertices.Count);
		foreach (Vector3 vertex in vertices)
		{
			list.Add((soilUv != null) ? soilUv(vertex) : (new Vector2(vertex.x, vertex.z) / 2.7f));
		}
		mesh.SetUVs(0, list);
		mesh.subMeshCount = palette.Length;
		for (int i = 0; i < palette.Length; i++)
		{
			mesh.SetTriangles(faces[i], i);
		}
		mesh.RecalculateNormals();
		mesh.RecalculateTangents();
		owned.Add(mesh);
		GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
		component.sharedMaterials = palette;
		component.shadowCastingMode = ShadowCastingMode.Off;
		return gameObject;
	}
}
