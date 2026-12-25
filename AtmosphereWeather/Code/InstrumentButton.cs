using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class InstrumentButton : Button
{
	private RectTransform face;

	private float releaseAfter;

	private bool held;

	internal static InstrumentButton Create(RectTransform target, bool inset = false)
	{
		target.gameObject.AddComponent<Image>().color = Color.clear;
		RectTransform rectTransform = InstrumentUi.Face(target, "Button face", Vector2.zero, target.sizeDelta, inset);
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		InstrumentButton instrumentButton = target.gameObject.AddComponent<InstrumentButton>();
		instrumentButton.face = rectTransform;
		instrumentButton.targetGraphic = rectTransform.GetComponent<InstrumentFace>();
		return instrumentButton;
	}

	private void PressFace()
	{
		if ((bool)face && IsInteractable())
		{
			face.localScale = Vector3.one * 0.9f;
			releaseAfter = Time.unscaledTime + 0.075f;
		}
	}

	public override void OnPointerDown(PointerEventData e)
	{
		base.OnPointerDown(e);
		if (e.button == PointerEventData.InputButton.Left && IsInteractable())
		{
			held = true;
			PressFace();
		}
	}

	public override void OnPointerUp(PointerEventData e)
	{
		base.OnPointerUp(e);
		if (e.button == PointerEventData.InputButton.Left)
		{
			held = false;
		}
	}

	public override void OnPointerClick(PointerEventData e)
	{
		if (e.button == PointerEventData.InputButton.Left)
		{
			PressFace();
		}
		base.OnPointerClick(e);
	}

	public override void OnSubmit(BaseEventData e)
	{
		PressFace();
		base.OnSubmit(e);
	}

	private void Update()
	{
		if ((bool)face && (!held || !IsInteractable()) && !(Time.unscaledTime < releaseAfter) && !(face.localScale.x >= 1f))
		{
			face.localScale = Vector3.one * Mathf.MoveTowards(face.localScale.x, 1f, Time.unscaledDeltaTime * 1.4f);
		}
	}

	private void OnApplicationFocus(bool focused)
	{
		if (!focused)
		{
			held = false;
			releaseAfter = 0f;
		}
	}

	protected override void OnDisable()
	{
		held = false;
		releaseAfter = 0f;
		if ((bool)face)
		{
			face.localScale = Vector3.one;
		}
		base.OnDisable();
	}
}
