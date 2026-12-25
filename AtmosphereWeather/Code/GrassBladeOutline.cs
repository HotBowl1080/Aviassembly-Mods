using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class GrassBladeOutline
{
	private const int Size = 128;

	private const int Stride = 129;

	internal readonly List<Vector2> Uv = new List<Vector2>();

	internal readonly List<int> Indices = new List<int>();

	internal static GrassBladeOutline Read(Texture source)
	{
		if (!source)
		{
			return null;
		}
		RenderTexture active = RenderTexture.active;
		RenderTexture temporary = RenderTexture.GetTemporary(128, 128, 0, RenderTextureFormat.ARGB32);
		Texture2D texture2D = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: false, linear: true);
		Color32[] pixels;
		Dictionary<int, List<int>> edges;
		try
		{
			Graphics.Blit(source, temporary);
			RenderTexture.active = temporary;
			texture2D.ReadPixels(new Rect(0f, 0f, 128f, 128f), 0, 0, recalculateMipMaps: false);
			pixels = texture2D.GetPixels32();
			void Edge(int from, int to)
			{
				if (!edges.TryGetValue(from, out var value2))
				{
					edges.Add(from, value2 = new List<int>(2));
				}
				value2.Add(to);
			}
			bool Filled(int x, int y)
			{
				if (x >= 0 && x < 128 && y >= 0 && y < 128)
				{
					return pixels[y * 128 + x].a >= 128;
				}
				return false;
			}
		}
		finally
		{
			RenderTexture.active = active;
			RenderTexture.ReleaseTemporary(temporary);
			Object.Destroy(texture2D);
		}
		edges = new Dictionary<int, List<int>>();
		for (int i = 0; i < 128; i++)
		{
			for (int j = 0; j < 128; j++)
			{
				if (Filled(j, i))
				{
					int num = i * 129 + j;
					int num2 = num + 1;
					int num3 = num2 + 129;
					int num4 = num + 129;
					if (!Filled(j, i - 1))
					{
						Edge(num, num2);
					}
					if (!Filled(j + 1, i))
					{
						Edge(num2, num3);
					}
					if (!Filled(j, i + 1))
					{
						Edge(num3, num4);
					}
					if (!Filled(j - 1, i))
					{
						Edge(num4, num);
					}
				}
			}
		}
		GrassBladeOutline grassBladeOutline = new GrassBladeOutline();
		while (edges.Count > 0)
		{
			int current;
			using (Dictionary<int, List<int>>.KeyCollection.Enumerator enumerator = edges.Keys.GetEnumerator())
			{
				enumerator.MoveNext();
				current = enumerator.Current;
			}
			List<Vector2> list = new List<Vector2>();
			int num5 = current;
			int num6 = -1;
			do
			{
				if (!edges.TryGetValue(num5, out var value))
				{
					return null;
				}
				list.Add(Point(num5));
				int index = 0;
				if (value.Count > 1 && num6 >= 0)
				{
					Vector2 a = Point(num5) - Point(num6);
					if (Cross(a, Point(value[1]) - Point(num5)) > Cross(a, Point(value[0]) - Point(num5)))
					{
						index = 1;
					}
				}
				int num7 = value[index];
				value.RemoveAt(index);
				if (value.Count == 0)
				{
					edges.Remove(num5);
				}
				num6 = num5;
				num5 = num7;
			}
			while (num5 != current);
			if (list.Count < 5)
			{
				continue;
			}
			List<Vector2> list2 = new List<Vector2>(list.Count + 1);
			for (int k = 0; k < list.Count; k++)
			{
				list2.Add((list[(k + list.Count - 1) % list.Count] + 2f * list[k] + list[(k + 1) % list.Count]) * 0.25f);
			}
			list2.Add(list2[0]);
			List<Vector2> list3 = new List<Vector2>();
			LineUtility.Simplify(list2, 0.013f, list3);
			if (list3.Count >= 4)
			{
				list3.RemoveAt(list3.Count - 1);
				float num8 = 0f;
				for (int l = 0; l < list3.Count; l++)
				{
					num8 += Cross(list3[l], list3[(l + 1) % list3.Count]);
				}
				if (!(Mathf.Abs(num8) < 0.001f) && (num8 < 0f || !grassBladeOutline.Triangulate(list3)))
				{
					return null;
				}
			}
		}
		if (grassBladeOutline.Indices.Count <= 0)
		{
			return null;
		}
		return grassBladeOutline;
		static Vector2 Point(int num9)
		{
			return new Vector2(num9 % 129, num9 / 129) / 128f;
		}
	}

	private static float Cross(Vector2 a, Vector2 b)
	{
		return a.x * b.y - a.y * b.x;
	}

	private bool Triangulate(List<Vector2> loop)
	{
		int count = Uv.Count;
		Uv.AddRange(loop);
		List<int> list = new List<int>(loop.Count);
		for (int i = 0; i < loop.Count; i++)
		{
			list.Add(i);
		}
		while (list.Count > 2)
		{
			bool flag = false;
			for (int j = 0; j < list.Count; j++)
			{
				int num = list[(j + list.Count - 1) % list.Count];
				int num2 = list[j];
				int num3 = list[(j + 1) % list.Count];
				Vector2 a = loop[num2] - loop[num];
				Vector2 vector = loop[num3] - loop[num2];
				Vector2 a2 = loop[num] - loop[num3];
				if (Cross(a, vector) <= 1E-06f)
				{
					continue;
				}
				bool flag2 = false;
				foreach (int item in list)
				{
					if (item != num && item != num2 && item != num3 && Cross(a, loop[item] - loop[num]) >= -1E-06f && Cross(vector, loop[item] - loop[num2]) >= -1E-06f && Cross(a2, loop[item] - loop[num3]) >= -1E-06f)
					{
						flag2 = true;
						break;
					}
				}
				if (!flag2)
				{
					Indices.Add(count + num);
					Indices.Add(count + num2);
					Indices.Add(count + num3);
					list.RemoveAt(j);
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return false;
			}
		}
		return true;
	}
}
