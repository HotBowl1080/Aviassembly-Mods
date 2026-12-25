using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class HudLayoutHandle : MaskableGraphic, IPointerDownHandler, IEventSystemHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
	private HudLayoutEditor editor;

	private string id;

	private int pointer = int.MinValue;

	internal void Initialize(HudLayoutEditor owner, string widgetId)
	{
		editor = owner;
		id = widgetId;
	}

	public void OnPointerDown(PointerEventData data)
	{
		if (data.button == PointerEventData.InputButton.Left)
		{
			editor.Select(id);
		}
	}

	public void OnBeginDrag(PointerEventData data)
	{
		if (data.button == PointerEventData.InputButton.Left && pointer == int.MinValue)
		{
			pointer = data.pointerId;
			editor.BeginDrag(id, data.pressPosition);
		}
	}

	public void OnDrag(PointerEventData data)
	{
		if (pointer == data.pointerId)
		{
			editor.Drag(id, data.position);
		}
	}

	public void OnEndDrag(PointerEventData data)
	{
		if (pointer == data.pointerId)
		{
			Release();
		}
	}

	private void OnApplicationFocus(bool focused)
	{
		if (!focused)
		{
			Release();
		}
	}

	protected override void OnDisable()
	{
		Release();
		base.OnDisable();
	}

	private void Release()
	{
		if (pointer != int.MinValue)
		{
			editor.EndDrag(id);
			pointer = int.MinValue;
		}
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Rect rect = rectTransform.rect;
		AddStrip(mesh, new Rect(rect.xMin, rect.yMin, rect.width, 2f));
		AddStrip(mesh, new Rect(rect.xMin, rect.yMax - 2f, rect.width, 2f));
		AddStrip(mesh, new Rect(rect.xMin, rect.yMin, 2f, rect.height));
		AddStrip(mesh, new Rect(rect.xMax - 2f, rect.yMin, 2f, rect.height));
	}

	private void AddStrip(VertexHelper mesh, Rect strip)
	{
		int currentVertCount = mesh.currentVertCount;
		mesh.AddVert(new Vector2(strip.xMin, strip.yMin), color, Vector2.zero);
		mesh.AddVert(new Vector2(strip.xMin, strip.yMax), color, Vector2.zero);
		mesh.AddVert(new Vector2(strip.xMax, strip.yMax), color, Vector2.zero);
		mesh.AddVert(new Vector2(strip.xMax, strip.yMin), color, Vector2.zero);
		mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}
}
