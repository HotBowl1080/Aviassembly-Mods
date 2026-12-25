using System;
using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class WindServiceWorkshop : MonoBehaviour
{
	private enum Finish
	{
		Wall,
		Metal,
		Plinth,
		Door,
		Glass,
		Stripe,
		Sign,
		Letter,
		Lens,
		Stand
	}

	private readonly List<Vector3> vertices = new List<Vector3>();

	private readonly List<int>[] indices = new List<int>[10];

	private Material[] materials;

	private Mesh mesh;

	private float nextFillUpdate;

	private Color lastAmbient = Color.clear;

	internal static void Build(Transform surface, Vector3 foundation, Vector3[] apron, int columns, int rows)
	{
		GameObject gameObject = new GameObject("Wind Farm service workshop", typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.layer = surface.gameObject.layer;
		gameObject.transform.SetParent(surface, worldPositionStays: false);
		gameObject.transform.localPosition = foundation;
		WindServiceWorkshop windServiceWorkshop = gameObject.AddComponent<WindServiceWorkshop>();
		for (int i = 0; i < windServiceWorkshop.indices.Length; i++)
		{
			windServiceWorkshop.indices[i] = new List<int>();
		}
		windServiceWorkshop.BuildWorkshop();
		windServiceWorkshop.PaintApron(apron, columns, rows, foundation);
		windServiceWorkshop.FinishMesh();
	}

	private void BuildWorkshop()
	{
		Box(Finish.Plinth, 0f, -0.59f, 0f, 14.35f, 1.42f, 22.3f);
		Box(Finish.Wall, 0f, 2.72f, 0f, 14f, 5.3f, 22f);
		Box(Finish.Plinth, 0f, 0.45f, 0f, 14.06f, 0.67f, 22.06f);
		for (int i = -1; i <= 1; i += 2)
		{
			float num = (float)i * 11f;
			Triangle(Finish.Wall, new Vector3(-7f, 5.35f, num), new Vector3(0f, 7.35f, num), new Vector3(7f, 5.35f, num), i > 0);
			Box(Finish.Stripe, 0f, 4.57f, num + (float)i * 0.04f, 14f, 0.3f, 0.08f);
			float x = (float)i * 7.55f;
			Quad(Finish.Metal, new Vector3(x, 5.29f, -11.65f), new Vector3(0f, 7.52f, -11.65f), new Vector3(0f, 7.52f, 11.65f), new Vector3(x, 5.29f, 11.65f), i < 0);
			Box(Finish.Metal, x, 5.19f, 0f, 0.19f, 0.24f, 23.3f);
			for (int j = -1; j <= 1; j += 2)
			{
				float z = (float)j * 11.65f;
				Quad(Finish.Metal, new Vector3(x, 5.29f, z), new Vector3(0f, 7.52f, z), new Vector3(0f, 7.33f, z), new Vector3(x, 5.1f, z), i * j > 0);
			}
		}
		Box(Finish.Metal, 0f, 7.5f, 0f, 0.26f, 0.21f, 23.45f);
		Box(Finish.Stripe, -7.05f, 4.57f, 0f, 0.13f, 0.3f, 22.05f);
		float[] array = new float[4] { -10.84f, -2.35f, 7.85f, 10.82f };
		foreach (float z2 in array)
		{
			Box(Finish.Metal, -7.06f, 2.65f, z2, 0.2f, 5.28f, 0.19f);
		}
		Box(Finish.Metal, -7.16f, 2.04f, 3.15f, 0.23f, 4.13f, 7.8f);
		Box(Finish.Door, -7.31f, 1.99f, 3.15f, 0.1f, 3.95f, 7.43f);
		for (int l = 1; l < 7; l++)
		{
			Box(Finish.Metal, -7.37f, 0.48f * (float)l, 3.15f, 0.03f, 0.045f, 7.37f);
		}
		for (int m = 0; m < 4; m++)
		{
			Box(Finish.Glass, -7.4f, 2.72f, 0.59f + (float)m * 1.68f, 0.045f, 0.59f, 1.41f);
		}
		Box(Finish.Metal, -7.12f, 1.32f, -3.75f, 0.24f, 2.58f, 1.48f);
		Box(Finish.Glass, -7.26f, 1.76f, -3.75f, 0.04f, 0.84f, 1.03f);
		Box(Finish.Metal, -7.14f, 2.22f, -7.55f, 0.18f, 1.66f, 4.52f);
		for (int n = 0; n < 3; n++)
		{
			Box(Finish.Glass, -7.25f, 2.22f, -8.95f + (float)n * 1.4f, 0.06f, 1.38f, 1.24f);
		}
		Box(Finish.Metal, -7.73f, 3.24f, -6.26f, 1.54f, 0.19f, 7.5f);
		Box(Finish.Sign, -7.62f, 4.88f, 2.88f, 0.3f, 1.66f, 10.1f);
		Word(new Vector3(-7.79f, 4.89f, 2.88f), Vector3.back, 0.183f);
		for (int num2 = -1; num2 <= 1; num2 += 2)
		{
			Box(Finish.Sign, 0f, 5.52f, (float)num2 * 11.1f, 6.46f, 1.05f, 0.15f);
			Word(new Vector3(0f, 5.52f, (float)num2 * 11.19f), (num2 > 0) ? Vector3.left : Vector3.right, 0.118f);
		}
		Box(Finish.Metal, -7.43f, 5.58f, 8.3f, 0.94f, 0.17f, 0.55f);
		Box(Finish.Metal, -7.78f, 5.89f, 8.3f, 0.22f, 0.62f, 0.22f);
		Box(Finish.Metal, -7.78f, 6.22f, 8.3f, 0.85f, 0.13f, 0.85f);
		for (int num3 = 0; num3 < 8; num3++)
		{
			float f = (float)num3 * MathF.PI / 4f;
			float f2 = (float)(num3 + 1) * MathF.PI / 4f;
			Vector3 vector = new Vector3(-7.78f + 0.41f * Mathf.Cos(f), 6.28f, 8.3f + 0.41f * Mathf.Sin(f));
			Vector3 vector2 = new Vector3(-7.78f + 0.41f * Mathf.Cos(f2), 6.28f, 8.3f + 0.41f * Mathf.Sin(f2));
			Quad(Finish.Lens, vector, vector + Vector3.up * 0.65f, vector2 + Vector3.up * 0.65f, vector2);
		}
		Box(Finish.Metal, -7.78f, 6.96f, 8.3f, 0.82f, 0.08f, 0.82f);
		GameObject gameObject = new GameObject("Workshop apron flood");
		gameObject.transform.SetParent(transform, worldPositionStays: false);
		gameObject.transform.localPosition = new Vector3(-7.75f, 5.5f, 1.8f);
		gameObject.transform.localRotation = Quaternion.LookRotation(new Vector3(-1f, -0.53f, -0.08f));
		Light light = gameObject.AddComponent<Light>();
		light.type = LightType.Spot;
		light.color = new Color(1f, 0.76f, 0.43f);
		light.intensity = 2.4f;
		light.range = 36f;
		light.spotAngle = 82f;
		light.shadows = LightShadows.None;
	}

	private void Word(Vector3 center, Vector3 right, float cell)
	{
		string[] array = new string[7] { "01111 11111 11110 10001 11111 01111 11111", "10000 10000 10001 10001 00100 10000 10000", "10000 10000 10001 10001 00100 10000 10000", "01110 11110 11110 10001 00100 10000 11110", "00001 10000 10100 10001 00100 10000 10000", "00001 10000 10010 01010 00100 10000 10000", "11110 11111 10001 00100 11111 01111 11111" };
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i];
			for (int j = 0; j < text.Length; j++)
			{
				if (text[j] == '1')
				{
					int num = j;
					for (; j + 1 < text.Length && text[j + 1] == '1'; j++)
					{
					}
					Vector3 vector = center + right * (((float)num - (float)text.Length * 0.5f) * cell) + Vector3.up * ((2.5f - (float)i) * cell);
					Vector3 vector2 = vector + right * ((float)(j - num + 1) * cell);
					Quad(Finish.Letter, vector, vector + Vector3.up * cell, vector2 + Vector3.up * cell, vector2);
				}
			}
		}
	}

	private void PaintApron(Vector3[] apron, int columns, int rows, Vector3 foundation)
	{
		Vector3 bay = OpeningAirfields.ServiceOffset;
		float x = apron[columns * (rows / 2)].x;
		for (int i = 0; i < 2; i++)
		{
			float num = x + 5.25f + (float)i * 7f;
			Stroke(num - 2.8f, -1.65f, num, 0f, 0.44f);
			Stroke(num, 0f, num - 2.8f, 1.65f, 0.44f);
		}
		Stroke(bay.x - 8f, 0f, bay.x - 4.7f, 0f, 0.36f);
		Stroke(bay.x - 2.5f, 0f, bay.x + 2.7f, 0f, 0.36f);
		Stroke(bay.x + 2.7f, -2.4f, bay.x + 2.7f, 2.4f, 0.44f);
		float num2 = bay.x - 8.6f;
		float num3 = bay.x + 8.6f;
		float num4 = 9.2f;
		for (int j = -1; j <= 1; j += 2)
		{
			Stroke(num2 - 0.21f, (float)j * num4, num3 + 0.21f, (float)j * num4, 0.42f);
		}
		float[] array = new float[2] { num2, num3 };
		foreach (float num5 in array)
		{
			Stroke(num5, 0f - num4 + 0.21f, num5, num4 - 0.21f, 0.42f);
		}
		bool FindSurface(Vector2 p, out Vector3 v)
		{
			for (int l = 1; l < rows; l++)
			{
				for (int m = 1; m < columns; m++)
				{
					int num6 = l * columns + m;
					int num7 = num6 - columns - 1;
					int num8 = num6 - 1;
					int num9 = num6 - columns;
					if (Height(p, apron[num7], apron[num8], apron[num6], out var h) || Height(p, apron[num7], apron[num6], apron[num9], out h))
					{
						v = new Vector3(p.x, h + 0.024f, p.y) - foundation;
						return true;
					}
				}
			}
			v = default;
			return false;
		}
		void Stroke(float x2, float z, float endX, float endZ, float width)
		{
			Vector2 vector = new Vector2(x2, z + bay.z);
			Vector2 vector2 = new Vector2(endX, endZ + bay.z);
			Vector2 normalized = (vector2 - vector).normalized;
			Vector2 vector3 = new Vector2(0f - normalized.y, normalized.x) * (width * 0.5f);
			int num6 = Mathf.CeilToInt(Vector2.Distance(vector, vector2) / 1f);
			for (int l = 0; l < num6; l++)
			{
				Vector2 vector4 = Vector2.Lerp(vector, vector2, (float)l / (float)num6);
				Vector2 vector5 = Vector2.Lerp(vector, vector2, ((float)l + 1f) / (float)num6);
				if (FindSurface(vector4 + vector3, out var v) && FindSurface(vector5 + vector3, out var v2) && FindSurface(vector5 - vector3, out var v3) && FindSurface(vector4 - vector3, out var v4))
				{
					Quad(Finish.Stand, v, v2, v3, v4);
				}
			}
		}
	}

	private static bool Height(Vector2 p, Vector3 a, Vector3 b, Vector3 c, out float h)
	{
		float num = p.x - a.x;
		float num2 = p.y - a.z;
		float num3 = b.x - a.x;
		float num4 = b.z - a.z;
		float num5 = c.x - a.x;
		float num6 = c.z - a.z;
		float num7 = num3 * num6 - num5 * num4;
		if (Mathf.Abs(num7) > 0.0001f)
		{
			float num8 = (num * num6 - num5 * num2) / num7;
			float num9 = (num3 * num2 - num * num4) / num7;
			if (num8 >= -0.0001f && num9 >= -0.0001f && num8 + num9 <= 1.0001f)
			{
				h = a.y + num8 * (b.y - a.y) + num9 * (c.y - a.y);
				return true;
			}
		}
		h = 0f;
		return false;
	}

	private void Box(Finish f, float x, float y, float z, float width, float height, float depth)
	{
		Vector3 vector = new Vector3(x, y, z);
		Vector3 vector2 = Vector3.right * (width * 0.5f);
		Vector3 vector3 = Vector3.up * (height * 0.5f);
		Vector3 vector4 = Vector3.forward * (depth * 0.5f);
		Quad(f, vector - vector2 - vector3 - vector4, vector - vector2 + vector3 - vector4, vector + vector2 + vector3 - vector4, vector + vector2 - vector3 - vector4);
		Quad(f, vector + vector2 - vector3 + vector4, vector + vector2 + vector3 + vector4, vector - vector2 + vector3 + vector4, vector - vector2 - vector3 + vector4);
		Quad(f, vector - vector2 - vector3 + vector4, vector - vector2 + vector3 + vector4, vector - vector2 + vector3 - vector4, vector - vector2 - vector3 - vector4);
		Quad(f, vector + vector2 - vector3 - vector4, vector + vector2 + vector3 - vector4, vector + vector2 + vector3 + vector4, vector + vector2 - vector3 + vector4);
		Quad(f, vector - vector2 + vector3 - vector4, vector - vector2 + vector3 + vector4, vector + vector2 + vector3 + vector4, vector + vector2 + vector3 - vector4);
		Quad(f, vector - vector2 - vector3 + vector4, vector - vector2 - vector3 - vector4, vector + vector2 - vector3 - vector4, vector + vector2 - vector3 + vector4);
	}

	private void Triangle(Finish f, Vector3 a, Vector3 b, Vector3 c, bool flip)
	{
		int count = vertices.Count;
		vertices.Add(a);
		vertices.Add(b);
		vertices.Add(c);
		List<int> obj = indices[(int)f];
		obj.Add(count);
		obj.Add(flip ? (count + 2) : (count + 1));
		obj.Add(flip ? (count + 1) : (count + 2));
	}

	private void Quad(Finish f, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool flip = false)
	{
		int count = vertices.Count;
		vertices.Add(a);
		vertices.Add(b);
		vertices.Add(c);
		vertices.Add(d);
		List<int> obj = indices[(int)f];
		obj.Add(count);
		obj.Add(flip ? (count + 2) : (count + 1));
		obj.Add(flip ? (count + 1) : (count + 2));
		obj.Add(count);
		obj.Add(flip ? (count + 3) : (count + 2));
		obj.Add(flip ? (count + 2) : (count + 3));
	}

	private void FinishMesh()
	{
		Color[] array = new Color[10]
		{
			new Color(0.74f, 0.71f, 0.6f),
			new Color(0.29f, 0.33f, 0.34f),
			new Color(0.47f, 0.46f, 0.4f),
			new Color(0.46f, 0.55f, 0.54f),
			new Color(0.46f, 0.65f, 0.71f),
			new Color(0.82f, 0.53f, 0.21f),
			new Color(0.13f, 0.22f, 0.23f),
			new Color(0.97f, 0.89f, 0.63f),
			new Color(1f, 0.57f, 0.09f),
			new Color(0.92f, 0.68f, 0.23f)
		};
		Shader shader = Shader.Find("Legacy Shaders/VertexLit") ?? Shader.Find("Standard");
		Shader shader2 = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? shader;
		materials = new Material[array.Length];
		mesh = new Mesh
		{
			name = "Wind maintenance workshop and service stand",
			subMeshCount = materials.Length
		};
		mesh.SetVertices(vertices);
		for (int i = 0; i < materials.Length; i++)
		{
			Material material = new Material((i == 8 || i == 7) ? shader2 : shader);
			Finish finish = (Finish)i;
			material.name = "Workshop " + finish;
			material.color = array[i];
			Material material2 = material;
			if (material2.HasProperty("_Glossiness"))
			{
				material2.SetFloat("_Glossiness", (i == 4) ? 0.42f : 0.1f);
			}
			if (material2.HasProperty("_SpecColor"))
			{
				material2.SetColor("_SpecColor", Color.black);
			}
			materials[i] = material2;
			mesh.SetTriangles(indices[i], i);
		}
		mesh.RecalculateNormals();
		mesh.RecalculateBounds();
		mesh.UploadMeshData(markNoLongerReadable: true);
		GetComponent<MeshFilter>().sharedMesh = mesh;
		GetComponent<MeshRenderer>().sharedMaterials = materials;
		UpdateSkyFill();
		vertices.Clear();
		List<int>[] array2 = indices;
		for (int j = 0; j < array2.Length; j++)
		{
			array2[j].Clear();
		}
	}

	private void LateUpdate()
	{
		if (!(Time.unscaledTime < nextFillUpdate) && materials != null)
		{
			nextFillUpdate = Time.unscaledTime + 0.33f;
			UpdateSkyFill();
		}
	}

	private void UpdateSkyFill()
	{
		Color ambientLight = RenderSettings.ambientLight;
		if (ambientLight == lastAmbient)
		{
			return;
		}
		lastAmbient = ambientLight;
		float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.105f, 0.235f, ambientLight.maxColorComponent));
		float num = Mathf.Lerp(0.035f, 0.47f, t);
		for (int i = 0; i < materials.Length; i++)
		{
			if (i != 7 && i != 8 && i != 9)
			{
				Material material = materials[i];
				Color color = Color.Lerp(Color.white, ambientLight / Mathf.Max(0.001f, ambientLight.maxColorComponent), 0.28f);
				Color value = material.color * color * num;
				if (material.HasProperty("_Emission"))
				{
					material.SetColor("_Emission", value);
				}
				else if (material.HasProperty("_EmissionColor"))
				{
					material.EnableKeyword("_EMISSION");
					material.SetColor("_EmissionColor", value);
				}
			}
		}
	}

	private void OnDestroy()
	{
		if ((bool)mesh)
		{
			UnityEngine.Object.Destroy(mesh);
		}
		if (materials == null)
		{
			return;
		}
		Material[] array = materials;
		foreach (Material material in array)
		{
			if ((bool)material)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
	}
}
