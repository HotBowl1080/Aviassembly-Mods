using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class AttitudeReference : MaskableGraphic
{
	private struct Stroke
	{
		public Vector2 Start;

		public Vector2 End;

		public Color32 Color;

		public float Width;
	}

	private static readonly Color32 Ivory = new Color32(250, 250, 247, 230);

	private static readonly Color32 Amber = new Color32(248, 178, 42, byte.MaxValue);

	private static readonly Color32 Outline = new Color32(27, 30, 31, 220);

	private readonly List<Stroke> strokes = new List<Stroke>(17);

	internal void Project(Camera camera, Vector3 forward, Vector3 up)
	{
		strokes.Clear();
		Rect rect = rectTransform.rect;
		float num = Mathf.Min(rect.width, rect.height * camera.aspect);
		Vector2 vector = new Vector2(num, num / camera.aspect);
		if (HudProjection.Horizon(camera, out var start, out var end))
		{
			Add(Point(start, vector), Point(end, vector), Ivory, 2f);
		}
		Vector3 normalized = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
		if (!camera.orthographic && normalized.sqrMagnitude > 0.5f)
		{
			Vector3 vector2 = Vector3.Cross(Vector3.up, normalized);
			for (int i = -2; i <= 2; i++)
			{
				if (i != 0)
				{
					float f = (float)(i * 10) * (MathF.PI / 180f);
					Vector3 vector3 = normalized * Mathf.Cos(f) + Vector3.up * Mathf.Sin(f);
					Vector3 vector4 = vector2 * ((Mathf.Abs(i) == 1) ? 0.13f : 0.085f);
					if (HudProjection.Direction(camera, vector3 - vector4, out var point) && HudProjection.Direction(camera, vector3 + vector4, out var point2) && Inside(point) && Inside(point2))
					{
						Add(Point(point, vector), Point(point2, vector), Ivory, 1.7f);
					}
				}
			}
			if (HudProjection.Direction(camera, forward, out var point3) && Inside(point3))
			{
				Vector3 normalized2 = Vector3.Cross(up, forward).normalized;
				if (HudProjection.Direction(camera, forward + normalized2 * 0.1f, out var point4))
				{
					Vector2 vector5 = Point(point3, vector);
					Vector2 normalized3 = Vector2.Scale(point4 - point3, vector).normalized;
					Vector2 vector6 = vector5 + new Vector2(0f - normalized3.y, normalized3.x) * 5f;
					Vector2 vector7 = normalized3 * 23f;
					Rect rect2 = new Rect(rect.xMin + 4f, rect.yMin + 4f, rect.width - 8f, rect.height - 8f);
					if (normalized3.sqrMagnitude > 0.5f && rect2.Contains(vector5 - vector7) && rect2.Contains(vector5 + vector7) && rect2.Contains(vector6))
					{
						Add(vector5 - vector7, vector5 - normalized3 * 8f, Amber, 2.6f);
						Add(vector5 - normalized3 * 8f, vector6, Amber, 2.6f);
						Add(vector6, vector5 + normalized3 * 8f, Amber, 2.6f);
						Add(vector5 + normalized3 * 8f, vector5 + vector7, Amber, 2.6f);
					}
				}
			}
		}
		for (int j = -1; j <= 1; j += 2)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				Vector2 vector8 = new Vector2((float)j * (rect.width / 2f - 3f), (float)k * (rect.height / 2f - 3f));
				Add(vector8, vector8 - Vector2.right * j * 9f, Ivory, 1.5f);
				Add(vector8, vector8 - Vector2.up * k * 9f, Ivory, 1.5f);
			}
		}
		SetVerticesDirty();
	}

	private static bool Inside(Vector2 point)
	{
		if (point.x > 0.08f && point.x < 0.92f && point.y > 0.2f)
		{
			return point.y < 0.8f;
		}
		return false;
	}

	private static Vector2 Point(Vector2 viewport, Vector2 extent)
	{
		return Vector2.Scale(viewport - Vector2.one * 0.5f, extent);
	}

	private void Add(Vector2 start, Vector2 end, Color32 ink, float width)
	{
		strokes.Add(new Stroke
		{
			Start = start,
			End = end,
			Color = ink,
			Width = width
		});
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		foreach (Stroke stroke in strokes)
		{
			Quad(mesh, stroke, stroke.Width + 2.5f, Outline);
			Quad(mesh, stroke, stroke.Width, stroke.Color);
		}
	}

	private static void Quad(VertexHelper mesh, Stroke stroke, float width, Color32 ink)
	{
		Vector2 normalized = (stroke.End - stroke.Start).normalized;
		Vector2 vector = new Vector2(0f - normalized.y, normalized.x) * (width * 0.5f);
		int currentVertCount = mesh.currentVertCount;
		mesh.AddVert(stroke.Start - vector, ink, Vector2.zero);
		mesh.AddVert(stroke.Start + vector, ink, Vector2.zero);
		mesh.AddVert(stroke.End + vector, ink, Vector2.zero);
		mesh.AddVert(stroke.End - vector, ink, Vector2.zero);
		mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}
}
