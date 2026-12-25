using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class InstrumentTab : MaskableGraphic
{
	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Rect rect = rectTransform.rect;
		InstrumentFace.Round(mesh, rect, Mathf.Min(5f, rect.height * 0.18f), color);
	}
}
