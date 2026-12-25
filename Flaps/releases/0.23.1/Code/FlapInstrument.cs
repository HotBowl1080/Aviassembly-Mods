using UnityEngine;

public sealed class FlapInstrument : MonoBehaviour
{
	internal const float Width = 72f;

	internal const float Height = 274f;

	internal const float Gap = 30f;

	internal const float EndInset = 34f;

	private SpeedDial dial;

	private RectTransform face;

	private FlapInstrumentPlate plate;

	private float handleStage;

	private float velocity;

	internal void Attach(SpeedDial value)
	{
		dial = value;
		FlapsPlugin.flightUI = dial.GetComponentInParent<FlyingUIController>();
	}

	private void Build()
	{
		GameObject gameObject = new GameObject("Flap lever", typeof(RectTransform), typeof(FlapInstrumentPlate), typeof(FlapLeverInput));
		face = (RectTransform)gameObject.transform;
		face.SetParent(dial.transform, worldPositionStays: false);
		RectTransform rectTransform = face;
		Vector2 anchorMin = (face.anchorMax = new Vector2(0f, 0.5f));
		rectTransform.anchorMin = anchorMin;
		face.pivot = new Vector2(1f, 0.5f);
		face.anchoredPosition = new Vector2(-30f, 0f);
		face.sizeDelta = new Vector2(72f, 274f);
		plate = gameObject.GetComponent<FlapInstrumentPlate>();
		handleStage = FlapsPlugin.stage;
		plate.SetPosition(handleStage);
	}

	private void LateUpdate()
	{
		if (!dial)
		{
			return;
		}
		bool showSelector = FlapsPlugin.ShowSelector;
		if (showSelector && !face)
		{
			Build();
		}
		if (!face)
		{
			return;
		}
		if (face.gameObject.activeSelf != showSelector)
		{
			face.gameObject.SetActive(showSelector);
		}
		if (showSelector)
		{
			float num = Mathf.SmoothDamp(handleStage, FlapsPlugin.stage, ref velocity, 0.16f, 12f, Time.unscaledDeltaTime);
			if (Mathf.Abs(num - (float)FlapsPlugin.stage) < 0.0005f)
			{
				num = FlapsPlugin.stage;
				velocity = 0f;
			}
			if (num != handleStage)
			{
				handleStage = num;
				plate.SetPosition(num);
			}
		}
	}

	private void OnDisable()
	{
		if ((bool)face)
		{
			face.gameObject.SetActive(value: false);
		}
	}

	private void OnDestroy()
	{
		if ((bool)face)
		{
			Object.Destroy(face.gameObject);
		}
	}
}
