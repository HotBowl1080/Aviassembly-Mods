using UnityEngine;

namespace Aviassembly.Atmosphere;

internal struct ArrivalGate
{
	internal Vector3 Point;

	internal Vector3 Normal;

	internal float Width;

	internal float Height;

	internal bool StartsShortFinal;

	internal ArrivalGate(Vector3 p, float w, float h)
	{
		Point = p;
		Width = w;
		Height = h;
		Normal = Vector3.forward;
		StartsShortFinal = false;
	}

	internal bool Crossed(Vector3 from, Vector3 to)
	{
		if (ForwardIntersection(from, to, out var hit))
		{
			return Contains(hit);
		}
		return false;
	}

	internal bool ForwardIntersection(Vector3 from, Vector3 to, out Vector3 hit)
	{
		float num = Vector3.Dot(from - Point, Normal);
		float num2 = Vector3.Dot(to - Point, Normal);
		hit = default;
		if (num >= 0f || num2 < 0f || num2 - num < 0.001f)
		{
			return false;
		}
		hit = Vector3.LerpUnclamped(from, to, (0f - num) / (num2 - num));
		return true;
	}

	internal bool Contains(Vector3 hit)
	{
		Vector3 lhs = hit - Point;
		if (Mathf.Abs(lhs.y) <= Height * 0.5f)
		{
			return Mathf.Abs(Vector3.Dot(lhs, Vector3.Cross(Vector3.up, Normal))) <= Width * 0.5f;
		}
		return false;
	}
}
