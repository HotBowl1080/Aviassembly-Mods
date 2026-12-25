using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class GateHeadingTape : MaskableGraphic
{
	private float difference;

	internal void Set(float turn)
	{
		if (Mathf.Abs(turn - difference) > 0.1f)
		{
			difference = turn;
			SetVerticesDirty();
		}
	}

	protected override void OnPopulateMesh(VertexHelper v)
	{
		v.Clear();
		for (int i = -2; i <= 2; i++)
		{
			float x = i * 22;
			WeatherSymbol.Stroke(v, new Vector2(x, 0f), new Vector2(x, (i == 0) ? 5 : 3), 1f, new Color(0.85f, 0.89f, 0.9f));
		}
		float num = Mathf.Clamp(difference / 45f, -1f, 1f) * 44f;
		int currentVertCount = v.currentVertCount;
		Color color = new Color(0.28f, 0.95f, 1f);
		v.AddVert(new Vector2(num, 1f), color, Vector2.zero);
		v.AddVert(new Vector2(num - 3f, -4f), color, Vector2.zero);
		v.AddVert(new Vector2(num + 3f, -4f), color, Vector2.zero);
		v.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
	}
}
