using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class FlapOptionCircle : MaskableGraphic
{
	public bool outline;

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		Draw(mesh, rectTransform.rect, color, outline);
	}

	internal static void Draw(VertexHelper mesh, Rect rect, Color32 ink, bool outline)
	{
		mesh.Clear();
		Vector2 center = rect.center;
		float num = Mathf.Min(rect.width, rect.height) * 0.5f;
		Color32 color = ink;
		color.a = 0;
		for (int i = 0; i < 32; i++)
		{
			double num2 = (double)i * 2.0 * Math.PI / 32.0;
			Vector2 vector = new Vector2((float)Math.Cos(num2), (float)Math.Sin(num2));
			mesh.AddVert(center + vector * (outline ? (num * 0.7f) : 0f), outline ? color : ink, Vector2.zero);
			mesh.AddVert(center + vector * (outline ? (num * 0.8f) : (num * 0.5f)), ink, Vector2.zero);
			mesh.AddVert(center + vector * (num - 0.65f), ink, Vector2.zero);
			mesh.AddVert(center + vector * num, color, Vector2.zero);
			int num3 = i * 4;
			int num4 = (i + 1) % 32 * 4;
			for (int j = 0; j < 3; j++)
			{
				mesh.AddTriangle(num3 + j, num4 + j + 1, num3 + j + 1);
				mesh.AddTriangle(num3 + j, num4 + j, num4 + j + 1);
			}
		}
	}
}
