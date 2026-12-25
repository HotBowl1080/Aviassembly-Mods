using UnityEngine;

namespace Aviassembly.Atmosphere;

public static class HudProjection
{
	public static float Heading(Vector3 forward)
	{
		if (!(new Vector2(forward.x, forward.z).sqrMagnitude < 1E-06f))
		{
			return Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * 57.29578f, 360f);
		}
		return float.NaN;
	}

	public static int RoundedHeading(float heading)
	{
		return Mathf.RoundToInt(Mathf.Repeat(heading, 360f)) % 360;
	}

	public static float Pitch(Vector3 forward)
	{
		return Mathf.Asin(Mathf.Clamp(forward.normalized.y, -1f, 1f)) * 57.29578f;
	}

	public static float Bank(Vector3 forward, Vector3 up)
	{
		Vector3 vector = Vector3.ProjectOnPlane(Vector3.up, forward.normalized);
		Vector3 to = Vector3.ProjectOnPlane(up, forward.normalized);
		if (!(forward.sqrMagnitude < 1E-06f) && !(vector.sqrMagnitude < 1E-06f) && !(to.sqrMagnitude < 1E-06f))
		{
			return Vector3.SignedAngle(vector, to, forward);
		}
		return float.NaN;
	}

	public static bool Direction(Camera camera, Vector3 direction, out Vector2 point)
	{
		Vector3 vector = camera.WorldToViewportPoint(camera.transform.position + direction.normalized * 100f);
		point = new Vector2(vector.x, vector.y);
		return vector.z > 0f;
	}

	public static bool Horizon(Camera camera, out Vector2 start, out Vector2 end)
	{
		start = (end = Vector2.zero);
		if (camera.orthographic)
		{
			return false;
		}
		Vector3 lhs = camera.worldToCameraMatrix.MultiplyVector(Vector3.up);
		Matrix4x4 inverse = camera.projectionMatrix.inverse;
		float num = Vector3.Dot(lhs, inverse.GetColumn(0));
		float num2 = Vector3.Dot(lhs, inverse.GetColumn(1));
		float num3 = Vector3.Dot(lhs, inverse.GetColumn(2) + inverse.GetColumn(3));
		int count = 0;
		if (Mathf.Abs(num2) > 1E-06f)
		{
			Add(-0.84f, (0f - num3 + num * 0.84f) / num2, ref start, ref end, ref count);
			Add(0.84f, (0f - num3 - num * 0.84f) / num2, ref start, ref end, ref count);
		}
		if (Mathf.Abs(num) > 1E-06f)
		{
			Add((0f - num3 + num2 * 0.6f) / num, -0.6f, ref start, ref end, ref count);
			Add((0f - num3 - num2 * 0.6f) / num, 0.6f, ref start, ref end, ref count);
		}
		start = (start + Vector2.one) * 0.5f;
		end = (end + Vector2.one) * 0.5f;
		return count >= 2;
	}

	private static void Add(float x, float y, ref Vector2 a, ref Vector2 b, ref int count)
	{
		if (!(x < -0.8401f) && !(x > 0.8401f) && !(y < -0.6001f) && !(y > 0.6001f))
		{
			Vector2 vector = new Vector2(x, y);
			if (count == 0)
			{
				a = vector;
				count = 1;
			}
			else if ((vector - a).sqrMagnitude > 1E-06f)
			{
				b = vector;
				count = 2;
			}
		}
	}
}
