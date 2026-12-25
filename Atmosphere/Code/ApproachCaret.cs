using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachCaret : MaskableGraphic
{
	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		mesh.AddVert(new Vector2(-6f, 3f), color, Vector2.zero);
		mesh.AddVert(new Vector2(6f, 3f), color, Vector2.zero);
		mesh.AddVert(new Vector2(0f, -4f), color, Vector2.zero);
		mesh.AddTriangle(0, 1, 2);
	}
}
