using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal readonly struct ChartApproach
{
	internal readonly ArrivalEnd End;

	internal readonly List<ArrivalGate> Path;

	internal readonly List<Vector3> Connector;

	internal readonly int First;

	internal readonly string Phase;

	internal readonly bool Active;

	internal readonly bool Climb;

	internal readonly bool AirportBearing;

	private readonly ArrivalJoin join;

	internal bool HasPath
	{
		get
		{
			if (Path != null)
			{
				return Path.Count > 0;
			}
			return false;
		}
	}

	internal Vector3 Finish
	{
		get
		{
			if (!Climb)
			{
				if (!End.IsRunway)
				{
					return End.Threshold;
				}
				return ArrivalLeg.LandingGate(End, Path[Path.Count - 1]).Point;
			}
			return Path[Path.Count - 1].Point;
		}
	}

	internal Vector3 BearingTarget
	{
		get
		{
			if (HasPath)
			{
				if (First >= Path.Count)
				{
					return Finish;
				}
				return Path[First].Point;
			}
			return End.Threshold;
		}
	}

	internal ChartApproach(ArrivalEnd end, List<ArrivalGate> path, int first, string phase, bool active, bool climb, List<Vector3> connector = null, bool airportBearing = false, ArrivalJoin join = default(ArrivalJoin))
	{
		End = end;
		Path = path;
		First = first;
		Phase = phase;
		Active = active;
		Climb = climb;
		Connector = connector;
		AirportBearing = airportBearing;
		this.join = join;
	}

	internal int ConnectorStart(Vector3 aircraft)
	{
		return join.FirstConnectorPoint(aircraft);
	}

	internal float DistanceFrom(Vector3 aircraft)
	{
		return ArrivalJoin.DistanceAlongJoin(Connector, aircraft, BearingTarget, ConnectorStart(aircraft));
	}

	internal static ChartApproach Planned(ArrivalPlanning plan)
	{
		ArrivalJoin arrivalJoin = plan.Join;
		string text = (plan.End.IsRunway ? ArrivalRouteInfo.Notice(arrivalJoin.Path, arrivalJoin.Gate) : "");
		string phase = ((text != "") ? text : plan.JoinStatus);
		return new ChartApproach(plan.End, arrivalJoin.Path, arrivalJoin.Gate, phase, active: false, climb: false, arrivalJoin.Connector, plan.ShowAirportBearing, arrivalJoin);
	}
}
