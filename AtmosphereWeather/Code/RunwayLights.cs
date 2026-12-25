using System.Collections.Generic;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class RunwayLights
{
	private struct Lamp
	{
		public Vector3 Position;

		public bool Green;
	}

	private sealed class Group
	{
		public Vector3[] Offsets;

		private Mesh full;

		private Mesh reduced;

		public Mesh Model(RunwayFixture fixture, bool distant)
		{
			if (distant)
			{
				if (!reduced)
				{
					return reduced = fixture.Batch(Offsets, simplify: true);
				}
				return reduced;
			}
			if (!full)
			{
				return full = fixture.Batch(Offsets, simplify: false);
			}
			return full;
		}

		public void Release()
		{
			if ((bool)full)
			{
				Object.Destroy(full);
			}
			if ((bool)reduced)
			{
				Object.Destroy(reduced);
			}
		}
	}

	private sealed class Section
	{
		public Lamp[] Lamps;

		public Group Group;

		public Vector3 Center;

		public float Radius;
	}

	private sealed class Layout
	{
		public int Count;

		public float Radius;

		public readonly List<Section> Sections = new List<Section>();

		public readonly Dictionary<int, Group> Groups = new Dictionary<int, Group>();
	}

	private const float FixtureDiameter = 0.66f;

	private const float PavementInset = 0.33f;

	private readonly Dictionary<Vector3, Layout> layouts = new Dictionary<Vector3, Layout>();

	private readonly Dictionary<RunwayGenerator, RunwayOptics> optics = new Dictionary<RunwayGenerator, RunwayOptics>();

	private readonly List<RunwayGenerator> expired = new List<RunwayGenerator>();

	private readonly MaterialPropertyBlock filtered = new MaterialPropertyBlock();

	internal readonly RunwayPointLights Points = new RunwayPointLights();

	private static readonly Color32 Edge = new Color32(byte.MaxValue, 241, 214, byte.MaxValue);

	private static readonly Color32 Threshold = new Color32(74, byte.MaxValue, 134, byte.MaxValue);

	private Texture2D opticalAtlas;

	private RunwayFixture fixture;

	internal static float PrismWeight(float metres, float pixels)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.Min(Mathf.InverseLerp(850f, 1350f, metres), Mathf.InverseLerp(0.85f, 0.47f, pixels)));
	}

	internal void Draw(RunwayGenerator strip, Camera camera, Material opticalMaterial, float darkness)
	{
		if (!opticalMaterial)
		{
			return;
		}
		Vector2 runwaySize = strip.runwaySize;
		Vector3 key = new Vector3(runwaySize.x, runwaySize.y, strip.outlineSize);
		if (!layouts.TryGetValue(key, out var value))
		{
			layouts.Add(key, value = Build(runwaySize, strip.outlineSize));
		}
		Transform transform = strip.transform;
		Matrix4x4 localToWorldMatrix = transform.localToWorldMatrix;
		float num = (strip.plane ? Mathf.Lerp(0.005f, 0.1f, Vector3.Distance(strip.plane.position, transform.position) / 1500f) : 0.005f);
		localToWorldMatrix.m13 += num;
		Vector3 position = camera.transform.position;
		Vector3 forward = camera.transform.forward;
		Vector3 lossyScale = transform.lossyScale;
		float largest = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
		Matrix4x4 projectionMatrix = camera.projectionMatrix;
		float focal = Mathf.Max(0.001f, 0.5f * Mathf.Max(Mathf.Abs(projectionMatrix.m11) * (float)camera.pixelHeight, Mathf.Abs(projectionMatrix.m00) * (float)camera.pixelWidth));
		bool ortho = camera.orthographic;
		float num2 = Vector3.Dot(transform.position - position, forward);
		float num3 = value.Radius * largest;
		if (num2 + num3 < camera.nearClipPlane || num2 - num3 > camera.farClipPlane || (darkness <= 0.001f && Pixels(num2 - num3) < 0.85f))
		{
			return;
		}
		if (fixture == null)
		{
			Shader shader = Shader.Find("Legacy Shaders/VertexLit");
			Shader shader2 = Shader.Find("Standard");
			if (!shader2 || !shader2.isSupported)
			{
				shader2 = shader;
			}
			fixture = new RunwayFixture(shader2, shader);
		}
		Vector3 right = transform.InverseTransformVector(camera.transform.right);
		Vector3 up = transform.InverseTransformVector(camera.transform.up);
		Vector3 vector = transform.InverseTransformPoint(position - Vector3.up * num);
		optics.TryGetValue(strip, out var value2);
		if (value2 != null && value2.Capacity != value.Count)
		{
			value2.Release();
			optics.Remove(strip);
			value2 = null;
		}
		value2?.Begin();
		foreach (Section section in value.Sections)
		{
			Vector3 lhs = localToWorldMatrix.MultiplyPoint3x4(section.Center) - position;
			num2 = Vector3.Dot(lhs, forward);
			num3 = section.Radius * largest;
			if (num2 + num3 < camera.nearClipPlane || num2 - num3 > camera.farClipPlane)
			{
				continue;
			}
			float num4 = Mathf.Max(0f, lhs.magnitude - num3);
			float num5 = Pixels(num2 - num3);
			bool green = section.Lamps[0].Green;
			if (num5 > 0.85f)
			{
				Mesh mesh = section.Group.Model(fixture, num5 < 8f);
				Matrix4x4 frame = localToWorldMatrix * Matrix4x4.Translate(section.Lamps[0].Position);
				fixture.DrawBody(mesh, frame, strip.gameObject.layer, camera, green, !Plugin.LowQuality && num4 < 40f && num5 > 9f);
				if (darkness <= 0.001f)
				{
					fixture.DrawGlass(mesh, frame, strip.gameObject.layer, camera, green, 0f);
				}
			}
			if (darkness <= 0.001f)
			{
				continue;
			}
			Lamp[] lamps = section.Lamps;
			for (int i = 0; i < lamps.Length; i++)
			{
				Lamp lamp = lamps[i];
				Vector3 vector2 = lamp.Position + fixture.OpticalCenter;
				Vector3 vector3 = localToWorldMatrix.MultiplyPoint3x4(vector2);
				float num6 = Vector3.Dot(vector3 - position, forward);
				float num7 = darkness * Plugin.Instance.Visuals.Transmission(num6);
				if (num4 < Points.Reach)
				{
					Points.Offer(vector3, position, green, fixture.LightRange * largest, fixture.LightIntensity * num7);
				}
				if (num6 <= camera.nearClipPlane || num6 > camera.farClipPlane)
				{
					continue;
				}
				float num8 = Pixels(num6);
				float value3 = 0.08787878f * num8;
				Vector3 vector4 = vector - vector2;
				float num9 = Mathf.Abs(vector4.normalized.y);
				float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.4f, 0.8f, value3));
				float b = 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.85f, num9));
				float num10 = Mathf.Max(a, b);
				if (num10 < 1f)
				{
					fixture.DrawGlass(fixture.Single, localToWorldMatrix * Matrix4x4.Translate(lamp.Position), strip.gameObject.layer, camera, green, num7 * (1f - num10));
				}
				if (num10 <= 0f || num7 <= 0.001f)
				{
					continue;
				}
				if (value2 == null)
				{
					optics.Add(strip, value2 = new RunwayOptics(value.Count, value.Radius));
					if (!opticalAtlas)
					{
						opticalAtlas = RunwayOptics.MakeAtlas();
						filtered.SetTexture("_MainTex", opticalAtlas);
						filtered.SetColor("_Color", Color.white);
					}
				}
				float metresPerPixel = (ortho ? 1f : num6) / focal;
				vector4.y = 0f;
				Vector3 vector5 = ((vector4.sqrMagnitude > 0.0001f) ? vector4.normalized : right.normalized);
				vector2 += vector5 * 0.12f + Vector3.up * Mathf.Lerp(0.015f, 0.037f, num9);
				float prism = PrismWeight((vector3 - position).magnitude, num8);
				value2.Add(vector2, green ? Threshold : Edge, right, up, metresPerPixel, num8, prism, num7 * num10);
			}
		}
		value2?.Draw(localToWorldMatrix, opticalMaterial, strip.gameObject.layer, camera, filtered);
		float Pixels(float z)
		{
			return 0.66f * largest * focal / (ortho ? 1f : Mathf.Max(0.01f, z));
		}
	}

	private static Layout Build(Vector2 size, float outlineSize)
	{
		Layout layout = new Layout();
		float num = Mathf.Max(0f, outlineSize) * 0.5f;
		float num2 = Mathf.Min(size.x * 0.5f + 2f, Mathf.Max(0f, size.x * 0.5f + num - 0.33f));
		float num3 = size.y * 0.5f + Mathf.Max(0f, num - 0.33f);
		int num4 = Mathf.Max(2, Mathf.CeilToInt(size.y / 38f));
		int[] array = new int[2] { -1, 1 };
		foreach (int num5 in array)
		{
			List<Lamp> list = new List<Lamp>();
			for (int j = 1; j < num4; j++)
			{
				list.Add(new Lamp
				{
					Position = new Vector3((float)num5 * num2, 0f, ((float)j / (float)num4 - 0.5f) * size.y)
				});
				if (list.Count == 3 || j == num4 - 1)
				{
					AddSection(list);
				}
			}
			for (int k = 0; k < 6; k++)
			{
				list.Add(new Lamp
				{
					Position = new Vector3(Mathf.Lerp(0f - num2, num2, (float)k / 5f), 0f, (float)num5 * num3),
					Green = true
				});
			}
			AddSection(list);
		}
		return layout;
		void AddSection(List<Lamp> lamps)
		{
			Section section = new Section
			{
				Lamps = lamps.ToArray()
			};
			foreach (Lamp lamp in lamps)
			{
				section.Center += lamp.Position;
			}
			section.Center /= (float)lamps.Count;
			foreach (Lamp lamp2 in lamps)
			{
				section.Radius = Mathf.Max(section.Radius, (lamp2.Position - section.Center).magnitude + 1f);
				Layout layout2 = layout;
				float radius = layout.Radius;
				Vector3 position = lamp2.Position;
				layout2.Radius = Mathf.Max(radius, position.magnitude + 1f);
			}
			int key = (lamps[0].Green ? (-lamps.Count) : lamps.Count);
			if (!layout.Groups.TryGetValue(key, out section.Group))
			{
				Vector3[] array2 = new Vector3[lamps.Count];
				for (int l = 0; l < array2.Length; l++)
				{
					array2[l] = lamps[l].Position - lamps[0].Position;
				}
				Dictionary<int, Group> groups = layout.Groups;
				Group obj = new Group
				{
					Offsets = array2
				};
				Group value = obj;
				section.Group = obj;
				groups.Add(key, value);
			}
			layout.Count += lamps.Count;
			layout.Sections.Add(section);
			lamps.Clear();
		}
	}

	internal void Prune()
	{
		expired.Clear();
		foreach (KeyValuePair<RunwayGenerator, RunwayOptics> optic in optics)
		{
			if (!optic.Key || !optic.Key.isActiveAndEnabled)
			{
				expired.Add(optic.Key);
			}
		}
		foreach (RunwayGenerator item in expired)
		{
			optics[item].Release();
			optics.Remove(item);
		}
	}

	internal void Dispose()
	{
		foreach (Layout value in layouts.Values)
		{
			foreach (Group value2 in value.Groups.Values)
			{
				value2.Release();
			}
		}
		layouts.Clear();
		foreach (RunwayOptics value3 in optics.Values)
		{
			value3.Release();
		}
		optics.Clear();
		expired.Clear();
		Points.Dispose();
		fixture?.Dispose();
		fixture = null;
		if ((bool)opticalAtlas)
		{
			Object.Destroy(opticalAtlas);
		}
		opticalAtlas = null;
		filtered.Clear();
	}
}
