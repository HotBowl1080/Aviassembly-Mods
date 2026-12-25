using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class VisibilityEye : MaskableGraphic
{
	public bool Visible { get; private set; }

	public void SetVisible(bool visible)
	{
		if (Visible != visible)
		{
			Visible = visible;
			SetVerticesDirty();
		}
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Rect rect = rectTransform.rect;
		Vector2 center = rect.center;
		Color ink = InstrumentUi.Ink;
		float num = rect.width * 0.44f;
		float num2 = rect.height * 0.32f;
		for (int i = -1; i <= 1; i += 2)
		{
			Vector2 a = center + Vector2.left * num;
			for (int j = 1; j <= 12; j++)
			{
				float num3 = (float)j / 12f;
				Vector2 vector = center + new Vector2((2f * num3 - 1f) * num, (float)i * num2 * Mathf.Sin(num3 * MathF.PI));
				WeatherSymbol.Stroke(mesh, a, vector, 1.9f, ink);
				a = vector;
			}
		}
		InstrumentFace.Round(mesh, new Rect(center.x - 2.8f, center.y - 2.8f, 5.6f, 5.6f), 2.8f, ink);
		if (!Visible)
		{
			Vector2 vector2 = new Vector2(num * 0.86f, (0f - rect.height) * 0.46f);
			WeatherSymbol.Stroke(mesh, center - vector2, center + vector2, 4.6f, new Color32(205, 206, 210, byte.MaxValue));
			WeatherSymbol.Stroke(mesh, center - vector2, center + vector2, 2.2f, ink);
		}
	}
}
