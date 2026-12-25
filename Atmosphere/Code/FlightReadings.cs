namespace Aviassembly.Atmosphere;

public struct FlightReadings
{
	public AircraftAttitude Attitude;

	public bool MotionValid;

	public bool AirspeedValid;

	public bool PowerValid;

	public bool FuelValid;

	public bool ClearanceValid;

	public bool TrackValid;

	public float Airspeed;

	public float GroundSpeed;

	public float Altitude;

	public float VerticalSpeed;

	public float Track;

	public float Throttle;

	public float FuelPercent;

	public float Clearance;
}
