using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class QuakeParking : MonoBehaviour
{
	private StoryState witnessed;

	private Rigidbody parked;

	private Airport home;

	private PlaneController pilot;

	private Vector3 position;

	private Quaternion rotation;

	private float lastShaking;

	private void LateUpdate()
	{
		StoryState instance = Singleton<StoryState>.Instance;
		if (!instance || !instance.earthquakeStarted)
		{
			witnessed = null;
			parked = null;
			return;
		}
		if (instance != witnessed)
		{
			witnessed = instance;
			parked = null;
			if (instance.postEarthquake || !OpeningAirfields.CareerOpening)
			{
				return;
			}
			PlaneContainer instance2 = Singleton<PlaneContainer>.Instance;
			AirportManager instance3 = Singleton<AirportManager>.Instance;
			if (!instance2 || !instance2.FlightModeInitialized || !instance3 || !instance2.IsGrounded() || !instance2.TryGetComponent<Rigidbody>(out var component) || component.linearVelocity.sqrMagnitude > 1f)
			{
				return;
			}
			Airport closestAirport = instance3.GetClosestAirport(component.position);
			home = instance3.GetHomeBase();
			if (closestAirport == null || home == null || closestAirport == home || !OpeningAirfields.AtAirport(closestAirport, component.position))
			{
				return;
			}
			parked = component;
			pilot = instance2.GetComponent<PlaneController>();
			position = component.position;
			rotation = component.rotation;
		}
		if (!parked)
		{
			return;
		}
		if (!instance.postEarthquake)
		{
			lastShaking = Time.unscaledTime;
		}
		GameManager instance4 = Singleton<GameManager>.Instance;
		PlaneContainer instance5 = Singleton<PlaneContainer>.Instance;
		if (!instance4 || instance4.Loading || instance4.inMenu || GameManager.gameMode != GameMode.Flying || !instance5 || !instance5.FlightModeInitialized || instance5.gameObject != parked.gameObject || !pilot || pilot.Exploded || Time.unscaledTime - lastShaking > 4f)
		{
			parked = null;
			return;
		}
		Vector3 vector = parked.position - position;
		if (vector.x * vector.x + vector.z * vector.z > 1000000f && OpeningAirfields.AtAirport(home, parked.position))
		{
			parked.transform.SetPositionAndRotation(position, rotation);
			parked.position = position;
			parked.rotation = rotation;
			parked.linearVelocity = Vector3.zero;
			parked.angularVelocity = Vector3.zero;
			parked = null;
		}
		else if (parked.linearVelocity.sqrMagnitude > 1f || !instance5.IsGrounded() || vector.sqrMagnitude > 16f)
		{
			parked = null;
		}
	}
}
