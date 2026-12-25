using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class StraightWingFlapMotion
{
	private readonly Vector3[] restPositions;

	private readonly Vector3[] restNormals;

	private readonly int[] moving;

	private readonly Vector3 hinge;

	private readonly Vector3 axis;

	private readonly Vector3 aft;

	private readonly float lastSettingAft;

	private readonly float lastSettingDown;

	internal readonly Vector3[] positions;

	internal readonly Vector3[] normals;

	internal StraightWingFlapMotion(Vector3[] vertices, Vector3[] vertexNormals, int[] flapVertexIds, Vector3 hingeRoot, Vector3 hingeTip, Vector3 aftDirection, float finalAftTravel = 0.0254f, float finalDownTravel = 0.0127f)
	{
		if (vertices == null || vertexNormals == null || vertices.Length != vertexNormals.Length || flapVertexIds == null || flapVertexIds.Length < 3)
		{
			throw new ArgumentException("Missing Straight Wing flap mesh data");
		}
		if ((hingeTip - hingeRoot).sqrMagnitude < 1E-10f)
		{
			throw new ArgumentException("Straight Wing flap hinge has no length");
		}
		hinge = hingeRoot;
		axis = (hingeTip - hingeRoot).normalized;
		aft = Vector3.ProjectOnPlane(aftDirection, axis).normalized;
		if (aft.sqrMagnitude < 0.9f || finalAftTravel < 0f || finalDownTravel < 0f)
		{
			throw new ArgumentException("Invalid Straight Wing flap motion");
		}
		HashSet<int> hashSet = new HashSet<int>();
		foreach (int num in flapVertexIds)
		{
			if (num < 0 || num >= vertices.Length)
			{
				throw new ArgumentOutOfRangeException("flapVertexIds");
			}
			hashSet.Add(num);
		}
		moving = new int[hashSet.Count];
		hashSet.CopyTo(moving);
		restPositions = (Vector3[])vertices.Clone();
		restNormals = (Vector3[])vertexNormals.Clone();
		positions = (Vector3[])vertices.Clone();
		normals = (Vector3[])vertexNormals.Clone();
		lastSettingAft = finalAftTravel;
		lastSettingDown = finalDownTravel;
	}

	internal void Pose(float selectorDegrees, Vector3 localDown)
	{
		float num = Mathf.Clamp(selectorDegrees, 0f, 30f);
		Vector3 normalized = Vector3.ProjectOnPlane(localDown, axis).normalized;
		if (normalized.sqrMagnitude < 0.9f)
		{
			throw new ArgumentException("Down is parallel to the flap hinge");
		}
		float num2 = ((Vector3.Dot(Vector3.Cross(aft, normalized), axis) >= 0f) ? 1f : (-1f));
		double num3 = (double)(num2 * num) * Math.PI / 180.0;
		float num4 = (float)Math.Cos(num3);
		float num5 = (float)Math.Sin(num3);
		float num6 = Mathf.Clamp01((num - 20f) / 10f);
		num6 = num6 * num6 * (3f - 2f * num6);
		Vector3 vector = (aft * lastSettingAft + normalized * lastSettingDown) * num6;
		int[] array = moving;
		foreach (int num7 in array)
		{
			Vector3 vector2 = restPositions[num7] - hinge;
			Vector3 vector3 = restNormals[num7];
			positions[num7] = hinge + vector2 * num4 + Vector3.Cross(axis, vector2) * num5 + axis * Vector3.Dot(axis, vector2) * (1f - num4) + vector;
			normals[num7] = (vector3 * num4 + Vector3.Cross(axis, vector3) * num5 + axis * Vector3.Dot(axis, vector3) * (1f - num4)).normalized;
		}
	}
}
