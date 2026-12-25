using System.Globalization;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public readonly struct GpsFix
{
	public readonly bool IsWaypoint;

	public readonly float Bearing;

	public readonly float Distance;

	public bool BearingValid => FlightTelemetry.Finite(Bearing);

	public string RangeText => Mathf.Floor(Distance).ToString("#,0", CultureInfo.InvariantCulture) + " u";

	internal GpsFix(bool waypoint, float bearing, float distance)
	{
		IsWaypoint = waypoint;
		Bearing = bearing;
		Distance = distance;
	}
}
