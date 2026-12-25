using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestLightOpenings
{
	internal const float HousingRadius = 0.33f;

	private static readonly Vector2[] padOutline = MakePadOutline();

	private readonly RunwayGenerator strip;

	private readonly Airport airport;

	private List<StockRunwayVerge.Entrance> entrances;

	private Vector2 surveyedSize;

	private float surveyedOutline;

	private WindFarmWorks works;

	private readonly int[] padSides = new int[2];

	private float nextPadCheck;

	private int revision;

	internal int Revision
	{
		get
		{
			Refresh();
			return revision;
		}
	}

	internal ForestLightOpenings(RunwayGenerator strip, Airport airport)
	{
		this.strip = strip;
		this.airport = airport;
	}

	private void Refresh()
	{
		if (!strip)
		{
			return;
		}
		if (surveyedSize != strip.runwaySize || surveyedOutline != strip.outlineSize)
		{
			surveyedSize = strip.runwaySize;
			surveyedOutline = strip.outlineSize;
			entrances = null;
			revision++;
		}
		if (airport?.id != "TurbinesDefaultContinentType" || Time.unscaledTime < nextPadCheck)
		{
			return;
		}
		nextPadCheck = Time.unscaledTime + 0.25f;
		if (!works)
		{
			strip.TryGetComponent<WindFarmWorks>(out works);
		}
		for (int i = 0; i < padSides.Length; i++)
		{
			int num = (works ? works.BuiltPadSide(i) : 0);
			if (num != padSides[i])
			{
				padSides[i] = num;
				revision++;
			}
		}
	}

	internal bool Blocks(Vector3 local)
	{
		if (!strip || airport == null || strip.runwaySize.x <= 0f || strip.runwaySize.y <= 0f)
		{
			return false;
		}
		Refresh();
		if (airport.id == "TurbinesDefaultContinentType")
		{
			return BlocksWind(local);
		}
		if (airport.id == "Village3DefaultContinentType" && local.x > 0f)
		{
			return Mathf.Abs(local.z - TownAirfieldWorks.MaplewoodTaxiAxis(local.x, TownContracts.MaplewoodBay)) <= 7.33f;
		}
		if (airport.id == "DefaultBaseDefaultContinentType" && local.x > 0f && Mathf.Abs(local.z - TownContracts.BaseBay.z) <= 5.83f)
		{
			return true;
		}
		if (airport.id != "DefaultBaseDefaultContinentType" && airport.id != "HospitalDefaultContinentType" && airport.id != "RadioTowerDefaultContinentType")
		{
			return false;
		}
		if (entrances == null)
		{
			entrances = StockRunwayVerge.FindEntrances(strip, airport);
		}
		foreach (StockRunwayVerge.Entrance entrance in entrances)
		{
			if (local.x * (float)entrance.side > 0f && local.z >= entrance.begin - 0.33f && local.z <= entrance.end + 0.33f)
			{
				return true;
			}
		}
		return false;
	}

	private bool BlocksWind(Vector3 local)
	{
		float num = strip.runwaySize.x * 0.5f;
		Vector3 serviceOffset = OpeningAirfields.ServiceOffset;
		if (local.x >= num - 0.06f - 0.33f && local.x <= serviceOffset.x && Mathf.Abs(local.z - serviceOffset.z) <= 6.5299997f)
		{
			return true;
		}
		for (int i = 0; i < 2; i++)
		{
			float num2 = local.z - WindFarmWorks.PadStation(strip.runwaySize.y, i);
			if (!(Mathf.Abs(num2) > 19.33f) && IntersectsPad(new Vector2(Mathf.Abs(local.x) - num, num2)) && (padSides[i] == 0 || local.x * (float)padSides[i] > 0f))
			{
				return true;
			}
		}
		return false;
	}

	private static Vector2[] MakePadOutline()
	{
		int num = 25;
		Vector2[] array = new Vector2[2 * num];
		for (int i = 0; i < num; i++)
		{
			float num2 = (float)i / ((float)num - 1f) * 2f - 1f;
			WindFarmWorks.PadEdges(num2, out var inside, out var outside, out var _);
			array[i] = new Vector2(inside, num2 * 19f);
			array[array.Length - 1 - i] = new Vector2(outside, num2 * 19f);
		}
		return array;
	}

	private static bool IntersectsPad(Vector2 center)
	{
		bool flag = false;
		Vector2 vector = padOutline[padOutline.Length - 1];
		Vector2[] array = padOutline;
		for (int i = 0; i < array.Length; i++)
		{
			Vector2 vector2 = array[i];
			Vector2 vector3 = vector2 - vector;
			float num = Mathf.Clamp01(Vector2.Dot(center - vector, vector3) / vector3.sqrMagnitude);
			if ((center - (vector + num * vector3)).sqrMagnitude <= 0.10890001f)
			{
				return true;
			}
			if (vector.y > center.y != vector2.y > center.y && center.x < vector.x + vector3.x * (center.y - vector.y) / vector3.y)
			{
				flag = !flag;
			}
			vector = vector2;
		}
		return flag;
	}
}
