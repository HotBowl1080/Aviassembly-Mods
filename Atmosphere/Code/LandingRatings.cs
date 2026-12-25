using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class LandingRatings
{
	private struct Sample
	{
		internal Vector3 Position;

		internal Vector3 Velocity;

		internal float Bank;

		internal bool Valid;
	}

	private struct Support
	{
		internal double At;

		internal Vector3 Point;

		internal Vector3 Normal;

		internal bool Water;

		internal Sample Impact;

		internal bool Recent(double time, float seconds)
		{
			if (Impact.Valid)
			{
				return time - At <= (double)seconds * 1.1;
			}
			return false;
		}
	}

	private PlaneContainer owner;

	private PlaneController controller;

	private Rigidbody body;

	private Pontoon[] pontoons;

	private LandingContactListener listener;

	private LandingCycle cycle = new LandingCycle();

	private Sample sample;

	private Support wheel;

	private Support hull;

	private Support firstContact;

	private LandingResult latest;

	private LandingResult awaitingSurvival;

	private double showAfter;

	private float shownUntil;

	private bool CanRate
	{
		get
		{
			if ((bool)owner && owner.gameObject.activeInHierarchy && (bool)body)
			{
				if ((bool)controller)
				{
					return !controller.Exploded;
				}
				return true;
			}
			return false;
		}
	}

	internal LandingResult Visible
	{
		get
		{
			if (!CanRate || !(Time.unscaledTime < shownUntil))
			{
				return null;
			}
			return latest;
		}
	}

	private void Attach(PlaneContainer plane)
	{
		if ((bool)listener)
		{
			listener.Ratings = null;
			Object.Destroy(listener);
		}
		owner = plane;
		controller = (plane ? plane.GetComponent<PlaneController>() : null);
		body = (plane ? plane.GetComponent<Rigidbody>() : null);
		cycle = new LandingCycle();
		sample = default;
		wheel = (hull = (firstContact = default));
		latest = (awaitingSurvival = null);
		shownUntil = 0f;
		listener = null;
		pontoons = (body ? plane.GetComponentsInChildren<Pontoon>() : null);
		if ((bool)body)
		{
			listener = body.gameObject.AddComponent<LandingContactListener>();
			listener.Ratings = this;
		}
	}

	internal void Reset()
	{
		if ((object)owner != null)
		{
			Attach(null);
		}
	}

	private Sample ReadBody()
	{
		Vector3 linearVelocity = body.linearVelocity;
		Vector3 position = body.position;
		AircraftAttitude aircraftAttitude = FlightTelemetry.Orientation(owner.Forward, owner.transform.up);
		return new Sample
		{
			Position = position,
			Velocity = linearVelocity,
			Bank = (aircraftAttitude.BankValid ? aircraftAttitude.Bank : float.NaN),
			Valid = (FlightTelemetry.Finite(linearVelocity) && FlightTelemetry.Finite(position))
		};
	}

	internal void WheelContact(Rigidbody source, RaycastHit hit)
	{
		if ((bool)body && !(source != body) && (bool)hit.collider && !hit.collider.isTrigger && !(hit.rigidbody == body) && !(hit.normal.y < 0.45f))
		{
			double fixedTimeAsDouble = Time.fixedTimeAsDouble;
			if (wheel.At != fixedTimeAsDouble || !wheel.Impact.Valid)
			{
				wheel = new Support
				{
					At = fixedTimeAsDouble,
					Point = hit.point,
					Normal = hit.normal,
					Impact = ReadBody()
				};
			}
		}
	}

	internal void HullContact(Collision hit)
	{
		if (!body || hit.rigidbody == body || !sample.Valid)
		{
			return;
		}
		for (int i = 0; i < hit.contactCount; i++)
		{
			ContactPoint contact = hit.GetContact(i);
			if (!(contact.normal.y < 0.45f))
			{
				hull = new Support
				{
					At = Time.fixedTimeAsDouble,
					Point = contact.point,
					Normal = contact.normal,
					Impact = sample
				};
				break;
			}
		}
	}

	private bool Floating()
	{
		Pontoon[] array = pontoons;
		foreach (Pontoon pontoon in array)
		{
			if ((bool)pontoon && pontoon.IsInWater && pontoon.transform.IsChildOf(owner.transform))
			{
				return true;
			}
		}
		return false;
	}

	internal void Tick(PlaneContainer plane)
	{
		if (owner != plane || (!body && (bool)plane))
		{
			Attach(plane);
		}
		if (!CanRate)
		{
			latest = (awaitingSurvival = null);
			return;
		}
		Sample sample = ReadBody();
		if (!sample.Valid)
		{
			return;
		}
		float fixedDeltaTime = Time.fixedDeltaTime;
		double fixedTimeAsDouble = Time.fixedTimeAsDouble;
		Support support;
		if (wheel.Recent(fixedTimeAsDouble, fixedDeltaTime))
		{
			support = wheel;
		}
		else if (hull.Recent(fixedTimeAsDouble, fixedDeltaTime))
		{
			support = hull;
		}
		else
		{
			support = ((!Floating()) ? default(Support) : new Support
			{
				Water = true,
				Normal = Vector3.up,
				Impact = (this.sample.Valid ? this.sample : sample)
			});
		}
		switch (cycle.Advance(support.Impact.Valid || body.IsSleeping(), sample.Position.y, fixedDeltaTime))
		{
		case LandingStep.Capture:
			firstContact = support;
			break;
		case LandingStep.Confirm:
			if (firstContact.Impact.Valid)
			{
				awaitingSurvival = Rate(firstContact);
				showAfter = fixedTimeAsDouble + (awaitingSurvival.IsRyanAir ? 0.75 : 0.0);
			}
			break;
		}
		if (awaitingSurvival != null && fixedTimeAsDouble >= showAfter)
		{
			latest = awaitingSurvival;
			awaitingSurvival = null;
			shownUntil = Time.unscaledTime + 7f;
		}
		this.sample = sample;
	}

	private static LandingResult Rate(Support contact)
	{
		Sample impact = contact.Impact;
		LandingResult landingResult = new LandingResult
		{
			Impact = Mathf.Max(0f, 0f - Vector3.Dot(impact.Velocity, contact.Normal)),
			Bank = Mathf.Abs(impact.Bank),
			TrackError = float.NaN,
			Offset = float.NaN,
			Water = contact.Water
		};
		if (!landingResult.Water)
		{
			landingResult.Runway = LandingResult.IdentifyRunway(ApproachZones.Runways, contact.Point, impact.Position, impact.Velocity, out landingResult.TrackError, out landingResult.Offset);
		}
		float offsetRatio = ((landingResult.Runway != null) ? (landingResult.Offset / (landingResult.Runway.Size.x * 0.5f)) : float.NaN);
		landingResult.Score = LandingResult.Calculate(landingResult.Impact, landingResult.Bank, landingResult.TrackError, offsetRatio);
		return landingResult;
	}
}
