using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class RunwaySkidContact : MonoBehaviour
{
	private Collider ground;

	private Vector3 localPoint;

	private Vector3 normal;

	private float step = float.NegativeInfinity;

	private void OnCollisionEnter(Collision collision)
	{
		Remember(collision);
	}

	private void OnCollisionStay(Collision collision)
	{
		Remember(collision);
	}

	private void Remember(Collision collision)
	{
		if ((bool)collision.rigidbody)
		{
			return;
		}
		for (int i = 0; i < collision.contactCount; i++)
		{
			ContactPoint contact = collision.GetContact(i);
			if (!(contact.normal.y < 0.65f) && (bool)contact.otherCollider && contact.otherCollider.Raycast(new Ray(contact.point + contact.normal * 0.04f, -contact.normal), out var hitInfo, 0.08f) && SurfaceHandling.TryRunwayContact(hitInfo, out var _))
			{
				localPoint = transform.InverseTransformPoint(contact.point);
				normal = contact.normal;
				ground = contact.otherCollider;
				step = Time.fixedTime;
				break;
			}
		}
	}

	internal bool TryGround(Rigidbody body, out TireSurface lane, out Vector3 up)
	{
		lane = null;
		up = normal;
		if (!ground || Time.fixedTime - step > Time.fixedDeltaTime * 1.5f)
		{
			return false;
		}
		Vector3 vector = body.transform.TransformPoint(localPoint);
		if (ground.Raycast(new Ray(vector + up * 0.04f, -up), out var hitInfo, 0.08f))
		{
			return SurfaceHandling.TryRunwayContact(hitInfo, out lane);
		}
		return false;
	}
}
