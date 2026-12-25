using System;
using UnityEngine;

namespace Aviassembly.Atmosphere;

public sealed class FlightAdvisories
{
	private PlaneContainer owner;

	private Wing[] wings = Array.Empty<Wing>();

	private Renderer[] renderers = Array.Empty<Renderer>();

	private double nextUpdate;

	private double nextParts;

	private string pendingTitle = "";

	private double pendingSince;

	public string Title { get; private set; } = "";

	public string Detail { get; private set; } = "";

	public bool Urgent { get; private set; }

	public TerrainPrediction Terrain { get; private set; }

	public WingWarningSample WingWarnings { get; private set; }

	private static float? Height(Vector3 point)
	{
		if (!TerrainField.TryHeight(point, out var height))
		{
			return null;
		}
		return height;
	}

	public static TerrainPrediction PredictTerrain(Vector3 position, Vector3 velocity, float bottomOffset, bool grounded, Func<Vector3, float?> height)
	{
		if (height == null || !FlightTelemetry.Finite(position) || !FlightTelemetry.Finite(velocity) || !FlightTelemetry.Finite(bottomOffset) || bottomOffset < 0f)
		{
			return default;
		}
		float? num = height(position);
		if (!num.HasValue || !FlightTelemetry.Finite(num.Value))
		{
			return default;
		}
		float num2 = Mathf.Max(-4f, num.Value);
		float num3 = position.y - bottomOffset - num2;
		if (!FlightTelemetry.Finite(num3) || !FlightTelemetry.Finite(velocity.sqrMagnitude))
		{
			return default;
		}
		TerrainPrediction result = new TerrainPrediction
		{
			Available = true,
			Clearance = num3,
			Seconds = float.PositiveInfinity
		};
		if (grounded)
		{
			return result;
		}
		int num4 = Mathf.Clamp(Mathf.CeilToInt(velocity.magnitude * 6f / 20f), 24, 128);
		float num5 = num2;
		float num6 = num2;
		for (int i = 1; i <= num4; i++)
		{
			float num7 = 6f * (float)i / (float)num4;
			Vector3 vector = position + velocity * num7;
			if (!FlightTelemetry.Finite(vector))
			{
				result.Available = false;
				continue;
			}
			float? num8 = height(vector);
			if (!num8.HasValue || !FlightTelemetry.Finite(num8.Value))
			{
				result.Available = false;
				continue;
			}
			float num9 = Mathf.Max(-4f, num8.Value);
			num5 = Mathf.Min(num5, num9);
			num6 = Mathf.Max(num6, num9);
			float num10 = vector.y - bottomOffset - num9;
			if (!FlightTelemetry.Finite(num10))
			{
				result.Available = false;
			}
			else if (!result.Threat && num10 < 5f && num10 < num3 - 0.1f)
			{
				result.Threat = true;
				result.Seconds = num7;
			}
		}
		float magnitude = new Vector2(velocity.x, velocity.z).magnitude;
		if (result.Threat && result.Available && velocity.y < 0f && velocity.y >= -3f && magnitude >= 4f && num6 - num5 <= 0.5f)
		{
			result.Threat = false;
			result.LandingSuppressed = true;
			result.Seconds = float.PositiveInfinity;
		}
		return result;
	}

	public static int AngleRisk(float angle, float airspeed, bool grounded, bool rotorOrBalloon)
	{
		if (grounded | rotorOrBalloon)
		{
			return 0;
		}
		if (!FlightTelemetry.Finite(angle) || !FlightTelemetry.Finite(airspeed) || airspeed < 0f)
		{
			return 0;
		}
		if (airspeed < 4f)
		{
			return 1;
		}
		float num = Mathf.Abs(Mathf.DeltaAngle(0f, angle));
		if (!(num > 45f))
		{
			if (!(num >= 35f))
			{
				return 0;
			}
			return 2;
		}
		return 3;
	}

	public static WingWarningSample SampleWings(Wing[] sources, Vector3 craftUp, float airspeed, bool grounded, bool rotorOrBalloon)
	{
		WingWarningSample result = default;
		if (sources == null || !FlightTelemetry.Finite(craftUp) || craftUp.sqrMagnitude < 0.5f || !FlightTelemetry.Finite(airspeed) || airspeed < 0f)
		{
			return result;
		}
		float num = 0f;
		float num2 = 0f;
		float num3 = 0f;
		float num4 = 0f;
		float num5 = 0f;
		bool flag = false;
		foreach (Wing wing in sources)
		{
			if (!wing || !wing.gameObject.activeInHierarchy)
			{
				continue;
			}
			float wingArea = wing.GetWingArea();
			float liftForce = wing.liftForce;
			if (!FlightTelemetry.Finite(wingArea) || !FlightTelemetry.Finite(liftForce))
			{
				flag = true;
				continue;
			}
			float num6 = Mathf.Max(0f, wingArea) * Mathf.Abs(liftForce);
			if (!FlightTelemetry.Finite(num6))
			{
				flag = true;
			}
			else
			{
				if (num6 <= 1E-06f)
				{
					continue;
				}
				if (!wing.orientation || !FlightTelemetry.Finite(wing.orientation.up))
				{
					flag = true;
				}
				else
				{
					if (Mathf.Abs(Vector3.Dot(wing.orientation.up, craftUp.normalized)) <= 0.65f)
					{
						continue;
					}
					num += num6;
					if (!wing.rb || !FlightTelemetry.Finite(wing.currentAngleOfAttack))
					{
						flag = true;
						continue;
					}
					Vector3 v = WindPhysics.PointVelocity(wing.rb, wing.orientation.position);
					if (!FlightTelemetry.Finite(v))
					{
						flag = true;
						continue;
					}
					float num7 = num6 * v.sqrMagnitude;
					if (!FlightTelemetry.Finite(num7))
					{
						flag = true;
						continue;
					}
					num2 += num6;
					num3 += num7;
					float num8 = Mathf.Abs(Mathf.DeltaAngle(0f, wing.currentAngleOfAttack));
					if (num8 >= 35f)
					{
						num4 += num7;
					}
					if (num8 > 45f)
					{
						num5 += num7;
					}
				}
			}
		}
		if (!FlightTelemetry.Finite(num) || !FlightTelemetry.Finite(num2) || !FlightTelemetry.Finite(num3) || !FlightTelemetry.Finite(num4) || !FlightTelemetry.Finite(num5))
		{
			return result;
		}
		result.Available = num > 1E-06f && !flag;
		if (num <= 1E-06f)
		{
			return result;
		}
		if (num3 > 1E-06f)
		{
			result.HighAngleFraction = num4 / num3;
			result.PastPeakFraction = num5 / num3;
		}
		if (grounded | rotorOrBalloon)
		{
			return result;
		}
		float num9 = ((num2 > 1E-06f) ? ((float)Math.Sqrt((double)num3 / (double)num2)) : float.NaN);
		if (num9 >= 4f && result.PastPeakFraction >= 0.2f)
		{
			result.Risk = 3;
		}
		else if (num9 >= 4f && result.HighAngleFraction >= 0.2f)
		{
			result.Risk = 2;
		}
		else if (airspeed < 4f || (result.Available && num9 < 4f))
		{
			result.Risk = 1;
		}
		return result;
	}

	public static float SolidBottom(Vector3 origin, Renderer[] geometry)
	{
		float num = origin.y - 0.5f;
		foreach (Renderer renderer in geometry)
		{
			if (renderer != null && renderer.enabled && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
			{
				num = Mathf.Min(num, renderer.bounds.min.y);
			}
		}
		return num;
	}

	public void Tick(PlaneContainer plane, AtmosphereModel model)
	{
		if (plane == null)
		{
			Reset();
			return;
		}
		if (owner != plane)
		{
			Reset();
			owner = plane;
		}
		if (!(model.Clock < nextUpdate))
		{
			nextUpdate = model.Clock + 0.25;
			if (model.Clock >= nextParts)
			{
				wings = plane.GetComponentsInChildren<Wing>();
				renderers = plane.GetComponentsInChildren<Renderer>();
				nextParts = model.Clock + 1.0;
			}
			float num = SolidBottom(plane.transform.position, renderers);
			float num2 = plane.transform.position.y - num;
			bool grounded = plane.IsInWater() || (TerrainField.TryHeight(plane.transform.position, out var height) && num <= Mathf.Max(-4f, height) + 1f) || Physics.Raycast(plane.transform.position, Vector3.down, num2 + 1f, plane.groundedCheckLayerMask, QueryTriggerInteraction.Ignore);
			Terrain = PredictTerrain(plane.transform.position, plane.GetVelocity(), plane.transform.position.y - num, grounded, Height);
			AircraftAttitude aircraftAttitude = FlightTelemetry.Orientation(plane.Forward, plane.transform.up);
			WingWarnings = (aircraftAttitude.Valid ? SampleWings(wings, aircraftAttitude.Up, (plane.GetVelocity() - model.WindAt(plane.transform.position, TerrainField.Clearance(plane.transform.position))).magnitude, grounded, plane.helicopter > 0.5f || plane.hasBalloons) : default(WingWarningSample));
			PresentHazards(Terrain.Threat, WingWarnings.Risk, model.Clock, grounded);
		}
	}

	private void PresentHazards(bool terrain, int wingRisk, double clock, bool grounded)
	{
		if (terrain && wingRisk >= 2)
		{
			Present("Terrain + wing AoA", "Avoid terrain; align with airflow", urgent: true, clock, grounded);
		}
		else if (terrain)
		{
			Present("Terrain ahead", "Avoid closing terrain", urgent: true, clock, grounded);
		}
		else if (wingRisk >= 2)
		{
			Present((wingRisk == 3) ? "Past lift peak" : "High wing AoA", "Align wings with airflow", wingRisk == 3, clock, grounded);
		}
		else if (wingRisk == 1)
		{
			Present("Low airflow", "Check airspeed and lift", urgent: false, clock, grounded);
		}
		else
		{
			Present("", "", urgent: false, clock, grounded);
		}
	}

	private static int Priority(string title)
	{
		return title switch
		{
			"High wing AoA" => 2, 
			"Past lift peak" => 3, 
			"Terrain ahead" => 4, 
			"Terrain + wing AoA" => 5, 
			_ => (title == "Low airflow") ? 1 : 0, 
		};
	}

	private void Present(string title, string detail, bool urgent, double clock, bool grounded)
	{
		if (grounded)
		{
			string title2 = (Detail = (pendingTitle = ""));
			Title = title2;
			Urgent = false;
		}
		else if (title == Title)
		{
			Detail = detail;
			Urgent = urgent;
			pendingTitle = title;
			pendingSince = clock;
		}
		else if (Priority(title) > Priority(Title))
		{
			Title = title;
			Detail = detail;
			Urgent = urgent;
			pendingTitle = title;
			pendingSince = clock;
		}
		else if (pendingTitle != title)
		{
			pendingTitle = title;
			pendingSince = clock;
		}
		else if (!(clock - pendingSince < 0.75))
		{
			Title = title;
			Detail = detail;
			Urgent = urgent;
		}
	}

	public void Reset()
	{
		owner = null;
		wings = Array.Empty<Wing>();
		renderers = Array.Empty<Renderer>();
		nextUpdate = (nextParts = (pendingSince = 0.0));
		string title = (Detail = (pendingTitle = ""));
		Title = title;
		Urgent = false;
		Terrain = default;
		WingWarnings = default;
	}
}
