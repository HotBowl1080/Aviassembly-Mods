using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachDeviation : MaskableGraphic
{
	private float horizontal;

	private float vertical;

	private bool glide;

	private bool verticalScale = true;

	internal void Set(ArrivalLeg leg, bool showGlide)
	{
		float num = Mathf.Clamp((0f - leg.Lateral) / Mathf.Max(8f, leg.Width * 0.5f), -1f, 1f);
		float num2 = Mathf.Clamp((0f - leg.Vertical) / Mathf.Max(5f, leg.Height * 0.5f), -1f, 1f);
		bool flag = showGlide && leg.InsideCorridor;
		if (!(Mathf.Abs(num - horizontal) < 0.009f) || !(Mathf.Abs(num2 - vertical) < 0.009f) || glide != flag || verticalScale != showGlide)
		{
			horizontal = num;
			vertical = num2;
			glide = flag;
			verticalScale = showGlide;
			SetVerticesDirty();
		}
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Color32 color = new Color32(180, 201, 210, byte.MaxValue);
		Vector2 vector = new Vector2(-36f, 0f);
		Vector2 vector2 = new Vector2(73f, 0f);
		WeatherSymbol.Stroke(mesh, vector + Vector2.left * 38f, vector + Vector2.right * 38f, 1.5f, color);
		if (verticalScale)
		{
			WeatherSymbol.Stroke(mesh, vector2 + Vector2.down * 11f, vector2 + Vector2.up * 11f, 1.5f, color);
		}
		for (int i = -2; i <= 2; i++)
		{
			Vector2 vector3 = vector + Vector2.right * (19 * i);
			WeatherSymbol.Stroke(mesh, vector3 + Vector2.down * 3f, vector3 + Vector2.up * 3f, 1.7f, color);
			vector3 = vector2 + Vector2.up * (5.5f * (float)i);
			if (verticalScale)
			{
				WeatherSymbol.Stroke(mesh, vector3 + Vector2.left * 3f, vector3 + Vector2.right * 3f, 1.7f, color);
			}
		}
		Marker(mesh, vector + Vector2.right * (38f * horizontal));
		if (glide)
		{
			Marker(mesh, vector2 + Vector2.up * (11f * vertical));
		}
	}

	private static void Marker(VertexHelper mesh, Vector2 center)
	{
		int currentVertCount = mesh.currentVertCount;
		Color32 color = new Color32(115, 237, 220, byte.MaxValue);
		mesh.AddVert(center + Vector2.up * 5f, color, Vector2.zero);
		mesh.AddVert(center + Vector2.right * 5f, color, Vector2.zero);
		mesh.AddVert(center + Vector2.down * 5f, color, Vector2.zero);
		mesh.AddVert(center + Vector2.left * 5f, color, Vector2.zero);
		mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}
}
