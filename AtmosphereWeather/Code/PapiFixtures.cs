using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class PapiFixtures
{
	internal readonly Mesh Model;

	private readonly List<Vector3> vertices = new List<Vector3>();

	private readonly List<int> cases = new List<int>();

	private readonly List<int> cabinet = new List<int>();

	private readonly List<int> supports = new List<int>();

	private readonly Matrix4x4 frame;

	private readonly float thresholdY;

	internal const float PapiHeight = 0.77f;

	internal const float LampSpacing = 6f;

	internal static float PapiX(float edge, int side, int index)
	{
		return (float)side * (edge + 12f) + (float)((side < 0) ? (index - 3) : index) * 6f;
	}

	internal PapiFixtures(Matrix4x4 pose, float aim, int side, float edge)
	{
		frame = pose;
		thresholdY = pose.MultiplyPoint3x4(Vector3.zero).y;
		for (int i = 0; i < 4; i++)
		{
			PapiCabinet(PapiX(edge, side, i), aim);
		}
		Model = new Mesh
		{
			name = "PAPI housings and supports",
			subMeshCount = 3
		};
		Model.SetVertices(vertices);
		Model.SetTriangles(cases, 0);
		Model.SetTriangles(cabinet, 1);
		Model.SetTriangles(supports, 2);
		Model.RecalculateNormals();
		Model.UploadMeshData(markNoLongerReadable: true);
	}

	private void PapiCabinet(float x, float z)
	{
		Vector3 vector = new Vector3(x, 0.77f, z);
		Box(cabinet, vector + new Vector3(0f, -0.035f, 0.65f), new Vector3(2.18f, 0.76f, 1.2f));
		Box(cases, vector + new Vector3(0f, 0f, 0.026f), new Vector3(1.45f, 0.57f, 0.04f));
		for (int i = 0; i < 12; i++)
		{
			float num = (float)i * MathF.PI / 6f;
			float num2 = (float)(i + 1) * MathF.PI / 6f;
			int count = vertices.Count;
			float[] array = new float[2] { num, num2 };
			foreach (float f in array)
			{
				vertices.Add(vector + new Vector3(0.54f * Mathf.Cos(f), 0.26f * Mathf.Sin(f), -0.013f));
				vertices.Add(vector + new Vector3(0.4f * Mathf.Cos(f), 0.2f * Mathf.Sin(f), -0.02f));
			}
			supports.Add(count);
			supports.Add(count + 1);
			supports.Add(count + 2);
			supports.Add(count + 2);
			supports.Add(count + 1);
			supports.Add(count + 3);
		}
		Box(cabinet, vector + new Vector3(0f, 0.365f, 0.45f), new Vector3(2.27f, 0.1f, 1.57f));
		for (int k = -1; k <= 1; k += 2)
		{
			Box(cabinet, vector + new Vector3((float)k * 1.035f, 0.03f, -0.06f), new Vector3(0.11f, 0.62f, 0.44f));
		}
		Box(supports, vector + new Vector3(0f, -0.43f, 0.64f), new Vector3(2.08f, 0.13f, 1.12f));
		PapiLeg(x - 0.8f, z + 0.2f);
		PapiLeg(x + 0.8f, z + 0.2f);
		PapiLeg(x, z + 1.05f);
	}

	private void PapiLeg(float x, float z)
	{
		float num = Ground(x, z);
		float num2 = Mathf.Min(num - 0.2f, 0.23999998f);
		Box(supports, new Vector3(x, (0.35999998f + num2) * 0.5f, z), new Vector3(0.19f, 0.35999998f - num2, 0.19f));
		Box(supports, new Vector3(x, num + 0.015f, z), new Vector3(0.48f, 0.12f, 0.48f));
	}

	private float Ground(float x, float z)
	{
		if (!TerrainField.TryHeight(frame.MultiplyPoint3x4(new Vector3(x, 0f, z)), out var height))
		{
			return 0f;
		}
		return height - thresholdY;
	}

	private void Box(List<int> triangles, Vector3 c, Vector3 size)
	{
		Vector3 vector = Vector3.right * size.x * 0.5f;
		Vector3 vector2 = Vector3.up * size.y * 0.5f;
		Vector3 vector3 = Vector3.forward * size.z * 0.5f;
		Face(triangles, c + vector, vector2, vector3);
		Face(triangles, c - vector, vector3, vector2);
		Face(triangles, c + vector2, vector3, vector);
		Face(triangles, c - vector2, vector, vector3);
		Face(triangles, c + vector3, vector, vector2);
		Face(triangles, c - vector3, vector2, vector);
	}

	private void Face(List<int> t, Vector3 c, Vector3 a, Vector3 b)
	{
		int count = vertices.Count;
		vertices.Add(c - a - b);
		vertices.Add(c + a - b);
		vertices.Add(c + a + b);
		vertices.Add(c - a + b);
		t.Add(count);
		t.Add(count + 1);
		t.Add(count + 2);
		t.Add(count);
		t.Add(count + 2);
		t.Add(count + 3);
	}
}
