using System;
using HarmonyLib;
using UnityEngine;

internal sealed class NativeSurfaceFlaps
{
	private readonly Wing wing;

	private readonly WingVisual visual;

	private readonly Transform surface;

	private readonly Vector3 edgePoint;

	private Quaternion nativePose;

	private Quaternion appliedPose;

	private Vector3 baseEuler;

	private float steering;

	private bool ownsPose;

	internal NativeSurfaceFlaps(Wing wing, WingVisual visual)
	{
		this.wing = wing;
		this.visual = visual;
		surface = visual.controlSurface;
		nativePose = surface.localRotation;
		baseEuler = surface.localEulerAngles;
		steering = (float)AccessTools.Field(typeof(WingVisual), "angle").GetValue(visual);
		float num = 0f;
		Vector3 vector = Vector3.zero;
		PlaneContainer componentInParent = wing.GetComponentInParent<PlaneContainer>();
		Vector3 rhs = (componentInParent ? LiftNormal(wing, componentInParent) : wing.orientation.up);
		Quaternion quaternion = Quaternion.Euler(baseEuler.x, baseEuler.y, 0f);
		Quaternion quaternion2 = Quaternion.Euler(baseEuler.x, baseEuler.y, 1f);
		MeshFilter[] componentsInChildren = surface.GetComponentsInChildren<MeshFilter>(includeInactive: true);
		foreach (MeshFilter meshFilter in componentsInChildren)
		{
			Mesh sharedMesh = meshFilter.sharedMesh;
			if (!sharedMesh || !sharedMesh.isReadable)
			{
				continue;
			}
			Matrix4x4 matrix4x = surface.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
			Vector3[] vertices = sharedMesh.vertices;
			foreach (Vector3 point in vertices)
			{
				Vector3 vector2 = matrix4x.MultiplyPoint3x4(point);
				Vector3 vector3 = Vector3.Scale(surface.localScale, vector2);
				Vector3 vector4 = quaternion2 * vector3 - quaternion * vector3;
				if ((bool)surface.parent)
				{
					vector4 = surface.parent.TransformVector(vector4);
				}
				float num2 = Mathf.Abs(Vector3.Dot(vector4, rhs));
				if (num2 > num)
				{
					num = num2;
					vector = vector2;
				}
			}
		}
		if (num < 1E-08f)
		{
			throw new ArgumentException("Native control surface has no readable moving edge");
		}
		edgePoint = vector;
	}

	internal static Vector3 LiftNormal(Wing wing, PlaneContainer plane)
	{
		Vector3 normalized = wing.orientation.up.normalized;
		float f = Vector3.Dot(normalized, plane.transform.up);
		return (Mathf.Abs(f) > 0.1f) ? (normalized * Mathf.Sign(f)) : normalized;
	}

	private Vector3 WorldPoint(Quaternion rotation)
	{
		Vector3 vector = surface.localPosition + rotation * Vector3.Scale(surface.localScale, edgePoint);
		return surface.parent ? surface.parent.TransformPoint(vector) : vector;
	}

	internal float DeflectionSign(PlaneContainer plane)
	{
		Quaternion rotation = Quaternion.Euler(baseEuler.x, baseEuler.y, 0f);
		Quaternion rotation2 = Quaternion.Euler(baseEuler.x, baseEuler.y, 1f);
		float num = Vector3.Dot(WorldPoint(rotation2) - WorldPoint(rotation), LiftNormal(wing, plane));
		if (Mathf.Abs(num) < 1E-08f)
		{
			throw new InvalidOperationException("Native hinge cannot deflect toward the wing underside");
		}
		return (num < 0f) ? 1 : (-1);
	}

	internal void NativeUpdated(Vector3 euler, float angle, FlapMarker marker, PlaneContainer plane)
	{
		nativePose = surface.localRotation;
		ownsPose = false;
		baseEuler = euler;
		steering = angle;
		Apply(marker.CanOperate(plane) ? marker.CurrentAngle : 0f, plane);
	}

	internal void Apply(float angle, PlaneContainer plane)
	{
		if ((bool)surface)
		{
			if (angle <= 0f || !plane)
			{
				Restore();
				return;
			}
			appliedPose = Quaternion.Euler(baseEuler.x, baseEuler.y, steering + DeflectionSign(plane) * angle);
			surface.localRotation = appliedPose;
			ownsPose = true;
		}
	}

	internal void Restore()
	{
		if ((bool)surface && ownsPose && Quaternion.Angle(surface.localRotation, appliedPose) < 0.01f)
		{
			surface.localRotation = nativePose;
		}
		ownsPose = false;
	}

	internal float EdgeDisplacement(PlaneContainer plane)
	{
		return Vector3.Dot(WorldPoint(surface.localRotation) - WorldPoint(nativePose), LiftNormal(wing, plane));
	}

	internal void ApplyForces(PlaneContainer plane, float angle)
	{
		if (!(angle <= 0f))
		{
			Vector3 position = wing.orientation.position;
			Vector3 pointVelocity = wing.rb.GetPointVelocity(position);
			if (!(pointVelocity.sqrMagnitude < 0.01f))
			{
				Vector3 normalized = pointVelocity.normalized;
				float num = pointVelocity.sqrMagnitude * wing.GetWingArea() * wing.liftForce * plane.GravityMultiplier * plane.liftMultiplier * (angle / 30f);
				Vector3 vector = Vector3.ProjectOnPlane(LiftNormal(wing, plane), normalized).normalized * (0.25f * num);
				Vector3 vector2 = -normalized * (0.18f * num);
				wing.rb.AddForceAtPosition(vector + vector2, position);
			}
		}
	}
}
