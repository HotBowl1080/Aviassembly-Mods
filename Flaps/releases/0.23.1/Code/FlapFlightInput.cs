using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class FlapFlightInput
{
	private Gamepad activePad;

	private bool armed;

	internal static bool Allowed
	{
		get
		{
			GameManager instance = Singleton<GameManager>.Instance;
			InputManager instance2 = Singleton<InputManager>.Instance;
			if (!instance || instance.Loading || instance.inMenu || instance.modalsOpen || Time.timeScale <= 0f || GameManager.gameMode != GameMode.Flying || ((bool)instance2 && (bool)instance2.currentInputBlocker))
			{
				return false;
			}
			MenuDialog instance3 = Singleton<MenuDialog>.Instance;
			if ((bool)instance3 && (((bool)instance3.settingsPanel && instance3.settingsPanel.activeInHierarchy) || ((bool)instance3.menuDialog && instance3.menuDialog.activeInHierarchy) || ((bool)instance3.saveDialog && instance3.saveDialog.activeInHierarchy) || ((bool)instance3.quitDialog && instance3.quitDialog.activeInHierarchy)))
			{
				return false;
			}
			EventSystem current = EventSystem.current;
			GameObject gameObject = (current ? current.currentSelectedGameObject : null);
			int result;
			if ((bool)gameObject)
			{
				TMP_InputField componentInParent = gameObject.GetComponentInParent<TMP_InputField>();
				result = ((((object)componentInParent == null || !componentInParent.isFocused) && !(gameObject.GetComponentInParent<InputField>()?.isFocused ?? false)) ? 1 : 0);
			}
			else
			{
				result = 1;
			}
			return (byte)result != 0;
		}
	}

	internal void Reset()
	{
		armed = false;
	}

	internal int ReadStep(bool allowed)
	{
		Gamepad current = Gamepad.current;
		if (current != activePad)
		{
			activePad = current;
			Reset();
		}
		if (!allowed)
		{
			Reset();
			return 0;
		}
		int result = ((current != null && current.enabled) ? ReadStick(current.rightStick.ReadValue().y) : 0);
		if (current == null || !current.enabled)
		{
			Reset();
		}
		Keyboard current2 = Keyboard.current;
		if (current2 != null)
		{
			if (current2.rightBracketKey.wasPressedThisFrame)
			{
				return 1;
			}
			if (current2.leftBracketKey.wasPressedThisFrame)
			{
				return -1;
			}
		}
		else
		{
			if (Input.GetKeyDown(KeyCode.RightBracket))
			{
				return 1;
			}
			if (Input.GetKeyDown(KeyCode.LeftBracket))
			{
				return -1;
			}
		}
		return result;
	}

	private int ReadStick(float vertical)
	{
		float num = Mathf.Abs(vertical);
		if (float.IsNaN(num) || float.IsInfinity(num))
		{
			Reset();
			return 0;
		}
		if (num <= 0.25f)
		{
			armed = true;
			return 0;
		}
		if (!armed || num < 0.65f)
		{
			return 0;
		}
		armed = false;
		return (vertical < 0f) ? 1 : (-1);
	}
}
