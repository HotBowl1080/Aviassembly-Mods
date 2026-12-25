using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal static class AirportLandingGeometry
{
	private static readonly Dictionary<string, string> StripMeshes = new Dictionary<string, string>
	{
		{ "LumberCamp", "Cube (1)" },
		{ "FarmAirport", "Cube (1)" },
		{ "UndergroundStorage", "Cube (13)" },
		{ "Mine", "Cube (10)" },
		{ "NuclearPlant", "Cube (3)" },
		{ "ResearchFacility", "Cube (10)" },
		{ "Fishing", "Cube (1)" },
		{ "Glass Factory", "Cube (10)" },
		{ "Outpost", "Cube (10)" },
		{ "Ice Factory", "Cube (10)" },
		{ "SeaPort", "Cube (10)" },
		{ "PlaneCrashSite", "Cube (10)" }
	};

	internal static void Add(Airport airport, GameObject prefab, Vector3 origin, Quaternion rotation, List<ArrivalEnd> arrivals)
	{
		Transform transform = prefab.transform;
		Matrix4x4 matrix4x = Matrix4x4.TRS(origin, rotation, transform.localScale) * transform.worldToLocalMatrix;
		string airportName = airport.airportName;
		if (StripMeshes.TryGetValue(prefab.name, out var value))
		{
			Transform transform2 = transform.Find(value);
			Mesh mesh = ((!transform2) ? null : transform2.GetComponent<MeshFilter>()?.sharedMesh);
			if ((bool)mesh)
			{
				Matrix4x4 matrix4x2 = matrix4x * transform2.localToWorldMatrix;
				Bounds bounds = mesh.bounds;
				Vector3 vector = matrix4x2.MultiplyVector(Vector3.right * bounds.size.x);
				Vector3 vector2 = matrix4x2.MultiplyVector(Vector3.forward * bounds.size.z);
				Vector3 vector3 = ((vector.sqrMagnitude > vector2.sqrMagnitude) ? vector : vector2);
				Vector2 size = new Vector2(Mathf.Min(vector.magnitude, vector2.magnitude), vector3.magnitude);
				if (size.x >= 10f && size.y >= 100f && size.y >= size.x * 4f)
				{
					Vector3 vector4 = matrix4x2.MultiplyPoint3x4(bounds.center + Vector3.up * bounds.extents.y);
					Vector3 normalized = Vector3.ProjectOnPlane(vector3, Vector3.up).normalized;
					Vector3 vector5 = normalized * size.y * 0.5f;
					arrivals.Add(new ArrivalEnd(airport, airportName, vector4 - vector5, normalized, size));
					arrivals.Add(new ArrivalEnd(airport, airportName, vector4 + vector5, -normalized, size));
					return;
				}
			}
		}
		if ((bool)airport.data && airport.data.offshoreAirport)
		{
			Transform transform3 = transform.Find("IcebreakerBoat4/Circle");
			Mesh mesh2 = ((!transform3) ? null : transform3.GetComponent<MeshFilter>()?.sharedMesh);
			if ((bool)mesh2)
			{
				Vector3 vector6 = (matrix4x * transform3.localToWorldMatrix).MultiplyPoint3x4(mesh2.bounds.center);
				Vector3 normalized2 = Vector3.ProjectOnPlane(vector6 - origin, Vector3.up).normalized;
				if (normalized2.sqrMagnitude > 0.5f)
				{
					arrivals.Add(new ArrivalEnd(airport, airportName, vector6, -normalized2, new Vector2(38f, 38f), LandingKind.Helipad));
					return;
				}
			}
		}
		arrivals.Add(new ArrivalEnd(airport, airportName, origin, rotation * Vector3.forward, Vector2.zero, LandingKind.VisualSite));
	}
}
