using UnityEngine;

namespace Aviassembly.Atmosphere;

public sealed class LandingContactListener : MonoBehaviour
{
	internal LandingRatings Ratings;

	private void OnCollisionEnter(Collision hit)
	{
		Ratings?.HullContact(hit);
	}

	private void OnCollisionStay(Collision hit)
	{
		Ratings?.HullContact(hit);
	}
}
