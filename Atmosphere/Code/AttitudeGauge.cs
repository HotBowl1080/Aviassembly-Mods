using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class AttitudeGauge : MaskableGraphic
{
	private float pitch;

	private float bank;

	public void Set(float aircraftPitch, float aircraftBank)
	{
		pitch = aircraftPitch;
		bank = aircraftBank;
		SetVerticesDirty();
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Rect rect = rectTransform.rect;
		float num = rect.width * 0.5f;
		Disc(mesh, Vector2.down * 2f, num, new Color32(25, 27, 29, 100));
		Disc(mesh, Vector2.zero, num, new Color32(250, 250, 247, byte.MaxValue));
		Disc(mesh, Vector2.zero, num - 3f, new Color32(193, 195, 198, byte.MaxValue));
		float num2 = num - 4f;
		Vector2 vector = Quaternion.Euler(0f, 0f, 0f - bank) * Vector2.up;
		float num3 = (0f - Mathf.Clamp(pitch, -85f, 85f)) * num2 / 60f;
		List<Vector2> list = new List<Vector2>(66);
		for (int i = 0; i < 64; i++)
		{
			float f = (float)i * MathF.PI * 2f / 64f;
			float f2 = (float)(i + 1) * MathF.PI * 2f / 64f;
			Vector2 vector2 = new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * num2;
			Vector2 vector3 = new Vector2(Mathf.Cos(f2), Mathf.Sin(f2)) * num2;
			float num4 = Vector2.Dot(vector2, vector) - num3;
			float num5 = Vector2.Dot(vector3, vector) - num3;
			if (num4 <= 0f)
			{
				list.Add(vector2);
			}
			if (num4 < 0f != num5 < 0f)
			{
				list.Add(Vector2.Lerp(vector2, vector3, num4 / (num4 - num5)));
			}
		}
		if (list.Count > 2)
		{
			int currentVertCount = mesh.currentVertCount;
			foreach (Vector2 item in list)
			{
				mesh.AddVert(item, new Color32(107, 110, 116, byte.MaxValue), Vector2.zero);
			}
			for (int j = 1; j < list.Count - 1; j++)
			{
				mesh.AddTriangle(currentVertCount, currentVertCount + j, currentVertCount + j + 1);
			}
		}
		if (Mathf.Abs(num3) < num2)
		{
			float num6 = Mathf.Sqrt(num2 * num2 - num3 * num3);
			Vector2 vector4 = new Vector2(vector.y, 0f - vector.x);
			Line(mesh, vector * num3 - vector4 * num6, vector * num3 + vector4 * num6, 2f, new Color32(242, 242, 239, byte.MaxValue));
		}
		Line(mesh, new Vector2((0f - num2) * 0.55f, 0f), new Vector2(num2 * 0.55f, 0f), 4f, new Color32(241, 170, 31, byte.MaxValue));
		Line(mesh, Vector2.down * 6f, Vector2.up * 9f, 4f, new Color32(241, 170, 31, byte.MaxValue));
		InstrumentFace.Round(mesh, new Rect(-65f, 40f, 130f, 26f), 5f, new Color32(205, 206, 209, byte.MaxValue));
		InstrumentFace.Round(mesh, new Rect(-62f, -69f, 124f, 51f), 7f, new Color32(79, 82, 87, byte.MaxValue));
		UIVertex vertex = default;
		for (int k = 0; k < mesh.currentVertCount; k++)
		{
			mesh.PopulateUIVertex(ref vertex, k);
			vertex.position += (Vector3)rect.center;
			mesh.SetUIVertex(vertex, k);
		}
	}

	private static void Disc(VertexHelper mesh, Vector2 p, float r, Color ink)
	{
		InstrumentFace.Round(mesh, new Rect(p.x - r, p.y - r, 2f * r, 2f * r), r, ink);
	}

	private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color ink)
	{
		Vector2 normalized = (b - a).normalized;
		Vector2 vector = new Vector2(0f - normalized.y, normalized.x) * width * 0.5f;
		int currentVertCount = mesh.currentVertCount;
		mesh.AddVert(a - vector, ink, Vector2.zero);
		mesh.AddVert(a + vector, ink, Vector2.zero);
		mesh.AddVert(b + vector, ink, Vector2.zero);
		mesh.AddVert(b - vector, ink, Vector2.zero);
		mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}
}
