using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class AirportListFocus : MonoBehaviour, ISelectHandler, IEventSystemHandler
{
	internal ScrollRect Scroll;

	public void OnSelect(BaseEventData eventData)
	{
		RectTransform rectTransform = (RectTransform)transform;
		RectTransform content = Scroll.content;
		float height = Scroll.viewport.rect.height;
		float num = Mathf.Max(0f, content.rect.height - height);
		float num2 = 0f - rectTransform.anchoredPosition.y - rectTransform.rect.height * 0.5f;
		float num3 = num2 + rectTransform.rect.height;
		float y = content.anchoredPosition.y;
		if (!(num <= 0f) && (!(num2 >= y) || !(num3 <= y + height)))
		{
			Scroll.StopMovement();
			Scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(((num2 < y) ? num2 : (num3 - height)) / num);
		}
	}
}
