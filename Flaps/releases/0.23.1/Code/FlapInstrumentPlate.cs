using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class FlapInstrumentPlate : MaskableGraphic
{
	private float position;

	internal void SetPosition(float stage)
	{
		position = stage;
		SetVerticesDirty();
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		Paint(mesh, rectTransform.rect, position);
	}

	internal static void Paint(VertexHelper mesh, Rect rect, float stage)
	{
		mesh.Clear();
		float xMin = rect.xMin;
		float yMin = rect.yMin;
		float width = rect.width;
		float height = rect.height;
		Rounded(mesh, xMin + 1.5f, yMin - 2f, width, height, 18f, new Color32(25, 24, 30, 110));
		Rounded(mesh, xMin, yMin, width, height, 18f, new Color32(252, 252, 250, byte.MaxValue));
		Rounded(mesh, xMin + 3f, yMin + 3f, width - 6f, height - 6f, 15f, new Color32(162, 162, 160, byte.MaxValue));
		Rounded(mesh, xMin + 6f, yMin + 6f, width - 12f, height - 12f, 12f, new Color32(197, 197, 195, byte.MaxValue));
		Rounded(mesh, xMin + 8f, yMin + 8f, width - 16f, height - 16f, 10f, new Color32(207, 207, 205, byte.MaxValue));
		float num = rect.yMax - 34f;
		float num2 = rect.yMin + 34f;
		for (int i = 0; i < 4; i++)
		{
			float num3 = Mathf.Lerp(num, num2, (float)i / 3f);
			Rounded(mesh, rect.center.x - 21f, num3 - 4.3f, 42f, 8.6f, 4.3f, new Color32(15, 15, 15, byte.MaxValue));
		}
		Rounded(mesh, rect.center.x - 4.8f, num2 - 7f, 9.6f, num - num2 + 14f, 4.8f, new Color32(77, 77, 75, byte.MaxValue));
		Rounded(mesh, rect.center.x - 2.7f, num2 - 5f, 3f, num - num2 + 10f, 1.5f, new Color32(121, 121, 117, byte.MaxValue));
		float num4 = Mathf.Lerp(num, num2, Mathf.Clamp(stage, 0f, 3f) / 3f);
		Ball(mesh, new Vector2(rect.center.x + 1.8f, num4 - 2.2f), 16.4f, shadow: true);
		Ball(mesh, new Vector2(rect.center.x, num4), 15f, shadow: false);
	}

	private static void Ball(VertexHelper mesh, Vector2 center, float radius, bool shadow)
	{
		int currentVertCount = mesh.currentVertCount;
		for (int i = 0; i <= 8; i++)
		{
			float num = (float)i / 8f;
			for (int j = 0; j < 48; j++)
			{
				double num2 = (double)j * 2.0 * Math.PI / 48.0;
				float num3 = num * (float)Math.Cos(num2);
				float num4 = num * (float)Math.Sin(num2);
				float num5 = Mathf.Clamp01(0.63f + 0.25f * (float)Math.Sqrt(Math.Max(0f, 1f - num * num)) - 0.17f * num3 + 0.17f * num4);
				byte b = (byte)(num5 * 255f);
				Color32 color = (shadow ? new Color32(20, 20, 20, (byte)((i != 8) ? 90u : 0u)) : new Color32(b, b, (byte)Math.Max(0, b - 2), (byte)((i != 8) ? 255u : 0u)));
				mesh.AddVert(center + new Vector2(num3, num4) * radius, color, Vector2.zero);
				if (i != 0)
				{
					int num6 = currentVertCount + i * 48 + j;
					int num7 = currentVertCount + i * 48 + (j + 1) % 48;
					mesh.AddTriangle(num6 - 48, num7, num6);
					mesh.AddTriangle(num6 - 48, num7 - 48, num7);
				}
			}
		}
	}

	private static void Rounded(VertexHelper mesh, float x, float y, float width, float height, float radius, Color32 ink)
	{
		int currentVertCount = mesh.currentVertCount;
		mesh.AddVert(new Vector3(x + width * 0.5f, y + height * 0.5f), ink, Vector2.zero);
		for (int i = 0; i < 4; i++)
		{
			float num = ((i == 0 || i == 3) ? (x + width - radius) : (x + radius));
			float num2 = ((i < 2) ? (y + height - radius) : (y + radius));
			for (int j = 0; j < 8; j++)
			{
				double num3 = ((double)i + (double)j / 7.0) * Math.PI * 0.5;
				mesh.AddVert(new Vector3(num + radius * (float)Math.Cos(num3), num2 + radius * (float)Math.Sin(num3)), ink, Vector2.zero);
			}
		}
		for (int k = 0; k < 32; k++)
		{
			mesh.AddTriangle(currentVertCount, currentVertCount + 1 + (k + 1) % 32, currentVertCount + 1 + k);
		}
	}
}
