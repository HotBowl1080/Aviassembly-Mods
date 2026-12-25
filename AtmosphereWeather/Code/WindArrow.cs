using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class WindArrow : MaskableGraphic
{
	internal static WindArrow Create(Transform parent, string name, Vector2 position, float size)
	{
		WindArrow windArrow = InstrumentUi.Rect(parent, name, position, Vector2.one * size).gameObject.AddComponent<WindArrow>();
		windArrow.color = new Color32(53, 77, 92, byte.MaxValue);
		windArrow.raycastTarget = false;
		return windArrow;
	}

	public void Set(Vector3 wind)
	{
		Set(wind, 0f);
	}

	public void Set(Vector3 wind, float referenceHeading)
	{
		wind.y = 0f;
		enabled = FlightTelemetry.Finite(wind) && wind.sqrMagnitude >= 0.25f && FlightTelemetry.Finite(referenceHeading);
		if (enabled)
		{
			rectTransform.localRotation = Quaternion.Euler(0f, 0f, 0f - Mathf.DeltaAngle(referenceHeading, FlightTelemetry.Heading(wind)));
		}
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		float radius = rectTransform.rect.width * 0.48f;
		Vector2 center = rectTransform.rect.center;
		Point(mesh, center, radius, 0f, 1f);
		Point(mesh, center, radius, 0.63f, 0.06f);
		Point(mesh, center, radius, -0.63f, 0.06f);
		mesh.AddTriangle(0, 1, 2);
		Point(mesh, center, radius, -0.16f, 0.1f);
		Point(mesh, center, radius, 0.16f, 0.1f);
		Point(mesh, center, radius, 0.16f, -0.86f);
		Point(mesh, center, radius, -0.16f, -0.86f);
		mesh.AddTriangle(3, 4, 5);
		mesh.AddTriangle(3, 5, 6);
	}

	private void Point(VertexHelper mesh, Vector2 center, float radius, float x, float y)
	{
		mesh.AddVert(center + new Vector2(x, y) * radius, color, Vector2.zero);
	}
}
