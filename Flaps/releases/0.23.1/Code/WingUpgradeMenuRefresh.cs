using System;
using UnityEngine;

public sealed class WingUpgradeMenuRefresh : MonoBehaviour
{
	internal Action refresh;

	private void LateUpdate()
	{
		if (refresh != null)
		{
			refresh();
		}
	}
}
