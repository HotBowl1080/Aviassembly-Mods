using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class WingDevices
{
	private sealed class Device
	{
		internal float first;

		internal float last;

		internal float cutFirst;

		internal float cutLast;

		internal float frontFirst;

		internal float frontLast;

		internal float lowerFirst;

		internal float lowerLast;

		internal bool spoiler;

		internal bool leadingFlap;

		internal bool fixedNose;

		internal bool rootNose;

		internal float hingeYFirst;

		internal float hingeYLast;

		internal Vector3 pivot;

		internal Vector3 hingeAxis;

		internal readonly List<int> indices = new List<int>();

		internal readonly Dictionary<float, Vector3> slatTracks = new Dictionary<float, Vector3>();

		internal readonly Dictionary<float, Vector3> slatTrackSlopes = new Dictionary<float, Vector3>();

		internal readonly HashSet<int> supportIndices = new HashSet<int>();

		internal float Cut(float z)
		{
			return Lerp(cutFirst, cutLast, z);
		}

		internal float Front(float z)
		{
			return Lerp(frontFirst, frontLast, z);
		}

		internal float Lower(float z)
		{
			return Lerp(lowerFirst, lowerLast, z);
		}

		private float Lerp(float a, float b, float z)
		{
			return a + (b - a) * (z - first) / (last - first);
		}
	}

	private sealed class FixedTriangle
	{
		internal Vector3 a;

		internal Vector3 b;

		internal Vector3 c;

		internal Vector3 min;

		internal Vector3 max;
	}

	private static readonly double[] NoseAngles = new double[7] { 0.0, 30.0, 60.0, 90.0, 120.0, 150.0, 180.0 };

	private const int SlatFaces = 3;

	private readonly BigWingGeometry mesh;

	private readonly Vector3[] shell;

	private readonly int[] skin;

	private readonly int[] surface;

	private readonly List<Device> devices = new List<Device>();

	private readonly List<Device> fixedNoses = new List<Device>();

	private readonly List<FixedTriangle> fixedSurface = new List<FixedTriangle>();

	private readonly List<int> cutPaint = new List<int>();

	private readonly List<int[]> leadingCaps = new List<int[]>();

	internal readonly int[] skinPartition;

	internal readonly int StockVertexCount;

	internal WingDevices(BigWingGeometry mesh, Vector3[] shell, int[] skin)
	{
		this.mesh = mesh;
		this.shell = shell;
		this.skin = skin;
		List<int> list = new List<int>(skin);
		List<int> list2 = mesh.triangles[1];
		for (int i = 0; i < list2.Count; i += 3)
		{
			int num = list2[i];
			int num2 = list2[i + 1];
			int num3 = list2[i + 2];
			if ((num < 122 && num2 < 122 && num3 < 122) || (num >= 522 && num < 586 && num2 >= 522 && num2 < 586 && num3 >= 522 && num3 < 586))
			{
				list.Add(num);
				list.Add(num2);
				list.Add(num3);
			}
		}
		surface = list.ToArray();
		StockVertexCount = mesh.vertices.Count;
		AddLeading(-3.65f, -2.55f, flap: false);
		AddLeading(-2.5f, -1.185f, flap: false);
		AddLeading(-1.135f, 0.17f, flap: false);
		AddLeading(0.22f, 0.81f, flap: true);
		AddLeading(0.835f, 1.4f, flap: true);
		AddSpoiler(-1.66f, -0.43f);
		AddSpoiler(0.2f, 1.13f);
		AddFixedNose(-3.7f, -3.65f);
		AddFixedNose(-2.55f, -2.5f);
		AddFixedNose(-1.185f, -1.135f);
		AddFixedNose(0.17f, 1.721f);
		fixedNoses[fixedNoses.Count - 1].rootNose = true;
		List<Device> list3 = new List<Device>(devices);
		list3.AddRange(fixedNoses);
		for (int j = 0; j < 2; j++)
		{
			int[] array = mesh.triangles[j].ToArray();
			mesh.triangles[j].Clear();
			for (int k = 0; k < array.Length; k += 3)
			{
				int num4 = array[k];
				int num5 = array[k + 1];
				int num6 = array[k + 2];
				if ((num4 >= 122 || num5 >= 122 || num6 >= 122) && (num4 < 522 || num4 >= 586 || num5 < 522 || num5 >= 586 || num6 < 522 || num6 >= 586))
				{
					mesh.triangles[j].Add(num4);
					mesh.triangles[j].Add(num5);
					mesh.triangles[j].Add(num6);
					continue;
				}
				List<List<BigWingGeometry.Vertex>> list4 = new List<List<BigWingGeometry.Vertex>>
				{
					new List<BigWingGeometry.Vertex>
					{
						mesh.vertices[num4],
						mesh.vertices[num5],
						mesh.vertices[num6]
					}
				};
				foreach (Device item in list3)
				{
					if (item.leadingFlap)
					{
						continue;
					}
					List<List<BigWingGeometry.Vertex>> list5 = new List<List<BigWingGeometry.Vertex>>();
					foreach (List<BigWingGeometry.Vertex> item2 in list4)
					{
						List<BigWingGeometry.Vertex> list6 = item2;
						int num7 = (item.spoiler ? 5 : (item.leadingFlap ? 4 : 3));
						for (int l = 0; l < num7; l++)
						{
							if (list6.Count < 3)
							{
								break;
							}
							Split(list6, item, l, out var inside, out var outside);
							if (outside.Count >= 3)
							{
								list5.Add(outside);
							}
							list6 = inside;
						}
						if (list6.Count < 3)
						{
							continue;
						}
						if (item.spoiler)
						{
							Emit(list6, j, item);
							continue;
						}
						int count = item.indices.Count;
						Emit(list6, -1, item);
						if (j == 0)
						{
							for (int m = count; m < item.indices.Count; m++)
							{
								cutPaint.Add(item.indices[m]);
							}
						}
					}
					list4 = list5;
				}
				foreach (List<BigWingGeometry.Vertex> item3 in list4)
				{
					Emit(item3, j, null);
				}
			}
		}
		List<int> list7 = new List<int>(mesh.triangles[0]);
		list7.AddRange(cutPaint);
		skinPartition = list7.ToArray();
		foreach (Device device in devices)
		{
			CloseDevice(device);
		}
		foreach (Device fixedNose in fixedNoses)
		{
			CloseLeadingSkin(fixedNose);
		}
		BuildFixedSurface();
		foreach (Device device2 in devices)
		{
			if (!device2.spoiler && !device2.leadingFlap)
			{
				PrepareSlatTracks(device2);
			}
		}
	}

	private static float Signed(Vector3 p, Device d, int plane)
	{
		return plane switch
		{
			0 => p.z - d.first, 
			1 => (d.rootNose ? 1.73f : d.last) - p.z, 
			2 => p.x - d.Cut(p.z), 
			3 => d.leadingFlap ? (d.Lower(p.z) - p.y) : (d.Front(p.z) - p.x), 
			_ => p.y - d.Lower(p.z), 
		};
	}

	private static void Split(List<BigWingGeometry.Vertex> polygon, Device d, int plane, out List<BigWingGeometry.Vertex> inside, out List<BigWingGeometry.Vertex> outside)
	{
		inside = new List<BigWingGeometry.Vertex>();
		outside = new List<BigWingGeometry.Vertex>();
		for (int i = 0; i < polygon.Count; i++)
		{
			BigWingGeometry.Vertex vertex = polygon[i];
			BigWingGeometry.Vertex b = polygon[(i + 1) % polygon.Count];
			float num = Signed(vertex.p, d, plane);
			float num2 = Signed(b.p, d, plane);
			bool flag = num >= 0f;
			bool flag2 = num2 >= 0f;
			(flag ? inside : outside).Add(vertex);
			if (flag != flag2)
			{
				BigWingGeometry.Vertex item = BigWingGeometry.Vertex.Blend(vertex, b, num / (num - num2));
				inside.Add(item);
				outside.Add(item);
			}
		}
	}

	private void Emit(List<BigWingGeometry.Vertex> polygon, int sub, Device d)
	{
		for (int i = 1; i < polygon.Count - 1; i++)
		{
			BigWingGeometry.Vertex vertex = polygon[0];
			BigWingGeometry.Vertex vertex2 = polygon[i];
			BigWingGeometry.Vertex vertex3 = polygon[i + 1];
			if (Vector3.Cross(vertex2.p - vertex.p, vertex3.p - vertex.p).sqrMagnitude < 1E-14f)
			{
				continue;
			}
			BigWingGeometry.Vertex[] array = new BigWingGeometry.Vertex[3] { vertex, vertex2, vertex3 };
			foreach (BigWingGeometry.Vertex item in array)
			{
				int count = mesh.vertices.Count;
				mesh.vertices.Add(item);
				if (sub >= 0)
				{
					mesh.triangles[sub].Add(count);
				}
				d?.indices.Add(count);
			}
		}
	}

	private void Section(float z, out float rear, out float front)
	{
		rear = float.PositiveInfinity;
		front = float.NegativeInfinity;
		for (int i = 0; i < surface.Length; i += 3)
		{
			for (int j = 0; j < 3; j++)
			{
				Vector3 vector = shell[surface[i + j]];
				Vector3 vector2 = shell[surface[i + (j + 1) % 3]];
				if (vector.z > z != vector2.z > z)
				{
					float val = vector.x + (z - vector.z) * (vector2.x - vector.x) / (vector2.z - vector.z);
					rear = Math.Min(rear, val);
					front = Math.Max(front, val);
				}
			}
		}
		if (float.IsInfinity(front))
		{
			throw new ArgumentException("Missing leading edge section");
		}
	}

	private float Surface(float x, float z, bool top)
	{
		float num = (top ? float.NegativeInfinity : float.PositiveInfinity);
		for (int i = 0; i < surface.Length; i += 3)
		{
			Vector3 vector = shell[surface[i]];
			Vector3 vector2 = shell[surface[i + 1]];
			Vector3 vector3 = shell[surface[i + 2]];
			float num2 = (vector2.z - vector3.z) * (vector.x - vector3.x) + (vector3.x - vector2.x) * (vector.z - vector3.z);
			if (!(Math.Abs(num2) < 1E-08f))
			{
				float num3 = ((vector2.z - vector3.z) * (x - vector3.x) + (vector3.x - vector2.x) * (z - vector3.z)) / num2;
				float num4 = ((vector3.z - vector.z) * (x - vector3.x) + (vector.x - vector3.x) * (z - vector3.z)) / num2;
				if (!(num3 < -0.0001f) && !(num4 < -0.0001f) && !(num3 + num4 > 1.0001f))
				{
					float val = num3 * vector.y + num4 * vector2.y + (1f - num3 - num4) * vector3.y;
					num = (top ? Math.Max(num, val) : Math.Min(num, val));
				}
			}
		}
		if (float.IsInfinity(num))
		{
			throw new ArgumentException("Missing wing surface " + x + "," + z);
		}
		return num;
	}

	private void AddLeading(float first, float last, bool flap)
	{
		Section(first, out var rear, out var front);
		Section(last, out var rear2, out var front2);
		Device device = new Device
		{
			first = first,
			last = last,
			leadingFlap = flap,
			cutFirst = front - Math.Min(flap ? 0.15f : 0.1f, (front - rear) * 0.075f),
			cutLast = front2 - Math.Min(flap ? 0.15f : 0.1f, (front2 - rear2) * 0.075f)
		};
		device.hingeYFirst = (Surface(device.cutFirst, first, top: true) + Surface(device.cutFirst, first, top: false)) * 0.5f;
		device.hingeYLast = (Surface(device.cutLast, last, top: true) + Surface(device.cutLast, last, top: false)) * 0.5f;
		if (flap)
		{
			device.lowerFirst = device.hingeYFirst;
			device.lowerLast = device.hingeYLast;
			device.frontFirst = front - 0.008f;
			device.frontLast = front2 - 0.008f;
			device.hingeYFirst = Surface(device.frontFirst, first, top: false);
			device.hingeYLast = Surface(device.frontLast, last, top: false);
		}
		devices.Add(device);
	}

	private void AddFixedNose(float first, float last)
	{
		AddLeading(first, last, flap: false);
		Device device = devices[devices.Count - 1];
		devices.RemoveAt(devices.Count - 1);
		device.fixedNose = true;
		fixedNoses.Add(device);
	}

	private void AddSpoiler(float first, float last)
	{
		int num = ((first < 0f) ? 1 : 0);
		Vector3 vector = mesh.origin[num];
		Vector3 vector2 = mesh.axis[num];
		float num2 = vector.x + (first - vector.z) * vector2.x / vector2.z + 0.045f;
		float num3 = vector.x + (last - vector.z) * vector2.x / vector2.z + 0.045f;
		Device device = new Device
		{
			first = first,
			last = last,
			spoiler = true,
			cutFirst = num2,
			cutLast = num3,
			frontFirst = num2 + 0.24f,
			frontLast = num3 + 0.24f
		};
		device.lowerFirst = (Surface(num2 + 0.12f, first, top: true) + Surface(num2 + 0.12f, first, top: false)) * 0.5f;
		device.lowerLast = (Surface(num3 + 0.12f, last, top: true) + Surface(num3 + 0.12f, last, top: false)) * 0.5f;
		device.hingeYFirst = Surface(device.frontFirst, first, top: true);
		device.hingeYLast = Surface(device.frontLast, last, top: true);
		devices.Add(device);
	}

	private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Device owner, int material = 1)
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
			vector = Unit(vector);
			Vector2 uv = mesh.vertices[122].uv;
			Emit(new List<BigWingGeometry.Vertex>
			{
				new BigWingGeometry.Vertex(a, vector, uv),
				new BigWingGeometry.Vertex(b, vector, uv),
				new BigWingGeometry.Vertex(c, vector, uv)
			}, material, owner);
		}
	}

	private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Device owner, int material = 1)
	{
		Face(a, b, c, normal, owner, material);
		Face(a, c, d, normal, owner, material);
	}

	private void CloseDevice(Device d)
	{
		if (d.leadingFlap)
		{
			BuildKrueger(d);
			return;
		}
		if (d.indices.Count < 6)
		{
			throw new ArgumentException("Device cut produced no surface");
		}
		if (d.spoiler)
		{
			float[] array = new float[2] { d.first, d.last };
			Vector3[,] array2 = new Vector3[2, 4];
			for (int i = 0; i < 2; i++)
			{
				float z = array[i];
				float x = d.Cut(z);
				float x2 = d.Front(z);
				array2[i, 0] = new Vector3(x2, Surface(x2, z, top: true), z);
				array2[i, 1] = new Vector3(x, Surface(x, z, top: true), z);
				array2[i, 2] = array2[i, 1] + Vector3.down * 0.012f;
				array2[i, 3] = array2[i, 0] + Vector3.down * 0.012f;
				Quad(array2[i, 0], array2[i, 1], array2[i, 2], array2[i, 3], (i == 0) ? Vector3.back : Vector3.forward, d);
			}
			Quad(array2[0, 2], array2[1, 2], array2[1, 3], array2[0, 3], Vector3.down, d);
			Quad(array2[0, 1], array2[1, 1], array2[1, 2], array2[0, 2], Vector3.left, d);
			Quad(array2[0, 3], array2[1, 3], array2[1, 0], array2[0, 0], Vector3.right, d);
			Vector3 vector = Vector3.down * 0.024f;
			Quad(array2[0, 0] + vector, array2[1, 0] + vector, array2[1, 1] + vector, array2[0, 1] + vector, Vector3.up, null);
		}
		else
		{
			CloseLeadingSkin(d);
		}
	}

	private void BuildKrueger(Device d)
	{
		d.indices.Clear();
		Section(d.first, out var rear, out var front);
		Section(d.last, out rear, out var front2);
		d.frontFirst = front - 0.09f;
		d.frontLast = front2 - 0.09f;
		Vector3 vector = new Vector3(d.frontFirst, StowedBottom(d.frontFirst, d.first) + 0.025f, d.first);
		Vector3 vector2 = new Vector3(d.frontLast, StowedBottom(d.frontLast, d.last) + 0.025f, d.last);
		d.hingeAxis = Unit(vector2 - vector);
		Vector3 vector3 = Unit(Vector3.Cross(Vector3.up, d.hingeAxis));
		Vector3 vector4 = Unit(Vector3.Cross(d.hingeAxis, vector3));
		Vector3[,] array = new Vector3[7, 13];
		Vector3[,] array2 = new Vector3[7, 13];
		float num = float.PositiveInfinity;
		float num2 = float.PositiveInfinity;
		for (int i = 0; i < 7; i++)
		{
			for (int j = 0; j < 13; j++)
			{
				Vector2 vector5 = KruegerProfile((float)j / 12f);
				array2[i, j] = (array[i, j] = Vector3.Lerp(vector, vector2, (float)i / 6f) + vector3 * vector5.x + vector4 * vector5.y) + vector4 * 0.003f;
				Vector3[] array3 = new Vector3[2]
				{
					array[i, j],
					array2[i, j]
				};
				for (int k = 0; k < array3.Length; k++)
				{
					Vector3 vector6 = array3[k];
					num = Math.Min(num, vector6.y - StowedBottom(vector6.x, vector6.z));
					num2 = Math.Min(num2, Surface(vector6.x, vector6.z, top: true) - vector6.y);
				}
			}
		}
		float num3 = 0.012f - num;
		float num4 = num2 - 0.004f;
		if (num3 > num4)
		{
			throw new ArgumentException("Rigid LE panel does not fit inside the wing");
		}
		float num5 = Math.Max(num3, Math.Min(0f, num4));
		vector.y += num5;
		vector2.y += num5;
		d.pivot = vector;
		d.hingeYFirst = vector.y;
		d.hingeYLast = vector2.y;
		for (int l = 0; l < 7; l++)
		{
			for (int m = 0; m < 13; m++)
			{
				array[l, m].y += num5;
				array2[l, m].y += num5;
			}
		}
		SkinLoft(array, array2, d);
		int count = d.indices.Count;
		float[] array4 = new float[2] { 0.24f, 0.76f };
		foreach (float t in array4)
		{
			Vector3 vector7 = Vector3.Lerp(vector, vector2, t);
			Vector3 vector8 = d.hingeAxis * 0.004f;
			Vector2 vector9 = KruegerProfile(0.55f);
			Vector3[] array5 = new Vector3[3]
			{
				vector7 + vector4 * 0.006f,
				vector7 + vector3 * vector9.x + vector4 * (vector9.y + 0.004f),
				vector7 - vector3 * 0.04f + vector4 * 0.022f
			};
			Face(array5[0] - vector8, array5[1] - vector8, array5[2] - vector8, -vector8, d);
			Face(array5[0] + vector8, array5[1] + vector8, array5[2] + vector8, vector8, d);
			Vector3 vector10 = (array5[0] + array5[1] + array5[2]) / 3f;
			for (int num6 = 0; num6 < 3; num6++)
			{
				Vector3 vector11 = array5[num6];
				Vector3 vector12 = array5[(num6 + 1) % 3];
				Quad(vector11 - vector8, vector12 - vector8, vector12 + vector8, vector11 + vector8, (vector11 + vector12) * 0.5f - vector10, d);
			}
		}
		for (int num7 = count; num7 < d.indices.Count; num7++)
		{
			d.supportIndices.Add(d.indices[num7]);
		}
	}

	private static Vector2 KruegerProfile(float t)
	{
		if (t > 0.75f)
		{
			t = 0.75f + (t - 0.75f) * 0.43507203f;
		}
		Vector2 vector = new Vector2(-0.105f, -0.2f);
		Vector2 vector2 = new Vector2(-0.225f, -0.04f);
		Vector2 vector3 = vector * (2f * (1f - t) * t) + vector2 * (t * t);
		double num = -Math.PI / 4.0;
		return new Vector2(vector3.x * (float)Math.Cos(num) - vector3.y * (float)Math.Sin(num), vector3.x * (float)Math.Sin(num) + vector3.y * (float)Math.Cos(num));
	}

	private float StowedBottom(float x, float z)
	{
		Device device = null;
		foreach (Device fixedNose in fixedNoses)
		{
			if (z >= fixedNose.first && z <= fixedNose.last && x >= fixedNose.Cut(z))
			{
				device = fixedNose;
			}
		}
		foreach (Device device2 in devices)
		{
			if (!device2.spoiler && !device2.leadingFlap && z >= device2.first && z <= device2.last && x >= device2.Cut(z))
			{
				device = device2;
			}
		}
		if (device == null)
		{
			return Surface(x, z, top: false);
		}
		Section(z, out var _, out var front);
		float num = device.Cut(z);
		float num2 = Surface(num, z, top: true);
		float num3 = Surface(num, z, top: false);
		float num4 = (num2 + num3) * 0.5f;
		float num5 = (num2 - num3) * 0.5f;
		float num6 = front - num;
		double[] noseAngles = NoseAngles;
		float num7 = float.PositiveInfinity;
		for (int i = 0; i < noseAngles.Length - 1; i++)
		{
			double num8 = noseAngles[i] * Math.PI / 180.0;
			double num9 = noseAngles[i + 1] * Math.PI / 180.0;
			float num10 = num + num6 * (float)Math.Sin(num8);
			float num11 = num + num6 * (float)Math.Sin(num9);
			if (!(x < Math.Min(num10, num11) - 1E-05f) && !(x > Math.Max(num10, num11) + 1E-05f))
			{
				float t = (x - num10) / (num11 - num10);
				float val = Mathf.LerpUnclamped(num4 + num5 * (float)Math.Cos(num8), num4 + num5 * (float)Math.Cos(num9), t);
				num7 = Math.Min(num7, val);
			}
		}
		if (float.IsInfinity(num7))
		{
			throw new ArgumentException("LE flap lies outside rounded wing nose");
		}
		return num7;
	}

	private List<float> LeadingStations(Device d)
	{
		List<float> list = new List<float> { d.first, d.last };
		for (int i = 1; i < 4; i++)
		{
			list.Add(Mathf.Lerp(d.first, d.last, (float)i / 4f));
		}
		for (int j = 0; j < surface.Length; j += 3)
		{
			for (int k = 0; k < 3; k++)
			{
				Vector3 vector = shell[surface[j + k]];
				Vector3 vector2 = shell[surface[j + (k + 1) % 3]];
				if (vector.z > d.first && vector.z < d.last)
				{
					list.Add(vector.z);
				}
				float num = vector.x - d.Cut(vector.z);
				float num2 = vector2.x - d.Cut(vector2.z);
				if (num > 0f != num2 > 0f && !(Math.Abs(num - num2) < 1E-08f))
				{
					float num3 = Mathf.LerpUnclamped(vector.z, vector2.z, num / (num - num2));
					if (num3 > d.first && num3 < d.last)
					{
						list.Add(num3);
					}
				}
			}
		}
		if (!d.fixedNose)
		{
			float[] array = new float[5] { 0.004f, 0.008f, 0.016f, 0.032f, 0.064f };
			foreach (float num4 in array)
			{
				if (d.first + num4 < d.last)
				{
					list.Add(d.first + num4);
				}
				if (d.last - num4 > d.first)
				{
					list.Add(d.last - num4);
				}
			}
		}
		list.Sort();
		List<float> list2 = new List<float>();
		foreach (float item in list)
		{
			if (list2.Count == 0 || item - list2[list2.Count - 1] > 1E-06f)
			{
				list2.Add(item);
			}
		}
		if (list2[list2.Count - 1] != d.last)
		{
			list2[list2.Count - 1] = d.last;
		}
		return list2;
	}

	private Vector3 LeadingPoint(Device d, float z, double theta, float inset)
	{
		float num = d.Cut(z);
		Section(z, out var _, out var front);
		float num2 = Surface(num, z, top: true);
		float num3 = Surface(num, z, top: false);
		return new Vector3(num + Math.Max(front - num - inset, 0.008f) * (float)Math.Sin(theta), (num2 + num3) * 0.5f + (num2 - num3) * 0.5f * (float)Math.Cos(theta), z);
	}

	private Vector3 RootEndPoint(Device d, Vector3 point, double theta, float inset)
	{
		Vector3 lhs = Vector3.Cross(shell[118] - shell[116], shell[119] - shell[116]);
		Vector3 vector = LeadingPoint(d, d.last - 0.001f, theta, inset);
		Vector3 vector2 = (point - vector) / 0.001f;
		return point + vector2 * (Vector3.Dot(lhs, shell[116] - point) / Vector3.Dot(lhs, vector2));
	}

	private Vector3 OnRootPlane(Vector3 point)
	{
		Vector3 lhs = Vector3.Cross(shell[118] - shell[116], shell[119] - shell[116]);
		point.z += Vector3.Dot(lhs, shell[116] - point) / lhs.z;
		return point;
	}

	private void CloseLeadingSkin(Device d)
	{
		d.indices.Clear();
		List<float> list = LeadingStations(d);
		int count = list.Count;
		double[] noseAngles = NoseAngles;
		Vector3[,] array = new Vector3[count, 4];
		Vector3[,] array2 = new Vector3[count, 4];
		Vector3[,] array3 = new Vector3[count, noseAngles.Length];
		Vector3[,] array4 = new Vector3[count, noseAngles.Length];
		Vector3[,] array5 = new Vector3[count, noseAngles.Length - 3];
		Vector3[,] array6 = new Vector3[count, noseAngles.Length - 3];
		for (int i = 0; i < count; i++)
		{
			float z = list[i];
			float num = d.Cut(z);
			Section(z, out var _, out var front);
			float num2 = Surface(num, z, top: true);
			float num3 = Surface(num, z, top: false);
			float num4 = (num2 + num3) * 0.5f;
			float num5 = (num2 - num3) * 0.5f;
			float num6 = front - num;
			for (int j = 0; j < noseAngles.Length; j++)
			{
				double num7 = noseAngles[j] * Math.PI / 180.0;
				float num8 = (float)Math.Sin(num7);
				float num9 = (float)Math.Cos(num7);
				Vector3 normalized = new Vector3(num8 / Math.Max(num6, 0.001f), num9 / Math.Max(num5, 0.001f), 0f).normalized;
				Vector3 vector = new Vector3(num + num6 * num8, num4 + num5 * num9, z);
				Vector3 vector2 = new Vector3(num + Math.Max(num6 - 0.012f, 0.008f) * num8, num4 + num5 * num9, z);
				if (d.rootNose && i == count - 1)
				{
					vector = RootEndPoint(d, vector, num7, 0f);
					vector2 = RootEndPoint(d, vector2, num7, 0.012f);
				}
				Vector3 vector3 = vector - normalized * 0.003f;
				if (d.rootNose && i == count - 1)
				{
					vector3 = OnRootPlane(vector3);
				}
				array4[i, j] = vector;
				if (j <= 3)
				{
					array[i, j] = vector;
					array2[i, j] = vector3;
				}
				if (j >= 3)
				{
					array5[i, j - 3] = vector;
					array6[i, j - 3] = vector3;
				}
				array3[i, j] = vector2;
			}
		}
		SkinLoft(array, array2, d.fixedNose ? null : d, array4);
		SkinLoft(array5, array6, null, array4, 3);
		for (int k = 0; k < count - 1; k++)
		{
			for (int l = 0; l < noseAngles.Length - 1; l++)
			{
				Vector3 vector4 = Vector3.Cross(array3[k + 1, l] - array3[k, l], array3[k, l + 1] - array3[k, l]);
				SmoothQuad(array3, k, l, null, 0, reverse: false);
			}
		}
		for (int m = 0; m < 2; m++)
		{
			int num10 = ((m != 0) ? (count - 1) : 0);
			Vector3[,] array7 = (d.fixedNose ? array4 : array3);
			Vector3 a = (array7[num10, 0] + array7[num10, noseAngles.Length - 1]) * 0.5f;
			Vector3 vector5 = ((m == 0) ? Vector3.back : Vector3.forward);
			if (d.rootNose && m == 1)
			{
				vector5 = Vector3.Cross(shell[118] - shell[116], shell[119] - shell[116]);
			}
			if (vector5.z < 0f && m == 1)
			{
				vector5 = -vector5;
			}
			for (int n = 0; n < noseAngles.Length - 1; n++)
			{
				Face(a, array7[num10, n], array7[num10, n + 1], vector5, null, d.fixedNose ? 1 : 0);
			}
		}
		for (int num11 = 0; num11 < count - 1; num11++)
		{
			Quad(array3[num11, 0], array3[num11, noseAngles.Length - 1], array3[num11 + 1, noseAngles.Length - 1], array3[num11 + 1, 0], Vector3.left, null, 0);
		}
	}

	private void BuildFixedSurface()
	{
		HashSet<int> hashSet = mesh.MovingVertexIds();
		foreach (Device device in devices)
		{
			foreach (int index in device.indices)
			{
				hashSet.Add(index);
			}
		}
		List<int>[] triangles = mesh.triangles;
		foreach (List<int> list in triangles)
		{
			for (int j = 0; j < list.Count; j += 3)
			{
				if (!hashSet.Contains(list[j]) && !hashSet.Contains(list[j + 1]) && !hashSet.Contains(list[j + 2]))
				{
					Vector3 p = mesh.vertices[list[j]].p;
					Vector3 p2 = mesh.vertices[list[j + 1]].p;
					Vector3 p3 = mesh.vertices[list[j + 2]].p;
					fixedSurface.Add(new FixedTriangle
					{
						a = p,
						b = p2,
						c = p3,
						min = Vector3.Min(p, Vector3.Min(p2, p3)),
						max = Vector3.Max(p, Vector3.Max(p2, p3))
					});
				}
			}
		}
	}

	private float FixedDistance(Vector3 p)
	{
		float num = 0.01f;
		foreach (FixedTriangle item in fixedSurface)
		{
			float num2 = Math.Max(0f, Math.Max(item.min.x - p.x, p.x - item.max.x));
			float num3 = Math.Max(0f, Math.Max(item.min.y - p.y, p.y - item.max.y));
			float num4 = Math.Max(0f, Math.Max(item.min.z - p.z, p.z - item.max.z));
			if (!(num2 * num2 + num3 * num3 + num4 * num4 >= num))
			{
				num = Math.Min(num, TriangleDistance(p, item.a, item.b, item.c));
			}
		}
		return (float)Math.Sqrt(num);
	}

	private float SlotOffset(Vector3 seat, Vector3 normal)
	{
		if (FixedDistance(seat + normal * 0.012f) >= 0.011999f)
		{
			return 0.012f;
		}
		float num = 0.012f;
		float num2 = 0.04f;
		while (FixedDistance(seat + normal * num2) < 0.012f && num2 < 0.16f)
		{
			num2 *= 2f;
		}
		for (int i = 0; i < 16; i++)
		{
			float num3 = (num + num2) * 0.5f;
			if (FixedDistance(seat + normal * num3) < 0.012f)
			{
				num = num3;
			}
			else
			{
				num2 = num3;
			}
		}
		return num2;
	}

	private static float TriangleDistance(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
	{
		Vector3 vector = b - a;
		Vector3 vector2 = c - a;
		Vector3 rhs = p - a;
		float num = Vector3.Dot(vector, rhs);
		float num2 = Vector3.Dot(vector2, rhs);
		if (num <= 0f && num2 <= 0f)
		{
			return rhs.sqrMagnitude;
		}
		Vector3 rhs2 = p - b;
		float num3 = Vector3.Dot(vector, rhs2);
		float num4 = Vector3.Dot(vector2, rhs2);
		if (num3 >= 0f && num4 <= num3)
		{
			return rhs2.sqrMagnitude;
		}
		float num5 = num * num4 - num3 * num2;
		if (num5 <= 0f && num >= 0f && num3 <= 0f)
		{
			return (p - (a + vector * (num / (num - num3)))).sqrMagnitude;
		}
		Vector3 rhs3 = p - c;
		float num6 = Vector3.Dot(vector, rhs3);
		float num7 = Vector3.Dot(vector2, rhs3);
		if (num7 >= 0f && num6 <= num7)
		{
			return rhs3.sqrMagnitude;
		}
		float num8 = num6 * num2 - num * num7;
		if (num8 <= 0f && num2 >= 0f && num7 <= 0f)
		{
			return (p - (a + vector2 * (num2 / (num2 - num7)))).sqrMagnitude;
		}
		float num9 = num3 * num7 - num6 * num4;
		if (num9 <= 0f && num4 - num3 >= 0f && num6 - num7 >= 0f)
		{
			return (p - (b + (c - b) * ((num4 - num3) / (num4 - num3 + (num6 - num7))))).sqrMagnitude;
		}
		float num10 = num9 + num8 + num5;
		if (Math.Abs(num10) < 1E-20f)
		{
			return Math.Min(rhs.sqrMagnitude, Math.Min(rhs2.sqrMagnitude, rhs3.sqrMagnitude));
		}
		return (p - (a + vector * (num8 / num10) + vector2 * (num5 / num10))).sqrMagnitude;
	}

	private Vector3 SlatTrack(Device d, float z)
	{
		float num = Math.Max(d.first, z - 0.001f);
		float num2 = Math.Min(d.last, z + 0.001f);
		Vector3 vector = LeadingPoint(d, z, Math.PI / 3.0, 0.012f);
		Vector3 lhs = (LeadingPoint(d, num2, Math.PI / 3.0, 0.012f) - LeadingPoint(d, num, Math.PI / 3.0, 0.012f)) / (num2 - num);
		float num3 = d.Cut(z);
		Section(z, out var _, out var front);
		float num4 = Surface(num3, z, top: true);
		float num5 = Surface(num3, z, top: false);
		Vector3 rhs = new Vector3(Math.Max(front - num3 - 0.012f, 0.008f) * (float)Math.Cos(Math.PI / 3.0), (0f - (num4 - num5)) * 0.5f * (float)Math.Sin(Math.PI / 3.0), 0f);
		Vector3 value = Vector3.Cross(lhs, rhs);
		value.z = 0f;
		value = Unit(value);
		return vector + value * SlotOffset(vector, value) - new Vector3(num3, num4, z);
	}

	private void PrepareSlatTracks(Device d)
	{
		foreach (int index in d.indices)
		{
			float z = mesh.vertices[index].p.z;
			if (!d.slatTracks.ContainsKey(z))
			{
				float num = Math.Max(d.first, z - 0.001f);
				float num2 = Math.Min(d.last, z + 0.001f);
				d.slatTracks.Add(z, SlatTrack(d, z));
				d.slatTrackSlopes.Add(z, (SlatTrack(d, num2) - SlatTrack(d, num)) / (num2 - num));
			}
		}
	}

	private Vector3 ShadingNormal(Vector3[,] grid, int s, int k)
	{
		int val = grid.GetLength(0) - 1;
		int num = grid.GetLength(1) - 1;
		Vector3 value = grid[Math.Min(s + 1, val), k] - grid[Math.Max(s - 1, 0), k];
		Vector3 value2 = grid[s, Math.Min(k + 1, num)] - grid[s, Math.Max(k - 1, 0)];
		if (num >= 2 && k == 0)
		{
			value2 = (grid[s, 1] - grid[s, 0]) * 2f - (grid[s, 2] - grid[s, 0]) * 0.5f;
		}
		if (num >= 2 && k == num)
		{
			value2 = (grid[s, num] - grid[s, num - 1]) * 2f - (grid[s, num] - grid[s, num - 2]) * 0.5f;
		}
		return Unit(Vector3.Cross(Unit(value), Unit(value2)));
	}

	private static Vector3 Unit(Vector3 value)
	{
		float num = (float)Math.Sqrt((double)value.x * (double)value.x + (double)value.y * (double)value.y + (double)value.z * (double)value.z);
		return (num > 1E-20f) ? (value / num) : Vector3.up;
	}

	private void SmoothQuad(Vector3[,] grid, int s, int k, Device owner, int material, bool reverse, Vector3[,] reference = null, int offset = 0)
	{
		Vector3[,] grid2 = reference ?? grid;
		Vector2 uv = mesh.vertices[122].uv;
		BigWingGeometry.Vertex item = new BigWingGeometry.Vertex(grid[s, k], ShadingNormal(grid2, s, k + offset), uv);
		BigWingGeometry.Vertex item2 = new BigWingGeometry.Vertex(grid[s + 1, k], ShadingNormal(grid2, s + 1, k + offset), uv);
		BigWingGeometry.Vertex item3 = new BigWingGeometry.Vertex(grid[s + 1, k + 1], ShadingNormal(grid2, s + 1, k + 1 + offset), uv);
		BigWingGeometry.Vertex item4 = new BigWingGeometry.Vertex(grid[s, k + 1], ShadingNormal(grid2, s, k + 1 + offset), uv);
		if (reverse)
		{
			item.n = -item.n;
			item2.n = -item2.n;
			item3.n = -item3.n;
			item4.n = -item4.n;
			Emit(new List<BigWingGeometry.Vertex> { item, item3, item2 }, material, owner);
			Emit(new List<BigWingGeometry.Vertex> { item, item4, item3 }, material, owner);
		}
		else
		{
			Emit(new List<BigWingGeometry.Vertex> { item, item2, item3 }, material, owner);
			Emit(new List<BigWingGeometry.Vertex> { item, item3, item4 }, material, owner);
		}
	}

	private void SkinLoft(Vector3[,] outer, Vector3[,] inner, Device owner, Vector3[,] reference = null, int offset = 0)
	{
		int length = outer.GetLength(0);
		int length2 = outer.GetLength(1);
		for (int i = 0; i < length - 1; i++)
		{
			for (int j = 0; j < length2 - 1; j++)
			{
				SmoothQuad(outer, i, j, owner, 1, reverse: false, reference, offset);
				SmoothQuad(inner, i, j, owner, 1, reverse: true, reference, offset);
			}
		}
		for (int k = 0; k < 2; k++)
		{
			int num = ((k != 0) ? (length - 1) : 0);
			for (int l = 0; l < length2 - 1; l++)
			{
				Quad(outer[num, l], outer[num, l + 1], inner[num, l + 1], inner[num, l], (k == 0) ? Vector3.back : Vector3.forward, owner);
			}
		}
		for (int m = 0; m < length - 1; m++)
		{
			int[] array = new int[2]
			{
				0,
				length2 - 1
			};
			foreach (int num2 in array)
			{
				Vector3 lhs = outer[m + 1, num2] - outer[m, num2];
				Vector3 normal = Vector3.Cross(lhs, inner[m, num2] - outer[m, num2]) * ((num2 == 0) ? (-1f) : 1f);
				Quad(outer[m, num2], inner[m, num2], inner[m + 1, num2], outer[m + 1, num2], normal, owner);
			}
		}
	}

	internal void Pose(float flapAngle, float spoilers, Vector3 down)
	{
		foreach (int[] leadingCap in leadingCaps)
		{
			for (int i = leadingCap[0]; i < leadingCap[1]; i++)
			{
				mesh.positions[i] = mesh.vertices[i].p;
				mesh.normals[i] = mesh.vertices[i].n;
			}
		}
		foreach (Device device in devices)
		{
			float num;
			if (device.spoiler)
			{
				num = spoilers;
			}
			else
			{
				num = (device.leadingFlap ? BigWingPreset.LeadingEdgeExtension(flapAngle) : BigWingPreset.SlatExtension(flapAngle));
			}
			if (device.leadingFlap)
			{
				Quaternion quaternion = Rotation(device.hingeAxis, ((down.y < 0f) ? 115f : (-115f)) * num);
				foreach (int index in device.indices)
				{
					BigWingGeometry.Vertex vertex = mesh.vertices[index];
					mesh.positions[index] = device.pivot + quaternion * (vertex.p - device.pivot);
					mesh.normals[index] = quaternion * vertex.n;
				}
				continue;
			}
			if (!device.spoiler && !device.leadingFlap)
			{
				foreach (int index2 in device.indices)
				{
					BigWingGeometry.Vertex vertex2 = mesh.vertices[index2];
					Vector3 vector = device.slatTracks[vertex2.p.z];
					Vector3 vector2 = device.slatTrackSlopes[vertex2.p.z];
					if (down.y > 0f)
					{
						vector.y = 0f - vector.y;
						vector2.y = 0f - vector2.y;
					}
					mesh.positions[index2] = vertex2.p + vector * num;
					Vector3 n = vertex2.n;
					n.z = (n.z - num * (vector2.x * n.x + vector2.y * n.y)) / (1f + num * vector2.z);
					mesh.normals[index2] = Unit(n);
				}
				continue;
			}
			float num2 = ((down.y < 0f) ? (-1f) : 1f);
			float degrees = (device.spoiler ? 55f : (device.leadingFlap ? (-110f) : 0f)) * num * num2;
			Quaternion quaternion2 = Rotation(Vector3.forward, degrees);
			Vector3 vector3 = Hinge(device, device.last) - Hinge(device, device.first);
			vector3 /= device.last - device.first;
			Vector3 vector4 = vector3 - quaternion2 * vector3;
			Vector3 zero = Vector3.zero;
			foreach (int index3 in device.indices)
			{
				BigWingGeometry.Vertex vertex3 = mesh.vertices[index3];
				Vector3 vector5 = Hinge(device, vertex3.p.z);
				Vector3 vector6 = vertex3.p - vector5;
				Vector3 vector7 = quaternion2 * vertex3.n;
				mesh.positions[index3] = vector5 + zero + quaternion2 * vector6;
				vector7.z -= vector7.x * vector4.x + vector7.y * vector4.y;
				vector7 = vector7.normalized;
				mesh.normals[index3] = vector7;
			}
		}
		int num3 = 0;
		foreach (int[] leadingCap2 in leadingCaps)
		{
			bool flag = ((num3 == 3) ? BigWingPreset.LeadingEdgeExtension(flapAngle) : BigWingPreset.SlatExtension(flapAngle)) <= 0.0001f;
			num3++;
			if (flag)
			{
				for (int j = leadingCap2[0]; j < leadingCap2[1]; j += 3)
				{
					mesh.positions[j + 1] = (mesh.positions[j + 2] = mesh.positions[j]);
				}
			}
		}
	}

	private Vector3 Hinge(Device d, float z)
	{
		if (d.leadingFlap)
		{
			return d.pivot + d.hingeAxis * ((z - d.pivot.z) / d.hingeAxis.z);
		}
		float x = ((d.spoiler || d.leadingFlap) ? d.Front(z) : d.Cut(z));
		float t = (z - d.first) / (d.last - d.first);
		float y = (d.leadingFlap ? (StowedBottom(x, z) + 0.014f) : Mathf.LerpUnclamped(d.hingeYFirst, d.hingeYLast, t));
		return new Vector3(x, y, z);
	}

	private static Quaternion Rotation(Vector3 axis, float degrees)
	{
		double num = (double)degrees * Math.PI / 360.0;
		float num2 = (float)Math.Sin(num);
		return new Quaternion(axis.x * num2, axis.y * num2, axis.z * num2, (float)Math.Cos(num));
	}
}
