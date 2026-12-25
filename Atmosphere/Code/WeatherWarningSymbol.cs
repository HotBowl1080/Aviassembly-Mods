using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class WeatherWarningSymbol : MaskableGraphic
{
	protected override void OnPopulateMesh(VertexHelper v)
	{
		v.Clear();
		Rect rect = rectTransform.rect;
		Color color = new Color32(232, 152, 15, byte.MaxValue);
		v.AddVert(new Vector2(rect.center.x, rect.yMax), color, Vector2.zero);
		v.AddVert(new Vector2(rect.xMin, rect.yMin), color, Vector2.zero);
		v.AddVert(new Vector2(rect.xMax, rect.yMin), color, Vector2.zero);
		v.AddTriangle(0, 1, 2);
	}
}
