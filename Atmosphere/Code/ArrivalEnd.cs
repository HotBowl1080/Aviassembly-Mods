using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class ArrivalEnd
{
	internal readonly Airport Airport;

	internal readonly string Name;

	internal readonly string Runway;

	internal readonly Vector3 Threshold;

	internal readonly Vector3 Forward;

	internal readonly Vector3 Right;

	internal readonly Vector2 Size;

	internal readonly LandingKind Kind;

	internal bool BeginnerRunway;

	internal bool IsRunway => Kind == LandingKind.Runway;

	internal float ArrivalHeight => (Kind == LandingKind.Helipad) ? 37 : 95;

	internal bool Training
	{
		get
		{
			if (IsRunway && (bool)Airport?.data)
			{
				return Airport.data.initialSpawnAirport;
			}
			return false;
		}
	}

	internal ArrivalEnd(Airport airport, string name, Vector3 threshold, Vector3 forward, Vector2 size)
		: this(airport, name, threshold, forward, size, LandingKind.Runway)
	{
	}

	internal ArrivalEnd(Airport airport, string name, Vector3 threshold, Vector3 forward, Vector2 size, LandingKind kind)
	{
		Airport = airport;
		Name = (string.IsNullOrWhiteSpace(name) ? "Airfield" : name);
		Threshold = threshold;
		Forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
		Right = Vector3.Cross(Vector3.up, Forward);
		Size = size;
		int num = Mathf.FloorToInt((HudProjection.Heading(Forward) + 5f) / 10f) % 36;
		Kind = kind;
		Runway = kind switch
		{
			LandingKind.Helipad => "Helipad H1", 
			LandingKind.Runway => "RWY " + ((num == 0) ? 36 : num).ToString("00"), 
			_ => "Visual arrival", 
		};
	}

	internal ArrivalEnd VisualArrival()
	{
		return new ArrivalEnd(Airport, Name, Threshold + Forward * Size.y * 0.5f, Forward, Size, LandingKind.VisualSite);
	}
}
