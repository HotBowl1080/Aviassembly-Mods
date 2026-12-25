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
		Stand,
		Safety,
		Teal,
		Ivory,
		Timber
	}

	private readonly List<Vector3> vertices = new List<Vector3>();

	private readonly List<int>[] indices = new List<int>[14];

	private readonly List<Mesh> meshes = new List<Mesh>();

	private Material[] materials;

	private GameObject closedShutter;

	private GameObject raisedShutter;

	private GameObject roadCrew;

	private GameObject outboundPower;

	private float nextFillUpdate;

	private Color lastAmbient = Color.clear;

	private void BuildEquipment()
	{
		Shutter(0f);
		closedShutter = EquipmentMesh("Closed workshop shutter");
		Shutter(2.65f);
		raisedShutter = EquipmentMesh("Raised workshop shutter");
		Barricade();
		Compactor();
		roadCrew = EquipmentMesh("Road crew barricade and twin drum roller");
		GeneratorPallet();
		outboundPower = EquipmentMesh("Outbound Field Power Unit");
	}

	private GameObject EquipmentMesh(string label)
	{
		GameObject gameObject = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.layer = base.gameObject.layer;
		gameObject.transform.SetParent(transform, worldPositionStays: false);
		FinishMesh(gameObject, label);
		return gameObject;
	}

	private void UpdateDispatch()
	{
		bool flag = CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair);
		bool visible = !flag && OpeningAirfields.QuakeDamageActive;
		bool visible2 = flag && RegionalRecovery.Available && RegionalRecovery.Pending == 0 && !RegionalRecovery.HasCargo(0);
		Show(closedShutter, !flag);
		Show(raisedShutter, flag);
		Show(roadCrew, visible);
		Show(outboundPower, visible2);
	}

	private static void Show(GameObject item, bool visible)
	{
		if (item.activeSelf != visible)
		{
			item.SetActive(visible);
		}
	}

	private void Shutter(float opening)
	{
		Box(Finish.Door, -7.36f, (opening + 3.97f) * 0.5f, 3.15f, 0.09f, 3.97f - opening, 7.43f);
		for (int i = 1; i < 9; i++)
		{
			float num = opening + 0.46f * (float)i;
			if (num < 3.97f)
			{
				Box(Finish.Metal, -7.42f, num, 3.15f, 0.035f, 0.045f, 7.37f);
			}
		}
		if (opening == 0f)
		{
			for (int j = 0; j < 4; j++)
			{
				Box(Finish.Glass, -7.44f, 2.72f, 0.59f + (float)j * 1.68f, 0.045f, 0.59f, 1.41f);
			}
		}
		Box(Finish.Metal, -7.42f, opening + 0.09f, 3.15f, 0.09f, 0.15f, 7.4f);
	}

	private void Barricade()
	{
		for (int i = -1; i <= 1; i += 2)
		{
			float z = 1.48f + (float)i * 1.69f;
			Box(Finish.Sign, -12f, 0.28f, z, 1.03f, 0.2f, 0.32f);
			Box(Finish.Metal, -12f, 0.99f, z, 0.16f, 1.62f, 0.16f);
		}
		Box(Finish.Safety, -12f, 1.55f, 1.48f, 0.19f, 0.61f, 4.58f);
		Box(Finish.Safety, -12f, 0.87f, 1.48f, 0.15f, 0.22f, 4.34f);
		for (int j = 0; j < 5; j++)
		{
			float num = -0.46000004f + (float)j * 0.78f;
			Panel(Finish.Ivory, -12.098f, 1.25f, 1.85f, num, num + 0.34f, 0.46f);
		}
	}

	private void Compactor()
	{
		for (int i = -1; i <= 1; i += 2)
		{
			float z = 5.35f + (float)i * 0.81f;
			Roller(Finish.Metal, -10.31f, 0.7f, z, 1.62f, 0.51f);
			Roller(Finish.Sign, -11.14f, 0.7f, z, 0.06f, 0.34f);
			Roller(Finish.Stripe, -11.190001f, 0.7f, z, 0.06f, 0.19f);
		}
		Box(Finish.Sign, -10.31f, 1.11f, 5.35f, 1.62f, 0.32f, 2.62f);
		Box(Finish.Safety, -10.31f, 1.48f, 5.45f, 1.46f, 0.64f, 1.98f);
		Box(Finish.Metal, -10.31f, 1.84f, 5.66f, 1.24f, 0.12f, 1.41f);
		for (int j = 0; j < 5; j++)
		{
			Box(Finish.Sign, -11.05f, 1.53f, 4.77f + (float)j * 0.22f, 0.035f, 0.27f, 0.1f);
		}
		for (int k = -1; k <= 1; k += 2)
		{
			Vector3 vector = new Vector3(-10.31f + (float)k * 0.54f, 1.32f, 6.37f);
			Beam(vector, vector + new Vector3(0f, 0.76f, 1.08f), 0.13f);
		}
		Box(Finish.Sign, -10.31f, 2.08f, 7.45f, 1.25f, 0.18f, 0.18f);
	}

	private void Roller(Finish finish, float x, float y, float z, float span, float radius)
	{
		Vector3 vector = new Vector3(x - span * 0.5f, y, z);
		Vector3 vector2 = new Vector3(x + span * 0.5f, y, z);
		for (int i = 0; i < 12; i++)
		{
			float f = (float)i * MathF.PI / 6f;
			float f2 = (float)(i + 1) * MathF.PI / 6f;
			Vector3 vector3 = new Vector3(0f, Mathf.Cos(f) * radius, Mathf.Sin(f) * radius);
			Vector3 vector4 = new Vector3(0f, Mathf.Cos(f2) * radius, Mathf.Sin(f2) * radius);
			Quad(finish, vector + vector3, vector + vector4, vector2 + vector4, vector2 + vector3);
			Triangle(finish, vector, vector + vector4, vector + vector3, flip: false);
			Triangle(finish, vector2, vector2 + vector3, vector2 + vector4, flip: false);
		}
	}

	private void Beam(Vector3 a, Vector3 b, float width)
	{
		Vector3 normalized = (b - a).normalized;
		Vector3 vector = Vector3.right * (0.5f * width);
		Vector3 vector2 = Vector3.Cross(normalized, Vector3.right) * (0.5f * width);
		Quad(Finish.Sign, a - vector - vector2, a + vector - vector2, b + vector - vector2, b - vector - vector2);
		Quad(Finish.Sign, a + vector + vector2, a - vector + vector2, b - vector + vector2, b + vector + vector2);
		Quad(Finish.Sign, a - vector + vector2, a - vector - vector2, b - vector - vector2, b - vector + vector2);
		Quad(Finish.Sign, a + vector - vector2, a + vector + vector2, b + vector + vector2, b + vector - vector2);
	}

	private void GeneratorPallet()
	{
		for (int i = -1; i <= 1; i++)
		{
			Box(Finish.Timber, -10.31f, 0.32f, 3.51f + (float)i * 2.07f, 2.61f, 0.28f, 0.37f);
		}
		for (int j = -2; j <= 2; j++)
		{
			Box(Finish.Timber, -10.31f + (float)j * 0.53f, 0.53f, 3.51f, 0.47f, 0.16f, 5.05f);
		}
		Box(Finish.Sign, -10.31f, 0.76f, 3.51f, 2.38f, 0.33f, 4.73f);
		Box(Finish.Teal, -10.31f, 1.55f, 3.51f, 2.2f, 1.31f, 4.54f);
		Box(Finish.Ivory, -10.31f, 2.24f, 3.51f, 2.26f, 0.13f, 4.64f);
		for (int k = 0; k < 5; k++)
		{
			Box(Finish.Sign, -11.43f, 1.16f + 0.17f * (float)k, 4.8f, 0.048f, 0.092f, 1.22f);
		}
		Box(Finish.Sign, -11.440001f, 1.55f, 2.93f, 0.065f, 0.99f, 1.03f);
		float x = -11.4800005f;
		Vector3 a = new Vector3(x, 1.97f, 3.12f);
		Vector3 b = new Vector3(x, 1.55f, 2.69f);
		Vector3 c = new Vector3(x, 1.55f, 3.05f);
		Triangle(Finish.Ivory, a, b, c, flip: false);
		Triangle(Finish.Ivory, new Vector3(x, 1.14f, 2.77f), new Vector3(x, 1.6f, 3.27f), new Vector3(x, 1.6f, 2.9f), flip: false);
		float[] array = new float[2] { -1.61f, 0.36f };
		foreach (float num in array)
		{
			Box(Finish.Stripe, -10.31f, 2.335f, 3.51f + num, 2.38f, 0.06f, 0.14f);
			for (int m = -1; m <= 1; m += 2)
			{
				Box(Finish.Stripe, -10.31f + (float)m * 1.16f, 1.43f, 3.51f + num, 0.08f, 1.79f, 0.14f);
			}
		}
		Box(Finish.Metal, -10.31f, 2.5f, 4.47f, 0.985f, 0.39f, 0.12f);
		Box(Finish.Sign, -10.31f, 2.72f, 4.47f, 1f, 0.12f, 0.16f);
	}

	private void Panel(Finish finish, float x, float bottom, float top, float a, float b, float rake)
	{
		Quad(finish, new Vector3(x, bottom, a), new Vector3(x, bottom, b), new Vector3(x, top, b + rake), new Vector3(x, top, a + rake));
	}

	internal static void Build(Transform surface, Vector3 foundation, float runwayEdge)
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
		windServiceWorkshop.PaintApron(surface.GetComponent<TireSurface>(), runwayEdge, foundation);
		windServiceWorkshop.MakeMaterials();
		windServiceWorkshop.FinishMesh(gameObject, "Wind maintenance workshop and service stand");
		windServiceWorkshop.BuildEquipment();
		windServiceWorkshop.UpdateDispatch();
		windServiceWorkshop.UpdateSkyFill();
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
		Box(Finish.Sign, -7.28f, 1.99f, 3.15f, 0.08f, 3.95f, 7.43f);
		Box(Finish.Plinth, -9.89f, -0.52f, 3.62f, 5.72f, 1.4f, 10.1f);
		Box(Finish.Metal, -7.12f, 1.32f, -3.75f, 0.24f, 2.58f, 1.48f);
		Box(Finish.Glass, -7.26f, 1.76f, -3.75f, 0.04f, 0.84f, 1.03f);
		Box(Finish.Metal, -7.14f, 2.22f, -7.55f, 0.18f, 1.66f, 4.52f);
		for (int l = 0; l < 3; l++)
		{
			Box(Finish.Glass, -7.25f, 2.22f, -8.95f + (float)l * 1.4f, 0.06f, 1.38f, 1.24f);
		}
		Box(Finish.Metal, -7.73f, 3.24f, -6.26f, 1.54f, 0.19f, 7.5f);
		Box(Finish.Sign, -7.62f, 4.88f, 2.88f, 0.3f, 1.66f, 10.1f);
		Word(new Vector3(-7.79f, 4.89f, 2.88f), Vector3.back, 0.183f);
		for (int m = -1; m <= 1; m += 2)
		{
			Box(Finish.Sign, 0f, 5.52f, (float)m * 11.1f, 6.46f, 1.05f, 0.15f);
			Word(new Vector3(0f, 5.52f, (float)m * 11.19f), (m > 0) ? Vector3.left : Vector3.right, 0.118f);
		}
		Box(Finish.Metal, -7.43f, 5.58f, 8.3f, 0.94f, 0.17f, 0.55f);
		Box(Finish.Metal, -7.78f, 5.89f, 8.3f, 0.22f, 0.62f, 0.22f);
		Box(Finish.Metal, -7.78f, 6.22f, 8.3f, 0.85f, 0.13f, 0.85f);
		for (int n = 0; n < 8; n++)
		{
			float f = (float)n * MathF.PI / 4f;
			float f2 = (float)(n + 1) * MathF.PI / 4f;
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

	private void PaintApron(TireSurface apron, float runwayEdge, Vector3 foundation)
	{
		Vector3 bay = OpeningAirfields.ServiceOffset;
		for (int i = 0; i < 2; i++)
		{
			float num = runwayEdge + 5.25f + (float)i * 7f;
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
			if (apron.TryGetHeight(p, out var height))
			{
				v = new Vector3(p.x, height + 0.024f, p.y) - foundation;
				return true;
			}
			v = default;
			return false;
		}
		void Stroke(float x, float z, float endX, float endZ, float width)
		{
			Vector2 vector = new Vector2(x, z + bay.z);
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

	private void MakeMaterials()
	{
		Color[] array = new Color[14]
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
			new Color(0.92f, 0.68f, 0.23f),
			new Color(0.94f, 0.33f, 0.075f),
			new Color(0.18f, 0.53f, 0.5f),
			new Color(0.91f, 0.86f, 0.69f),
			new Color(0.51f, 0.36f, 0.21f)
		};
		Shader shader = Shader.Find("Legacy Shaders/VertexLit") ?? Shader.Find("Standard");
		Shader shader2 = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? shader;
		materials = new Material[array.Length];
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
		}
	}

	private void FinishMesh(GameObject model, string label)
	{
		List<Material> list = new List<Material>();
		for (int i = 0; i < materials.Length; i++)
		{
			if (indices[i].Count > 0)
			{
				list.Add(materials[i]);
			}
		}
		Mesh mesh = new Mesh
		{
			name = label,
			subMeshCount = list.Count
		};
		mesh.SetVertices(vertices);
		int num = 0;
		for (int j = 0; j < materials.Length; j++)
		{
			if (indices[j].Count > 0)
			{
				mesh.SetTriangles(indices[j], num++);
			}
		}
		mesh.RecalculateNormals();
		mesh.RecalculateBounds();
		mesh.UploadMeshData(markNoLongerReadable: true);
		meshes.Add(mesh);
		model.GetComponent<MeshFilter>().sharedMesh = mesh;
		model.GetComponent<MeshRenderer>().sharedMaterials = list.ToArray();
		vertices.Clear();
		List<int>[] array = indices;
		for (int k = 0; k < array.Length; k++)
		{
			array[k].Clear();
		}
	}

	private void LateUpdate()
	{
		if (!(Time.unscaledTime < nextFillUpdate) && materials != null)
		{
			nextFillUpdate = Time.unscaledTime + 0.33f;
			UpdateSkyFill();
			UpdateDispatch();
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
		foreach (Mesh mesh in meshes)
		{
			if ((bool)mesh)
			{
				UnityEngine.Object.Destroy(mesh);
			}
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
