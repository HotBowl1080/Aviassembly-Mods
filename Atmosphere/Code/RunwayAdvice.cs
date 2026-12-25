using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class RunwayAdvice
{
	internal static RunwayTerrain Survey(ArrivalEnd end, ArrivalPath.Surface surface)
	{
		float aim = RunwayGlide.Aim(end.Size.y);
		bool flag = false;
		for (int i = 20; i <= 2200; i += 20)
		{
			Vector3 vector = end.Threshold - end.Forward * i;
			float num = end.Threshold.y + RunwayGlide.Height(aim, -i);
			float num2 = Mathf.Lerp(2f, 12f, Mathf.InverseLerp(165f, 1750f, i));
			float num3 = Mathf.Min(16f, end.Size.x * 0.4f);
			for (int j = -1; j <= 1; j++)
			{
				if (!surface(vector + end.Right * ((float)j * num3), out var h))
				{
					return RunwayTerrain.Unknown;
				}
				if (!(h + num2 <= num))
				{
					if (i <= 360)
					{
						return RunwayTerrain.Limited;
					}
					flag = true;
				}
			}
		}
		if (!flag)
		{
			return RunwayTerrain.Open;
		}
		return RunwayTerrain.Constrained;
	}

	internal static ArrivalEnd Recommend(IReadOnlyList<ArrivalEnd> ends, Vector3 aircraft, Vector3 wind, Func<ArrivalEnd, RunwayTerrain> terrain)
	{
		ArrivalEnd result = null;
		float num = float.PositiveInfinity;
		foreach (ArrivalEnd end in ends)
		{
			if (!end.IsRunway)
			{
				continue;
			}
			RunwayTerrain runwayTerrain = terrain(end);
			if (runwayTerrain != RunwayTerrain.Unknown && runwayTerrain != RunwayTerrain.Limited)
			{
				Vector3 vector = Vector3.ProjectOnPlane(end.Threshold - aircraft, Vector3.up);
				float alignment = ((vector.sqrMagnitude < 160000f) ? 0f : Vector3.Angle(vector, end.Forward));
				float num2 = MissionApproach.RunwayCost(end, alignment, wind) + (float)((runwayTerrain == RunwayTerrain.Constrained) ? 110 : 0);
				if (num2 < num)
				{
					num = num2;
					result = end;
				}
			}
		}
		return result;
	}
}
