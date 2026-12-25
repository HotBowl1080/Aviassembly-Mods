using UnityEngine;

namespace Aviassembly.Atmosphere;

public struct AircraftAttitude
{
	public bool Valid;

	public bool BankValid;

	public bool HeadingValid;

	public float Pitch;

	public float Bank;

	public float Heading;

	public Vector3 Forward;

	public Vector3 Right;

	public Vector3 Up;
}
