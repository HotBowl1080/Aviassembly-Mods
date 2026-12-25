using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class ApproachHudPlacement
{
	internal const float Gutter = 6f;

	internal static bool Find(Vector2 viewport, Vector2 size, IReadOnlyList<Rect> occupied, out Vector2 position)
	{
		return FindNear(viewport, size, occupied, viewport.x * 0.5f, out position);
	}

	internal static bool FindNear(Vector2 viewport, Vector2 size, IReadOnlyList<Rect> occupied, float preferredCenter, out Vector2 position)
	{
		return FindAt(viewport, size, occupied, preferredCenter, viewport.y - 6f, out position);
	}

	internal static bool FindAt(Vector2 viewport, Vector2 size, IReadOnlyList<Rect> occupied, float preferredCenter, float preferredTop, out Vector2 position)
	{
		position = default;
		float num = viewport.y - 6f;
		if (size.x + 12f > viewport.x || size.y + 12f > viewport.y)
		{
			return false;
		}
		preferredTop = Mathf.Clamp(preferredTop, size.y + 6f, num);
		float num2 = Mathf.Clamp(preferredCenter - size.x * 0.5f, 6f, viewport.x - size.x - 6f);
		float num3 = float.PositiveInfinity;
		for (int i = -3; i < occupied.Count * 2; i++)
		{
			float num4 = i switch
			{
				-1 => viewport.x - size.x - 6f, 
				-2 => 6f, 
				-3 => num2, 
				_ => (i % 2 == 0) ? (occupied[i / 2].xMin - size.x - 6f) : (occupied[i / 2].xMax + 6f), 
			};
			if (num4 < 6f || num4 + size.x > viewport.x - 6f)
			{
				continue;
			}
			for (int j = -2; j < occupied.Count * 2; j++)
			{
				float num5 = j switch
				{
					-1 => num, 
					-2 => preferredTop, 
					_ => (j % 2 == 0) ? (occupied[j / 2].yMin - 6f) : (occupied[j / 2].yMax + size.y + 6f), 
				};
				if (num5 - size.y < 6f || num5 > num)
				{
					continue;
				}
				float num6 = Mathf.Abs(preferredTop - num5) + Mathf.Abs(num4 - num2) * 0.38f;
				if (num6 >= num3)
				{
					continue;
				}
				Rect rect = new Rect(num4, num5 - size.y, size.x, size.y);
				bool flag = true;
				for (int k = 0; k < occupied.Count; k++)
				{
					Rect other = occupied[k];
					other.xMin -= 5.99f;
					other.xMax += 5.99f;
					other.yMin -= 5.99f;
					other.yMax += 5.99f;
					if (rect.Overlaps(other))
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					position = new Vector2(num4, num5);
					if (num6 < 0.01f)
					{
						return true;
					}
					num3 = num6;
				}
			}
		}
		return !float.IsPositiveInfinity(num3);
	}
}
