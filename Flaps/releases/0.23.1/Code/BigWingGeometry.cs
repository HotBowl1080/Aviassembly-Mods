using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class BigWingGeometry
{
	internal struct Vertex
	{
		internal Vector3 p;

		internal Vector3 n;

		internal Vector2 uv;

		internal Vertex(Vector3 position, Vector3 normal, Vector2 texture)
		{
			p = position;
			n = normal;
			uv = texture;
		}

		internal static Vertex Blend(Vertex a, Vertex b, float t)
		{
			return new Vertex(Vector3.Lerp(a.p, b.p, t), Vector3.Lerp(a.n, b.n, t).normalized, Vector2.Lerp(a.uv, b.uv, t));
		}
	}

	private sealed class BridgeVertex
	{
		internal int id;

		internal Vector3 inner;

		internal Vector3 outer;

		internal float across;
	}

	internal readonly List<Vertex> vertices = new List<Vertex>();

	internal readonly List<int>[] triangles = new List<int>[2]
	{
		new List<int>(),
		new List<int>()
	};

	private readonly List<int>[] moving = new List<int>[10];

	internal readonly Vector3[] origin = new Vector3[2];

	internal readonly Vector3[] axis = new Vector3[2];

	private Quaternion pitch;

	private Quaternion vanePitch;

	private Vector3 travel;

	private readonly Vector3[] pin = new Vector3[3];

	private readonly Vector3[] socket = new Vector3[3];

	private readonly List<Vector3>[] rings = new List<Vector3>[3]
	{
		new List<Vector3>(),
		new List<Vector3>(),
		new List<Vector3>()
	};

	private readonly List<BridgeVertex> flapBridge = new List<BridgeVertex>();

	private readonly List<BridgeVertex> vaneBridge = new List<BridgeVertex>();

	private readonly Vector3[][] vaneCoverEnds = new Vector3[2][];

	private readonly Vector2 edgeUV;

	private static readonly int[,] ends = new int[4, 4]
	{
		{ 122, 125, 127, 129 },
		{ 124, 123, 126, 128 },
		{ 136, 134, 130, 131 },
		{ 137, 135, 133, 132 }
	};

	private static readonly Vector3 aft = Vector3.left;

	private const float VaneChord = 0.14f;

	private const float VaneForward = 0.205f;

	private static readonly Vector3 vanePinOffset = Vector3.left * 0.014f + Vector3.down * 0.08f;

	internal readonly Vector3[] positions;

	internal readonly Vector3[] normals;

	private readonly WingDevices devices;

	internal void DeviceFace(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
	{
		Face(a, b, c, outward, -1);
	}

	internal HashSet<int> MovingVertexIds()
	{
		HashSet<int> hashSet = new HashSet<int>();
		List<int>[] array = moving;
		foreach (List<int> list in array)
		{
			foreach (int item in list)
			{
				hashSet.Add(item);
			}
		}
		foreach (BridgeVertex item2 in flapBridge)
		{
			hashSet.Add(item2.id);
		}
		foreach (BridgeVertex item3 in vaneBridge)
		{
			hashSet.Add(item3.id);
		}
		return hashSet;
	}

	private int Add(Vertex v, int group)
	{
		int count = vertices.Count;
		vertices.Add(v);
		if (group >= 0)
		{
			moving[group].Add(count);
		}
		return count;
	}

	internal BigWingGeometry(Vector3[] p, Vector3[] n, Vector2[] uv, int[] skin, int[] edge)
	{
		if (p.Length != 586 || n.Length != 586 || uv.Length != 586 || skin.Length != 324 || edge.Length != 1098 || (p[122] - new Vector3(-0.410793f, 0.122444f, 0.125264f)).sqrMagnitude > 1E-07f || (p[137] - new Vector3(-0.549265f, 0.170759f, -0.327072f)).sqrMagnitude > 1E-07f)
		{
			throw new ArgumentException("Unrecognized Big Wing geometry");
		}
		edgeUV = uv[122];
		for (int i = 0; i < moving.Length; i++)
		{
			moving[i] = new List<int>();
		}
		for (int j = 0; j < 2; j++)
		{
			origin[j] = p[ends[j * 2, 0]];
			axis[j] = (p[ends[j * 2 + 1, 0]] - origin[j]).normalized;
		}
		for (int k = 0; k < p.Length; k++)
		{
			Add(new Vertex(p[k], n[k], uv[k]), (k >= 122 && k < 138) ? ((k - 122) / 8) : (-1));
		}
		triangles[0].AddRange(skin);
		for (int l = 0; l < edge.Length; l += 3)
		{
			int num = edge[l];
			int num2 = edge[l + 1];
			int num3 = edge[l + 2];
			if (num < 138 || num > 521)
			{
				triangles[1].Add(num);
				triangles[1].Add(num2);
				triangles[1].Add(num3);
				continue;
			}
			float z = p[num].z;
			int num4 = ((!(z > 0f)) ? ((z > -1f) ? 1 : 2) : 0);
			float num5 = num4 switch
			{
				1 => -0.47f, 
				0 => 0.79f, 
				_ => -1.54f, 
			};
			int num6 = ((num4 != 0) ? 1 : 0);
			float cut = origin[num6].x + (num5 - origin[num6].z) * axis[num6].x / axis[num6].z;
			Vertex[] face = new Vertex[3]
			{
				vertices[num],
				vertices[num2],
				vertices[num3]
			};
			Clip(face, cut, rear: false, num4, -1);
			Clip(face, cut, rear: true, num4, 5 + num4);
		}
		for (int m = 0; m < 2; m++)
		{
			ClosePocket(p, m, fixedWall: true);
			ClosePocket(p, m, fixedWall: false);
			BuildVane(p, m);
		}
		for (int num7 = 0; num7 < 3; num7++)
		{
			FinishTrack(num7);
		}
		BuildFlapBridge(p);
		devices = new WingDevices(this, p, skin);
		positions = new Vector3[vertices.Count];
		normals = new Vector3[vertices.Count];
		for (int num8 = 0; num8 < vertices.Count; num8++)
		{
			positions[num8] = vertices[num8].p;
			normals[num8] = vertices[num8].n;
		}
	}

	private void BuildFlapBridge(Vector3[] p)
	{
		Vector3[] end = new Vector3[4]
		{
			p[137],
			p[135],
			p[133],
			p[132]
		};
		Vector3[] end2 = new Vector3[4]
		{
			p[122],
			p[125],
			p[127],
			p[129]
		};
		BuildBridge(RoundedFlapEnd(end, 1), RoundedFlapEnd(end2, 0), flapBridge);
		BuildBridge(vaneCoverEnds[1], vaneCoverEnds[0], vaneBridge);
	}

	private Vector3[] RoundedFlapEnd(Vector3[] end, int flap)
	{
		List<Vector3> list = new List<Vector3>(end);
		Vector3 normalized = Vector3.ProjectOnPlane(-aft, axis[flap]).normalized;
		for (int num = 5; num >= 1; num--)
		{
			float num2 = MathF.PI * (float)num / 6f;
			list.Add(Vector3.Lerp(end[0], end[3], 0.5f - 0.5f * (float)Math.Cos(num2)) + normalized * (0.05f * (float)Math.Sin(num2)));
		}
		return list.ToArray();
	}

	private void BuildBridge(Vector3[] inner, Vector3[] outer, List<BridgeVertex> bridge)
	{
		for (int i = 0; i < 8; i++)
		{
			for (int j = 0; j < inner.Length; j++)
			{
				int num = (j + 1) % inner.Length;
				float num2 = (float)i / 8f;
				float num3 = (float)(i + 1) / 8f;
				BridgeFace(inner, outer, j, num2, num, num3, j, num3, bridge);
				BridgeFace(inner, outer, j, num2, num, num2, num, num3, bridge);
			}
		}
	}

	private void BridgeFace(Vector3[] inner, Vector3[] outer, int sideA, float spanA, int sideB, float spanB, int sideC, float spanC, List<BridgeVertex> bridge)
	{
		Vector3 vector = BridgeRest(inner[sideA], outer[sideA], spanA);
		Vector3 vector2 = BridgeRest(inner[sideB], outer[sideB], spanB);
		Vector3 vector3 = BridgeRest(inner[sideC], outer[sideC], spanC);
		Vector3 normalized = Vector3.Cross(vector2 - vector, vector3 - vector).normalized;
		Vector2[] array = new Vector2[3]
		{
			new Vector2(sideA, spanA),
			new Vector2(sideB, spanB),
			new Vector2(sideC, spanC)
		};
		for (int i = 0; i < array.Length; i++)
		{
			Vector2 vector4 = array[i];
			int num = (int)vector4.x;
			int num2 = Add(new Vertex(BridgeRest(inner[num], outer[num], vector4.y), normalized, edgeUV), -1);
			triangles[1].Add(num2);
			bridge.Add(new BridgeVertex
			{
				id = num2,
				inner = inner[num],
				outer = outer[num],
				across = vector4.y
			});
		}
	}

	private static Vector3 BridgeRest(Vector3 inner, Vector3 outer, float across)
	{
		return Vector3.Lerp(inner, outer, across);
	}

	private void Clip(Vertex[] face, float cut, bool rear, int track, int group)
	{
		List<Vertex> list = new List<Vertex>(4);
		for (int i = 0; i < 3; i++)
		{
			Vertex vertex = face[i];
			Vertex b = face[(i + 1) % 3];
			bool flag = (rear ? (vertex.p.x < cut) : (vertex.p.x >= cut));
			bool flag2 = (rear ? (b.p.x < cut) : (b.p.x >= cut));
			if (flag)
			{
				list.Add(vertex);
			}
			if (flag != flag2)
			{
				Vertex cross = Vertex.Blend(vertex, b, (cut - vertex.p.x) / (b.p.x - vertex.p.x));
				list.Add(cross);
				if (rear && !rings[track].Exists((Vector3 q) => (q - cross.p).sqrMagnitude < 1E-10f))
				{
					rings[track].Add(cross.p);
				}
			}
		}
		if (list.Count >= 3)
		{
			int item = Add(list[0], group);
			int item2 = Add(list[1], group);
			for (int num = 2; num < list.Count; num++)
			{
				int num2 = Add(list[num], group);
				triangles[1].Add(item);
				triangles[1].Add(item2);
				triangles[1].Add(num2);
				item2 = num2;
			}
		}
	}

	private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int group)
	{
		Vector3 vector = Vector3.Cross(b - a, c - a);
		if (!(vector.sqrMagnitude < 1E-14f))
		{
			if (Vector3.Dot(vector, outward) < 0f)
			{
				Vector3 vector2 = b;
				b = c;
				c = vector2;
				vector = -vector;
			}
			vector = vector.normalized;
			triangles[1].Add(Add(new Vertex(a, vector, edgeUV), group));
			triangles[1].Add(Add(new Vertex(b, vector, edgeUV), group));
			triangles[1].Add(Add(new Vertex(c, vector, edgeUV), group));
		}
	}

	private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int group)
	{
		Face(a, b, c, outward, group);
		Face(a, c, d, outward, group);
	}

	private void ClosePocket(Vector3[] p, int flap, bool fixedWall)
	{
		int num = (fixedWall ? (-1) : flap);
		Vector3[,] array = new Vector3[2, 7];
		for (int i = 0; i < 2; i++)
		{
			int num2 = 2 * flap + i;
			Vector3 a = p[ends[num2, 0]];
			Vector3 b = p[ends[num2, 3]];
			Vector3 normalized = Vector3.ProjectOnPlane(-aft, axis[flap]).normalized;
			List<Vector3> list = new List<Vector3>();
			list.Add(p[ends[num2, 1]]);
			list.Add(p[ends[num2, 2]]);
			for (int j = 0; j <= 6; j++)
			{
				float num3 = MathF.PI * (float)j / 6f;
				Vector3 vector = Vector3.Lerp(a, b, 0.5f - 0.5f * (float)Math.Cos(num3)) + normalized * ((fixedWall ? 0.315f : 0.05f) * (float)Math.Sin(num3));
				array[i, j] = vector;
			}
			for (int num4 = 6; num4 >= 0; num4--)
			{
				list.Add(array[i, num4]);
			}
			Vector3 zero = Vector3.zero;
			foreach (Vector3 item in list)
			{
				zero += item;
			}
			zero /= (float)list.Count;
			Vector3 outward = axis[flap] * ((i == 0) ? (-1f) : 1f) * (fixedWall ? (-1f) : 1f);
			for (int k = 0; k < list.Count; k++)
			{
				Face(zero, list[k], list[(k + 1) % list.Count], outward, num);
			}
		}
		for (int l = 0; l < 6; l++)
		{
			Vector3 rhs = array[0, l + 1] - array[0, l];
			Vector3 vector2 = Vector3.Cross(axis[flap], rhs);
			if (Vector3.Dot(vector2, aft) < 0f)
			{
				vector2 = -vector2;
			}
			if (!fixedWall)
			{
				vector2 = -vector2;
			}
			Quad(array[0, l], array[1, l], array[1, l + 1], array[0, l + 1], vector2, num);
		}
	}

	private void BuildVane(Vector3[] p, int flap)
	{
		float[] array = new float[8] { 0f, 0.05f, 0.24f, 0.62f, 1f, 0.68f, 0.25f, 0.05f };
		float[] array2 = new float[8] { 0f, 0.007f, 0.012f, 0.009f, 0.0015f, -0.005f, -0.008f, -0.005f };
		Vector3[,] array3 = new Vector3[2, array.Length];
		int num = 8 + flap;
		float num2 = p[ends[2 * flap, 0]].z + ((flap == 0) ? 0f : 0.035f);
		float num3 = p[ends[2 * flap + 1, 0]].z - ((flap == 0) ? 0.035f : 0f);
		for (int i = 0; i < 2; i++)
		{
			Vector3 vector = HingeAt(flap, (i == 0) ? num2 : num3) - aft * 0.205f + Vector3.down * 0.045f;
			for (int j = 0; j < array.Length; j++)
			{
				array3[i, j] = vector + aft * (array[j] * 0.14f) + Vector3.up * array2[j];
			}
			Vector3 a = vector + aft * 0.060200002f;
			for (int k = 0; k < array.Length; k++)
			{
				Face(a, array3[i, k], array3[i, (k + 1) % array.Length], (i == 0) ? Vector3.back : Vector3.forward, num);
			}
		}
		vaneCoverEnds[flap] = new Vector3[array.Length];
		for (int l = 0; l < array.Length; l++)
		{
			vaneCoverEnds[flap][l] = array3[(flap != 0) ? 1u : 0u, l];
		}
		Vector3 vector2 = HingeAt(flap, num2) + aft * -0.14479999f + Vector3.down * 0.045f;
		for (int m = 0; m < array.Length; m++)
		{
			int num4 = (m + 1) % array.Length;
			Vector3 outward = (array3[0, m] + array3[0, num4]) * 0.5f - vector2;
			Quad(array3[0, m], array3[1, m], array3[1, num4], array3[0, num4], outward, num);
		}
	}

	private void VaneBracket(int flap, float station)
	{
		Vector3 vector = HingeAt(flap, station);
		Vector3 vector2 = vector + vanePinOffset;
		Vector3[] array = new Vector3[3]
		{
			vector - aft * 0.151f + Vector3.down * 0.045f,
			vector - aft * 0.12f + Vector3.down * 0.046f,
			vector2
		};
		Vector3 vector3 = Vector3.forward * 0.012f;
		int num = 8 + flap;
		Face(array[0] - vector3, array[1] - vector3, array[2] - vector3, -vector3, num);
		Face(array[0] + vector3, array[1] + vector3, array[2] + vector3, vector3, num);
		Vector3 vector4 = (array[0] + array[1] + array[2]) / 3f;
		for (int i = 0; i < 3; i++)
		{
			Vector3 vector5 = array[i];
			Vector3 vector6 = array[(i + 1) % 3];
			Quad(vector5 - vector3, vector6 - vector3, vector6 + vector3, vector5 + vector3, (vector5 + vector6) * 0.5f - vector4, num);
		}
	}

	private void FinishTrack(int track)
	{
		List<Vector3> list = rings[track];
		if (list.Count < 3)
		{
			throw new ArgumentException("Missing fairing section");
		}
		Vector3 vector = list[0];
		Vector3 vector2 = list[0];
		foreach (Vector3 item in list)
		{
			vector = Vector3.Min(vector, item);
			vector2 = Vector3.Max(vector2, item);
		}
		Vector3 center = (vector + vector2) * 0.5f;
		VaneBracket((track != 0) ? 1 : 0, center.z);
		list.Sort((Vector3 a, Vector3 b) => Math.Atan2(a.z - center.z, a.y - center.y).CompareTo(Math.Atan2(b.z - center.z, b.y - center.y)));
		for (int num = 0; num < list.Count; num++)
		{
			Vector3 vector3 = list[num];
			Vector3 vector4 = list[(num + 1) % list.Count];
			Face(center, vector3, vector4, aft, -1);
			Face(center, vector4, vector3, -aft, 5 + track);
		}
		pin[track] = center - aft * 0.09f;
		socket[track] = center + aft * 0.07f;
		float num2 = Math.Min(vector2.y - vector.y, vector2.z - vector.z) * 0.17f;
		for (int num3 = 0; num3 < 8; num3++)
		{
			float num4 = (float)((double)num3 * Math.PI / 4.0);
			float num5 = (float)((double)(num3 + 1) * Math.PI / 4.0);
			Vector3 vector5 = new Vector3(0f, (float)Math.Cos(num4), (float)Math.Sin(num4)) * num2;
			Vector3 vector6 = new Vector3(0f, (float)Math.Cos(num5), (float)Math.Sin(num5)) * num2;
			Vector3 vector7 = pin[track];
			Vector3 vector8 = vector7 + aft * 0.515f;
			Quad(vector7 + vector5, vector7 + vector6, vector8 + vector6, vector8 + vector5, vector5 + vector6, track + 2);
		}
	}

	private static Quaternion AxisAngle(Vector3 unit, float angle)
	{
		double num = (double)angle * Math.PI / 360.0;
		float num2 = (float)Math.Sin(num);
		return new Quaternion(unit.x * num2, unit.y * num2, unit.z * num2, (float)Math.Cos(num));
	}

	private Vector3 HingeAt(int flap, float station)
	{
		return origin[flap] + axis[flap] * ((station - origin[flap].z) / axis[flap].z);
	}

	private Vector3 TransformPoint(int flap, Vector3 point)
	{
		Vector3 vector = HingeAt(flap, point.z);
		return vector + travel + pitch * (point - vector);
	}

	private Vector3 TransformVanePoint(int flap, Vector3 point)
	{
		Vector3 vector = HingeAt(flap, point.z) + vanePinOffset;
		return TransformPoint(flap, vector) + vanePitch * (point - vector);
	}

	private void PoseBridge(List<BridgeVertex> bridge, bool vane)
	{
		foreach (BridgeVertex item in bridge)
		{
			Vector3 inner = (vane ? TransformVanePoint(1, item.inner) : TransformPoint(1, item.inner));
			Vector3 outer = (vane ? TransformVanePoint(0, item.outer) : TransformPoint(0, item.outer));
			positions[item.id] = BridgeRest(inner, outer, item.across);
		}
		for (int i = 0; i < bridge.Count; i += 3)
		{
			int id = bridge[i].id;
			int id2 = bridge[i + 1].id;
			int id3 = bridge[i + 2].id;
			Vector3 normalized = Vector3.Cross(positions[id2] - positions[id], positions[id3] - positions[id]).normalized;
			normals[id] = (normals[id2] = (normals[id3] = normalized));
		}
	}

	internal void Pose(float degrees, Vector3 down)
	{
		Pose(degrees, down, 0f);
	}

	internal void Pose(float degrees, Vector3 down, float spoilers)
	{
		float num = ((down.y > 0f) ? (-1f) : 1f);
		pitch = AxisAngle(Vector3.forward, num * degrees);
		Vector3 normalized = new Vector3(down.x, down.y, 0f).normalized;
		float num2 = degrees / 30f;
		travel = aft * (0.22f * num2 * (1.22f - 0.22f * num2)) + normalized * (0.072f * num2 * (0.75f + 0.25f * num2));
		vanePitch = AxisAngle(Vector3.forward, num * degrees * 0.45f);
		for (int i = 0; i < 2; i++)
		{
			Vector3 vector = axis[i] / axis[i].z;
			Vector3 vector2 = vector - pitch * vector;
			foreach (int item in moving[i])
			{
				Vertex vertex = vertices[item];
				positions[item] = TransformPoint(i, vertex.p);
				Vector3 vector3 = pitch * vertex.n;
				vector3.z -= vector3.x * vector2.x + vector3.y * vector2.y;
				normals[item] = vector3.normalized;
			}
			Vector3 vector4 = vector - vanePitch * vector;
			foreach (int item2 in moving[8 + i])
			{
				Vertex vertex2 = vertices[item2];
				positions[item2] = TransformVanePoint(i, vertex2.p);
				Vector3 vector5 = vanePitch * vertex2.n;
				vector5.z -= vector5.x * vector4.x + vector5.y * vector4.y;
				normals[item2] = vector5.normalized;
			}
		}
		for (int j = 0; j < 3; j++)
		{
			int flap = ((j != 0) ? 1 : 0);
			Vector3 vector6 = HingeAt(flap, socket[j].z);
			foreach (int item3 in moving[5 + j])
			{
				positions[item3] = vector6 + travel + pitch * (vertices[item3].p - vector6);
				normals[item3] = pitch * vertices[item3].n;
			}
			Vector3 normalized2 = (TransformPoint(flap, socket[j]) - pin[j]).normalized;
			Vector3 vector7 = Vector3.Cross(aft, normalized2);
			float num3 = 1f + Vector3.Dot(aft, normalized2);
			float num4 = 1f / (float)Math.Sqrt(vector7.sqrMagnitude + num3 * num3);
			Quaternion quaternion = new Quaternion(vector7.x * num4, vector7.y * num4, vector7.z * num4, num3 * num4);
			foreach (int item4 in moving[j + 2])
			{
				positions[item4] = pin[j] + quaternion * (vertices[item4].p - pin[j]);
				normals[item4] = quaternion * vertices[item4].n;
			}
		}
		PoseBridge(flapBridge, vane: false);
		PoseBridge(vaneBridge, vane: true);
		devices.Pose(degrees, spoilers, down);
	}
}
