using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class InstrumentFace : MaskableGraphic
{
	public bool Inset;

	public Color? Fill;

	internal void SetToggle(bool enabled)
	{
		Color value = (enabled ? new Color32(169, 210, 176, byte.MaxValue) : new Color32(223, 183, 178, byte.MaxValue));
		if (!(Fill == value))
		{
			Fill = value;
			SetVerticesDirty();
		}
	}

	protected override void OnPopulateMesh(VertexHelper v)
	{
		v.Clear();
		Rect rect = rectTransform.rect;
		Round(v, new Rect(rect.x + 1f, rect.y - 2f, rect.width, rect.height), 10f, new Color32(25, 26, 28, 90));
		Round(v, rect, 10f, new Color32(250, 250, 247, byte.MaxValue));
		Round(v, Shrink(rect, 2f), 8f, Fill ?? ((Color)(Inset ? new Color32(96, 98, 102, byte.MaxValue) : new Color32(205, 206, 210, byte.MaxValue))));
	}

	private static Rect Shrink(Rect r, float n)
	{
		return new Rect(r.x + n, r.y + n, r.width - 2f * n, r.height - 2f * n);
	}

	internal static void Round(VertexHelper v, Rect r, float radius, Color c)
	{
		radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) / 2f);
		int currentVertCount = v.currentVertCount;
		v.AddVert(r.center, c, Vector2.zero);
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 9; j++)
			{
				float f = ((float)i + (float)j / 8f) * MathF.PI / 2f;
				Vector2 vector = new Vector2((i == 0 || i == 3) ? (r.xMax - radius) : (r.xMin + radius), (i < 2) ? (r.yMax - radius) : (r.yMin + radius));
				v.AddVert(vector + new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * radius, c, Vector2.zero);
			}
		}
		for (int k = 0; k < 36; k++)
		{
			v.AddTriangle(currentVertCount, currentVertCount + 1 + k, currentVertCount + 1 + (k + 1) % 36);
		}
	}
}
