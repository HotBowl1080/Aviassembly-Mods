using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MachWorks.BackCountryOperations;

internal sealed class BushFlapControls : MonoBehaviour
{
	private static BushFlapControls activeControls;

	private BushWingFlaps[] wings = Array.Empty<BushWingFlaps>();

	private PlaneContainer plane;

	private int stage;

	internal void Prepare(PlaneContainer plane)
	{
		this.plane = plane;
		activeControls = this;
		wings = plane.GetComponentsInChildren<BushWingFlaps>();
		BushWingFlaps[] array = wings;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].ResetStage();
		}
		stage = 0;
	}

	internal static bool HasFlapsFor(PlaneContainer plane)
	{
		if ((bool)activeControls && activeControls.plane == plane)
		{
			return activeControls.HasFittedFlaps();
		}
		return false;
	}

	private void LateUpdate()
	{
		if (!SceneManager.GetSceneByName("Flying").isLoaded)
		{
			if (stage != 0)
			{
				BushWingFlaps[] array = wings;
				foreach (BushWingFlaps bushWingFlaps in array)
				{
					if ((bool)bushWingFlaps)
					{
						bushWingFlaps.ResetStage();
					}
				}
			}
			stage = 0;
		}
		else
		{
			if (!HasFittedFlaps())
			{
				return;
			}
			if (IntegratedFlapMod.HasSharedControls)
			{
				stage = IntegratedFlapMod.Stage;
			}
			else
			{
				Keyboard current = Keyboard.current;
				InputManager instance = Singleton<InputManager>.Instance;
				if (current != null && (bool)instance && !instance.currentInputBlocker)
				{
					if (current.rightBracketKey.wasPressedThisFrame)
					{
						stage = Mathf.Min(3, stage + 1);
					}
					if (current.leftBracketKey.wasPressedThisFrame)
					{
						stage = Mathf.Max(0, stage - 1);
					}
				}
			}
			BushWingFlaps[] array = wings;
			foreach (BushWingFlaps bushWingFlaps2 in array)
			{
				if ((bool)bushWingFlaps2)
				{
					bushWingFlaps2.MoveToStage(stage);
				}
			}
		}
	}

	private bool HasFittedFlaps()
	{
		return wings.Any((BushWingFlaps wing) => (bool)wing && wing.Kit != BushFlapKit.None);
	}

	private void OnGUI()
	{
		if (!IntegratedFlapMod.HasSharedControls && HasFittedFlaps() && SceneManager.GetSceneByName("Flying").isLoaded)
		{
			GUI.Label(new Rect(12f, (float)Screen.height - 38f, 250f, 24f), $"Flaps {stage}/3   [ retract · ] extend");
		}
	}

	private void OnDestroy()
	{
		if (activeControls == this)
		{
			activeControls = null;
		}
	}
}
