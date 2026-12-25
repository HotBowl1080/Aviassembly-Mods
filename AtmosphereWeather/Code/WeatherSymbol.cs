using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class WeatherSymbol : MaskableGraphic
{
	private WeatherKind kind;

	public void Set(WeatherKind value)
	{
		if (kind != value)
		{
			kind = value;
			SetVerticesDirty();
		}
	}

	protected override void OnPopulateMesh(VertexHelper v)
	{
		v.Clear();
		Rect rect = rectTransform.rect;
		float num = Mathf.Min(rect.width, rect.height);
		Vector2 center = rect.center;
		Color ink = new Color32(85, 89, 88, byte.MaxValue);
		Color ink2 = new Color32(235, 158, 18, byte.MaxValue);
		Color ink3 = new Color32(48, 110, 166, byte.MaxValue);
		if (kind == WeatherKind.Clear || kind == WeatherKind.PartlyCloudy)
		{
			Vector2 vector = center + ((kind == WeatherKind.Clear) ? Vector2.zero : (new Vector2(-0.1f, 0.09f) * num));
			for (int i = 0; i < 8; i++)
			{
				float f = (float)i * MathF.PI / 4f;
				Vector2 vector2 = new Vector2(Mathf.Cos(f), Mathf.Sin(f));
				Stroke(v, vector + vector2 * num * 0.23f, vector + vector2 * num * 0.32f, num * 0.055f, ink);
			}
			Disc(v, vector, num * 0.18f, ink2);
		}
		if (kind == WeatherKind.Clear)
		{
			return;
		}
		Vector2 vector3 = center + Vector2.up * num * 0.05f;
		Cloud(v, vector3, num, ink);
		Cloud(v, vector3 + Vector2.up * num * 0.013f, num * 0.76f, new Color32(236, 237, 235, byte.MaxValue));
		if (kind == WeatherKind.LightRain || kind == WeatherKind.DistantStorm || kind == WeatherKind.MarginalVfr)
		{
			for (int j = -1; j <= 1; j++)
			{
				Stroke(v, center + new Vector2((float)j * 0.14f, -0.17f) * num, center + new Vector2((float)j * 0.14f - 0.065f, -0.3f) * num, num * 0.045f, ink3);
			}
		}
		if (kind == WeatherKind.DistantStorm)
		{
			Stroke(v, center + new Vector2(0.08f, 0.02f) * num, center + new Vector2(-0.04f, -0.15f) * num, num * 0.08f, ink2);
			Stroke(v, center + new Vector2(-0.04f, -0.15f) * num, center + new Vector2(0.1f, -0.13f) * num, num * 0.08f, ink2);
			Stroke(v, center + new Vector2(0.1f, -0.13f) * num, center + new Vector2(-0.02f, -0.32f) * num, num * 0.06f, ink2);
		}
		if (kind == WeatherKind.MarginalVfr)
		{
			Stroke(v, center + new Vector2(-0.28f, -0.39f) * num, center + new Vector2(0.23f, -0.39f) * num, num * 0.045f, ink);
		}
		if (kind == WeatherKind.Breezy || kind == WeatherKind.Gusty)
		{
			for (int k = 0; k < 3; k++)
			{
				Stroke(v, center + new Vector2(-0.28f + (float)k * 0.04f, -0.1f - (float)k * 0.09f) * num, center + new Vector2(0.28f - (float)k * 0.03f, -0.1f - (float)k * 0.09f) * num, num * 0.035f, ink);
			}
		}
	}

	private static void Cloud(VertexHelper v, Vector2 c, float s, Color ink)
	{
		Disc(v, c + new Vector2(-0.14f, 0f) * s, s * 0.12f, ink);
		Disc(v, c + new Vector2(0.02f, 0.08f) * s, s * 0.16f, ink);
		Disc(v, c + new Vector2(0.17f, 0f) * s, s * 0.12f, ink);
		InstrumentFace.Round(v, new Rect(c.x - 0.16f * s, c.y - 0.1f * s, 0.34f * s, 0.16f * s), s * 0.06f, ink);
	}

	private static void Disc(VertexHelper v, Vector2 p, float radius, Color ink)
	{
		InstrumentFace.Round(v, new Rect(p.x - radius, p.y - radius, radius * 2f, radius * 2f), radius, ink);
	}

	internal static void Stroke(VertexHelper v, Vector2 a, Vector2 b, float width, Color ink)
	{
		Vector2 vector = new Vector2(0f - (b - a).y, (b - a).x).normalized * width * 0.5f;
		int currentVertCount = v.currentVertCount;
		v.AddVert(a - vector, ink, Vector2.zero);
		v.AddVert(a + vector, ink, Vector2.zero);
		v.AddVert(b + vector, ink, Vector2.zero);
		v.AddVert(b - vector, ink, Vector2.zero);
		v.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		v.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}
}
