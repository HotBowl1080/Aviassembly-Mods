using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class StraightWingGeometry
{
	internal struct Vertex
	{
		internal Vector3 p;

		internal Vector3 n;

		internal Vector2 uv;

		internal Vertex(Vector3 p, Vector3 n, Vector2 uv)
		{
			this.p = p;
			this.n = n;
			this.uv = uv;
		}

		internal static Vertex Mix(Vertex a, Vertex b, float t)
		{
			return new Vertex(Vector3.Lerp(a.p, b.p, t), Vector3.Lerp(a.n, b.n, t).normalized, Vector2.Lerp(a.uv, b.uv, t));
		}
	}

	private sealed class Face
	{
		internal Vertex a;

		internal Vertex b;

		internal Vertex c;

		internal int material;

		internal bool cap;

		internal Face(Vertex a, Vertex b, Vertex c, int m, bool cap = false)
		{
			this.a = a;
			this.b = b;
			this.c = c;
			material = m;
			this.cap = cap;
		}
	}

	internal readonly List<Vertex> vertices = new List<Vertex>();

	internal readonly List<int>[] triangles = new List<int>[2]
	{
		new List<int>(),
		new List<int>()
	};

	internal readonly List<int> moving = new List<int>();

	internal readonly Vector3[] positions;

	internal readonly Vector3[] normals;

	internal readonly float FlapAreaFraction;

	internal const float HingeGap = 0.006f;

	internal const float EndGap = 0.004f;

	private readonly StraightWingFlapMotion motion;

	private readonly StraightWingFlapMotion reverseMotion;

	internal static readonly Vector3 HingeRoot = new Vector3(-0.85977f, -0.0722f, 2.85f);

	internal static readonly Vector3 HingeTip = new Vector3(-0.50146f, 0.193f, 0.18f);

	internal static readonly Vector3 ReverseHingeRoot = new Vector3(-0.85977f, 0.06f, 2.85f);

	internal static readonly Vector3 ReverseHingeTip = new Vector3(-0.50146f, 0.294f, 0.18f);

	internal StraightWingGeometry(Vector3[] p, Vector3[] n, Vector2[] uv, int[] skin, int[] edge)
	{
		if (p.Length != 332 || n.Length != 332 || uv.Length != 332 || skin.Length != 702 || edge.Length != 582 || (p[0] - new Vector3(0.7865f, -0.08661755f, 2.9511f)).sqrMagnitude > 1E-06f)
		{
			throw new ArgumentException("Unrecognized Straight Wing mesh; leaving the stock wing intact");
		}
		List<Face> list = new List<Face>();
		for (int i = 0; i < 2; i++)
		{
			int[] array = ((i == 0) ? skin : edge);
			for (int j = 0; j < array.Length; j += 3)
			{
				list.Add(new Face(new Vertex(p[array[j]], n[array[j]], uv[array[j]]), new Vertex(p[array[j + 1]], n[array[j + 1]], uv[array[j + 1]]), new Vertex(p[array[j + 2]], n[array[j + 2]], uv[array[j + 2]]), i));
			}
		}
		List<Face> list2 = new List<Face>();
		Vector3[] array2 = new Vector3[3]
		{
			Vector3.back,
			Vector3.forward,
			new Vector3(1f, 0f, 0.1341985f)
		};
		float[] array3 = new float[3] { 0.18f, -2.85f, 0.4773043f };
		for (int k = 0; k < array2.Length; k++)
		{
			Split(list, array2[k], array3[k], out var inside, out var outside);
			foreach (Face item in outside)
			{
				if (!item.cap)
				{
					list2.Add(item);
				}
			}
			list = inside;
		}
		foreach (Face item2 in list)
		{
			if (item2.cap)
			{
				Vertex a = item2.a;
				Vertex b = item2.b;
				Vertex c = item2.c;
				a.n = -a.n;
				b.n = -b.n;
				c.n = -c.n;
				list2.Add(new Face(a, c, b, item2.material, cap: true));
			}
		}
		foreach (Face item3 in Conform(list2))
		{
			Add(item3, flap: false);
		}
		float num = 0f;
		foreach (Face item4 in list)
		{
			Vertex[] array4 = new Vertex[3] { item4.a, item4.b, item4.c };
			for (int l = 0; l < array4.Length; l++)
			{
				Vertex vertex = array4[l];
				num = Mathf.Max(num, 0f - (vertex.p.x + 0.1341985f * vertex.p.z + 0.4773043f));
			}
		}
		float num2 = 0.006f * array2[2].magnitude;
		float num3 = 1f - num2 / num;
		float spanScale = 0.99700373f;
		if (num3 <= 0f)
		{
			throw new ArgumentException("Straight Wing flap is too shallow for its seam");
		}
		float num4 = 0f;
		float num5 = 0f;
		for (int m = 0; m < skin.Length; m += 3)
		{
			num4 += Math.Abs(Vector3.Cross(p[skin[m + 1]] - p[skin[m]], p[skin[m + 2]] - p[skin[m]]).y);
		}
		foreach (Face item5 in list)
		{
			Face face = new Face(Inset(item5.a, num3, spanScale, num2), Inset(item5.b, num3, spanScale, num2), Inset(item5.c, num3, spanScale, num2), item5.material, item5.cap);
			Add(face, flap: true);
			if (face.material == 0)
			{
				num5 += Math.Abs(Vector3.Cross(face.b.p - face.a.p, face.c.p - face.a.p).y);
			}
		}
		FlapAreaFraction = Mathf.Clamp01(num5 / num4);
		Vector3[] array5 = new Vector3[vertices.Count];
		Vector3[] array6 = new Vector3[vertices.Count];
		for (int num6 = 0; num6 < array5.Length; num6++)
		{
			array5[num6] = vertices[num6].p;
			array6[num6] = vertices[num6].n;
		}
		motion = new StraightWingFlapMotion(array5, array6, moving.ToArray(), HingeRoot, HingeTip, Vector3.left);
		reverseMotion = new StraightWingFlapMotion(array5, array6, moving.ToArray(), ReverseHingeRoot, ReverseHingeTip, Vector3.left);
		positions = motion.positions;
		normals = motion.normals;
	}

	internal void Pose(float angle, Vector3 down)
	{
		if (Vector3.Dot(down, Vector3.up) > 0f)
		{
			reverseMotion.Pose(angle, down);
			Array.Copy(reverseMotion.positions, positions, positions.Length);
			Array.Copy(reverseMotion.normals, normals, normals.Length);
		}
		else
		{
			motion.Pose(angle, down);
		}
	}

	private static Vertex Inset(Vertex v, float chordScale, float spanScale, float gap)
	{
		float num = v.p.x + 0.1341985f * v.p.z + 0.4773043f;
		v.p.z = 1.515f + (v.p.z - 1.515f) * spanScale;
		v.p.x = num * chordScale - gap - 0.1341985f * v.p.z - 0.4773043f;
		float num2 = 0.1341985f * (chordScale - spanScale);
		v.n = new Vector3(v.n.x / chordScale, v.n.y, v.n.z / spanScale - num2 * v.n.x / (chordScale * spanScale)).normalized;
		return v;
	}

	private static List<Face> Conform(List<Face> input)
	{
		Dictionary<string, Vector3> dictionary = new Dictionary<string, Vector3>();
		foreach (Face item in input)
		{
			Vertex[] array = new Vertex[3] { item.a, item.b, item.c };
			for (int i = 0; i < array.Length; i++)
			{
				Vertex vertex = array[i];
				dictionary[Key(vertex.p)] = vertex.p;
			}
		}
		List<Face> list = new List<Face>();
		foreach (Face item2 in input)
		{
			List<Vertex> list2 = new List<Vertex>();
			Vertex[] array2 = new Vertex[3] { item2.a, item2.b, item2.c };
			for (int j = 0; j < 3; j++)
			{
				Vertex vertex2 = array2[j];
				Vertex b = array2[(j + 1) % 3];
				list2.Add(vertex2);
				Vector3 vector = b.p - vertex2.p;
				float sqrMagnitude = vector.sqrMagnitude;
				if (sqrMagnitude < 1E-12f)
				{
					continue;
				}
				List<KeyValuePair<float, Vertex>> list3 = new List<KeyValuePair<float, Vertex>>();
				foreach (Vector3 value2 in dictionary.Values)
				{
					float num = Vector3.Dot(value2 - vertex2.p, vector) / sqrMagnitude;
					if (!(num <= 1E-05f) && !(num >= 0.99999f) && !((vertex2.p + vector * num - value2).sqrMagnitude > 1E-12f))
					{
						Vertex value = Vertex.Mix(vertex2, b, num);
						value.p = value2;
						list3.Add(new KeyValuePair<float, Vertex>(num, value));
					}
				}
				list3.Sort((KeyValuePair<float, Vertex> x, KeyValuePair<float, Vertex> y) => x.Key.CompareTo(y.Key));
				foreach (KeyValuePair<float, Vertex> item3 in list3)
				{
					list2.Add(item3.Value);
				}
			}
			if (list2.Count == 3)
			{
				list.Add(item2);
				continue;
			}
			Vector3 zero = Vector3.zero;
			Vector3 zero2 = Vector3.zero;
			Vector2 zero3 = Vector2.zero;
			foreach (Vertex item4 in list2)
			{
				zero += item4.p;
				zero2 += item4.n;
				zero3 += item4.uv;
			}
			Vertex a = new Vertex(zero / list2.Count, zero2.normalized, zero3 / list2.Count);
			for (int num2 = 0; num2 < list2.Count; num2++)
			{
				list.Add(new Face(a, list2[num2], list2[(num2 + 1) % list2.Count], item2.material, item2.cap));
			}
		}
		return list;
	}

	private void Add(Face f, bool flap)
	{
		if (Vector3.Cross(f.b.p - f.a.p, f.c.p - f.a.p).sqrMagnitude < 1E-16f)
		{
			return;
		}
		Vertex[] array = new Vertex[3] { f.a, f.b, f.c };
		foreach (Vertex item in array)
		{
			int count = vertices.Count;
			vertices.Add(item);
			triangles[f.material].Add(count);
			if (flap)
			{
				moving.Add(count);
			}
		}
	}

	private static List<Vertex> Clip(Vertex[] input, Vector3 normal, float offset, bool inside)
	{
		List<Vertex> list = new List<Vertex>();
		for (int i = 0; i < input.Length; i++)
		{
			Vertex vertex = input[i];
			Vertex b = input[(i + 1) % input.Length];
			float num = Vector3.Dot(normal, vertex.p) + offset;
			float num2 = Vector3.Dot(normal, b.p) + offset;
			bool flag = (inside ? (num <= 0f) : (num >= 0f));
			bool flag2 = (inside ? (num2 <= 0f) : (num2 >= 0f));
			if (flag)
			{
				list.Add(vertex);
			}
			if (flag != flag2)
			{
				list.Add(Vertex.Mix(vertex, b, num / (num - num2)));
			}
		}
		return list;
	}

	private static void Fan(List<Vertex> poly, int material, List<Face> faces, bool cap)
	{
		for (int i = 1; i + 1 < poly.Count; i++)
		{
			faces.Add(new Face(poly[0], poly[i], poly[i + 1], material, cap));
		}
	}

	private static string Key(Vector3 p)
	{
		return Math.Round(p.x * 100000f) + "," + Math.Round(p.y * 100000f) + "," + Math.Round(p.z * 100000f);
	}

	private static void Split(List<Face> input, Vector3 normal, float offset, out List<Face> inside, out List<Face> outside)
	{
		inside = new List<Face>();
		outside = new List<Face>();
		Dictionary<string, Vertex> dictionary = new Dictionary<string, Vertex>();
		Dictionary<string, List<string>> dictionary2 = new Dictionary<string, List<string>>();
		foreach (Face item in input)
		{
			Vertex[] array = new Vertex[3] { item.a, item.b, item.c };
			Fan(Clip(array, normal, offset, inside: true), item.material, inside, item.cap);
			Fan(Clip(array, normal, offset, inside: false), item.material, outside, item.cap);
			List<Vertex> list = new List<Vertex>();
			for (int i = 0; i < 3; i++)
			{
				Vertex a = array[i];
				Vertex b = array[(i + 1) % 3];
				float num = Vector3.Dot(normal, a.p) + offset;
				float num2 = Vector3.Dot(normal, b.p) + offset;
				if ((num < 0f && num2 > 0f) || (num > 0f && num2 < 0f))
				{
					list.Add(Vertex.Mix(a, b, num / (num - num2)));
				}
			}
			if (list.Count != 2)
			{
				continue;
			}
			string text = Key(list[0].p);
			string text2 = Key(list[1].p);
			if (!(text == text2))
			{
				dictionary[text] = list[0];
				dictionary[text2] = list[1];
				if (!dictionary2.ContainsKey(text))
				{
					dictionary2[text] = new List<string>();
				}
				if (!dictionary2.ContainsKey(text2))
				{
					dictionary2[text2] = new List<string>();
				}
				if (!dictionary2[text].Contains(text2))
				{
					dictionary2[text].Add(text2);
				}
				if (!dictionary2[text2].Contains(text))
				{
					dictionary2[text2].Add(text);
				}
			}
		}
		HashSet<string> hashSet = new HashSet<string>();
		foreach (string key in dictionary2.Keys)
		{
			if (hashSet.Contains(key))
			{
				continue;
			}
			List<Vertex> list2 = new List<Vertex>();
			string text3 = null;
			string text4 = key;
			do
			{
				if (dictionary2[text4].Count != 2)
				{
					throw new ArgumentException("Straight Wing cut does not form a closed contour");
				}
				hashSet.Add(text4);
				list2.Add(dictionary[text4]);
				string text5 = ((dictionary2[text4][0] == text3) ? dictionary2[text4][1] : dictionary2[text4][0]);
				text3 = text4;
				text4 = text5;
				if (list2.Count > dictionary2.Count)
				{
					throw new ArgumentException("Invalid Straight Wing contour");
				}
			}
			while (text4 != key);
			Cap(list2, normal.normalized, inside);
			Cap(list2, -normal.normalized, outside);
		}
	}

	private static void Cap(List<Vertex> ring, Vector3 outward, List<Face> output)
	{
		List<Vertex> list = new List<Vertex>(ring);
		Vector3 zero = Vector3.zero;
		for (int i = 0; i < list.Count; i++)
		{
			zero += Vector3.Cross(list[i].p, list[(i + 1) % list.Count].p);
		}
		if (Vector3.Dot(zero, outward) < 0f)
		{
			list.Reverse();
		}
		for (int j = 0; j < list.Count; j++)
		{
			Vertex value = list[j];
			value.n = outward;
			list[j] = value;
		}
		Vector3 zero2 = Vector3.zero;
		Vector2 zero3 = Vector2.zero;
		foreach (Vertex item in list)
		{
			zero2 += item.p;
			zero3 += item.uv;
		}
		zero2 /= (float)list.Count;
		zero3 /= (float)list.Count;
		bool flag = true;
		for (int k = 0; k < list.Count; k++)
		{
			if (Vector3.Dot(Vector3.Cross(list[(k + 1) % list.Count].p - list[k].p, zero2 - list[k].p), outward) < -1E-08f)
			{
				flag = false;
			}
		}
		if (flag)
		{
			Vertex a = new Vertex(zero2, outward, zero3);
			for (int l = 0; l < list.Count; l++)
			{
				output.Add(new Face(a, list[l], list[(l + 1) % list.Count], 1, cap: true));
			}
			return;
		}
		int num = list.Count * list.Count;
		while (list.Count > 3 && num-- > 0)
		{
			bool flag2 = false;
			for (int m = 0; m < list.Count; m++)
			{
				int num2 = (m + list.Count - 1) % list.Count;
				int num3 = (m + 1) % list.Count;
				Vector3 p = list[num2].p;
				Vector3 p2 = list[m].p;
				Vector3 p3 = list[num3].p;
				if (Vector3.Dot(Vector3.Cross(p2 - p, p3 - p2), outward) <= 1E-13f)
				{
					continue;
				}
				bool flag3 = false;
				for (int n = 0; n < list.Count; n++)
				{
					if (n != num2 && n != m && n != num3)
					{
						Vector3 p4 = list[n].p;
						if (Vector3.Dot(Vector3.Cross(p2 - p, p4 - p), outward) >= -1E-13f && Vector3.Dot(Vector3.Cross(p3 - p2, p4 - p2), outward) >= -1E-13f && Vector3.Dot(Vector3.Cross(p - p3, p4 - p3), outward) >= -1E-13f)
						{
							flag3 = true;
							break;
						}
					}
				}
				if (!flag3)
				{
					output.Add(new Face(list[num2], list[m], list[num3], 1, cap: true));
					list.RemoveAt(m);
					flag2 = true;
					break;
				}
			}
			if (flag2)
			{
				continue;
			}
			string text = "";
			Vector3 p5;
			foreach (Vertex item2 in list)
			{
				string text2 = text;
				p5 = item2.p;
				text = text2 + " " + p5.ToString("F7");
			}
			p5 = outward;
			throw new ArgumentException("Cannot triangulate Straight Wing cut cap normal=" + p5.ToString() + text);
		}
		if (list.Count == 3)
		{
			output.Add(new Face(list[0], list[1], list[2], 1, cap: true));
		}
	}
}
