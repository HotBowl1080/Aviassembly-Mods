using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class AirportWindsocks
{
	private sealed class Sock
	{
		internal Transform Cone;

		internal Quaternion Rest;

		internal Vector3 TailAxis;

		internal float Height;

		internal bool Aligned;
	}

	private readonly Dictionary<Transform, Sock> socks = new Dictionary<Transform, Sock>();

	private readonly List<Transform> nodes = new List<Transform>();

	private readonly List<Transform> expired = new List<Transform>();

	internal void Track(Transform root)
	{
		root.GetComponentsInChildren(includeInactive: false, nodes);
		foreach (Transform node in nodes)
		{
			if (node.name != "FlagPole")
			{
				continue;
			}
			Transform transform = node.Find("Cylinder");
			if ((bool)transform && (bool)node.Find("Cylinder.001") && !socks.ContainsKey(transform) && transform.TryGetComponent<MeshFilter>(out var component) && (bool)component.sharedMesh)
			{
				Vector3 center = component.sharedMesh.bounds.center;
				center.y = 0f;
				if (!(center.sqrMagnitude < 1E-06f))
				{
					socks.Add(transform, new Sock
					{
						Cone = transform,
						Rest = transform.localRotation,
						TailAxis = center.normalized,
						Height = Mathf.Max(0f, transform.position.y - node.position.y)
					});
				}
			}
		}
	}

	internal void Tick(AtmosphereModel model, float seconds)
	{
		expired.Clear();
		foreach (KeyValuePair<Transform, Sock> sock in socks)
		{
			Sock value = sock.Value;
			Transform cone = value.Cone;
			if (!cone)
			{
				expired.Add(sock.Key);
			}
			else if (cone.gameObject.activeInHierarchy && !model.Calm)
			{
				Vector3 vector = model.WindAt(cone.position, value.Height);
				vector.y = 0f;
				if (!(vector.sqrMagnitude < 0.25f) && FlightTelemetry.Finite(vector))
				{
					Quaternion quaternion = cone.parent.rotation * value.Rest;
					Quaternion quaternion2 = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(quaternion * value.TailAxis, Vector3.up), vector, Vector3.up), Vector3.up) * quaternion;
					cone.rotation = (value.Aligned ? Quaternion.RotateTowards(cone.rotation, quaternion2, 150f * seconds) : quaternion2);
					value.Aligned = true;
				}
			}
		}
		foreach (Transform item in expired)
		{
			socks.Remove(item);
		}
	}

	internal void Clear()
	{
		foreach (Sock value in socks.Values)
		{
			if ((bool)value.Cone && value.Aligned)
			{
				value.Cone.localRotation = value.Rest;
			}
		}
		socks.Clear();
		nodes.Clear();
		expired.Clear();
	}
}
