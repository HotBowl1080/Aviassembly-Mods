using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachFixtures
{
	internal readonly Mesh Model;

	internal readonly float[] RowHeight = new float[13];

	private readonly List<Vector3> vertices = new List<Vector3>();

	private readonly List<int> steel = new List<int>();

	private readonly List<int> cases = new List<int>();

	private readonly List<int> cabinet = new List<int>();

	private readonly List<int> supports = new List<int>();

	private readonly Matrix4x4 frame;

	private readonly float thresholdY;

	internal const float Station = 60.96f;

	internal const float ApproachHeight = 0.6f;

	internal const float PapiHeight = 0.77f;

	internal const float EndHeight = 0.39f;

	internal const float EndSpacing = 1.6f;

	internal const float EndFace = 0.205f;

	internal const int EndCount = 4;

	internal static float EndInnerX(float outerEdge)
	{
		return outerEdge + 3f;
	}

	internal static float PapiX(float edge, int side, int i)
	{
		return (float)side * (edge + 12f) + (float)(((side < 0) ? (i - 3) : i) * 6);
	}

	internal static float AimingPoint(float length)
	{
		return RunwayGlide.Aim(length);
	}

	internal ApproachFixtures(Matrix4x4 pose, Vector2 runway, float outerEdge, bool full, float aim, int papiSide, float papiEdge)
	{
		frame = pose;
		thresholdY = pose.MultiplyPoint3x4(Vector3.zero).y;
		for (int i = 1; i <= (full ? 12 : 7); i++)
		{
			float num = -60.96f * (float)i;
			float num2 = ((i == 5) ? 15.5f : ((i <= 7) ? 3.5f : 0.5f));
			float num3 = 0.6f;
			for (int j = -4; j <= 4; j++)
			{
				num3 = Mathf.Max(num3, Ground(num2 * (float)j / 4f, num) + 0.6f);
			}
			if (num3 + 2f > RunwayGlide.Height(aim, num))
			{
				RowHeight[i] = float.NaN;
				continue;
			}
			RowHeight[i] = num3;
			if (i > 7)
			{
				Unit(0f, num, num3, 0.44f, 0.29f, 0.31f);
				continue;
			}
			Bar(0f, num, num3);
			if (i == 5)
			{
				Bar(-12.2f, num, num3);
				Bar(12.2f, num, num3);
			}
		}
		for (int k = -1; k <= 1; k += 2)
		{
			for (int l = 0; l < 4; l++)
			{
				float x = (float)k * (EndInnerX(outerEdge) + (float)l * 1.6f);
				Box(cases, new Vector3(x, 0.39f, 0f), new Vector3(0.86f, 0.49f, 0.39f));
				Post(x, 0f, 0.39f);
			}
		}
		int num4 = 0;
		while (papiSide != 0 && num4 < 4)
		{
			PapiCabinet(PapiX(papiEdge, papiSide, num4), aim);
			num4++;
		}
		Model = new Mesh
		{
			name = "Approach lamp housings and anchored trestles"
		};
		Model.SetVertices(vertices);
		Model.subMeshCount = ((papiSide == 0) ? 2 : 4);
		Model.SetTriangles(steel, 0);
		Model.SetTriangles(cases, 1);
		if (papiSide != 0)
		{
			Model.SetTriangles(cabinet, 2);
			Model.SetTriangles(supports, 3);
		}
		Model.RecalculateNormals();
		Model.UploadMeshData(markNoLongerReadable: true);
	}

	private void Bar(float x, float z, float top)
	{
		for (int i = -2; i <= 2; i++)
		{
			Housing(x + (float)i * 1.5f, z, top, 0.37f, 0.24f, 0.31f);
		}
		Box(steel, new Vector3(x, top - 0.27f, z + 0.18f), new Vector3(6.9f, 0.12f, 0.2f));
		Post(x - 2.45f, z + 0.18f, top - 0.27f);
		Post(x + 2.45f, z + 0.18f, top - 0.27f);
	}

	private void Unit(float x, float z, float y, float w, float h, float depth)
	{
		Housing(x, z, y, w, h, depth);
		Post(x, z + depth * 0.5f, y);
	}

	private void Housing(float x, float z, float y, float w, float h, float depth)
	{
		Box(cases, new Vector3(x, y, z + depth * 0.5f + 0.02f), new Vector3(w * 2f, h * 2f, depth));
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
		if (!NavigationSurface.Height(frame.MultiplyPoint3x4(new Vector3(x, 0f, z)), out var h))
		{
			return 0f;
		}
		return h - thresholdY;
	}

	private void Post(float x, float z, float top)
	{
		float num = Ground(x, z);
		float num2 = Mathf.Min(num - 1.2f, top - 0.25f);
		float num3 = ((top - num2 > 3f) ? 0.36f : 0.22f);
		Box(steel, new Vector3(x, (top + num2) * 0.5f, z), new Vector3(num3, top - num2, num3));
		Box(steel, new Vector3(x, num - 0.1f, z), new Vector3(0.86f, 0.36f, 0.86f));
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
