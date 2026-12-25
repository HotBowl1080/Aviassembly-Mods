using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class SiteArrival
{
	internal const float Grade = 0.08f;

	internal static IEnumerable<List<ArrivalGate>> Search(ArrivalEnd end, ArrivalPath.Surface terrain)
	{
		bool pad = end.Kind == LandingKind.Helipad;
		float handoff = (pad ? 115 : 235);
		float num = 0f;
		if (!pad)
		{
			for (int i = 0; (float)i <= handoff; i += 15)
			{
				for (int j = -1; j <= 1; j++)
				{
					Vector3 p = end.Threshold - end.Forward * i + end.Right * (j * 40);
					if (!terrain(p, out var h))
					{
						yield break;
					}
					num = Mathf.Max(num, h - end.Threshold.y - 0.08f * (float)i);
				}
			}
		}
		float[] array = (pad ? new float[1] : new float[4]
		{
			num,
			num + 70f,
			num + 155f,
			num + 275f
		});
		foreach (float extra in array)
		{
			float[] array2 = new float[4] { 1750f, 1150f, 725f, 450f };
			foreach (float num2 in array2)
			{
				List<ArrivalGate> list = new List<ArrivalGate>
				{
					Gate(handoff + 2f * num2 + 270f, 92f, 40f),
					Gate(handoff + 2f * num2, 92f, 40f),
					Gate(handoff + num2, 70f, 30f),
					Gate(handoff, pad ? 34 : 60, 18f),
					Gate(0f, pad ? 22 : 40, 0f)
				};
				float[] array3 = list.ConvertAll((ArrivalGate g) => g.Point.y).ToArray();
				for (int num3 = 0; num3 < 3; num3++)
				{
					array3[num3] += Vector3.Dot(list[3].Point - list[num3].Point, end.Forward) * 0.1f;
				}
				float num4 = ArrivalPath.TerrainMix(list, array3, terrain);
				if (num4 <= 1f)
				{
					for (int num5 = 0; num5 < 3; num5++)
					{
						ArrivalGate value = list[num5];
						value.Point.y = Mathf.Lerp(value.Point.y, array3[num5], Mathf.Min(1f, num4 + 0.025f));
						list[num5] = value;
					}
					list.RemoveAt(4);
					list.RemoveAt(0);
					yield return list;
					yield break;
				}
				yield return null;
			}
			ArrivalGate Gate(float distance, float width, float height)
			{
				Vector3 p2 = end.Threshold - end.Forward * distance;
				p2.y += end.ArrivalHeight + extra + 0.08f * distance;
				return new ArrivalGate(p2, width, height)
				{
					Normal = end.Forward
				};
			}
		}
	}
}
