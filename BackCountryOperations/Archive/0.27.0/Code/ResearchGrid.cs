using System.Linq;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal static class ResearchGrid
{
	internal const float Cell = 200f;

	internal static int GridIndex(float coordinate)
	{
		return Mathf.FloorToInt(coordinate / 200f);
	}

	internal static int InsertAfter(ResearchTree tree, ResearchTreeItem parent)
	{
		if (!parent)
		{
			return (from item in tree.items
				where item
				select GridIndex(item.window.y)).DefaultIfEmpty(-1).Max() + 1;
		}
		int num = GridIndex(parent.window.y) + 1;
		foreach (ResearchTreeItem item in tree.items)
		{
			if ((bool)item && GridIndex(item.window.y) >= num)
			{
				Rect window = item.window;
				window.y += 200f;
				item.window = window;
			}
		}
		return num;
	}
}
