using UnityEngine;
using UnityEngine.EventSystems;

public sealed class FlapLeverInput : MonoBehaviour, IPointerDownHandler, IEventSystemHandler, IBeginDragHandler, IDragHandler
{
	internal static int StageAt(float y, Rect rect)
	{
		float num = rect.yMax - 34f;
		float num2 = rect.yMin + 34f;
		return Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01((num - y) / (num - num2)) * 3f), 0, 3);
	}

	private void Select(PointerEventData pointer)
	{
		if (pointer.button == PointerEventData.InputButton.Left)
		{
			RectTransform rectTransform = (RectTransform)transform;
			if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, pointer.position, pointer.pressEventCamera, out var localPoint))
			{
				FlapsPlugin.SelectStage(StageAt(localPoint.y, rectTransform.rect));
			}
		}
	}

	public void OnPointerDown(PointerEventData pointer)
	{
		Select(pointer);
	}

	public void OnBeginDrag(PointerEventData pointer)
	{
		Select(pointer);
	}

	public void OnDrag(PointerEventData pointer)
	{
		Select(pointer);
	}
}
