using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestLightLayout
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

		public Mesh Model(ForestLightFixture fixture, bool distant)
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
		internal Vector3 Dimensions;

		internal int OpeningsRevision;

		public int Count;

		public readonly List<Section> Sections = new List<Section>();

		public readonly Dictionary<int, Group> Groups = new Dictionary<int, Group>();

		public float Radius;
	}

	private const float FixtureDiameter = 0.66f;

	private const float PavementInset = 0.33f;

	private readonly Dictionary<RunwayGenerator, Layout> layouts = new Dictionary<RunwayGenerator, Layout>();

	private readonly Dictionary<RunwayGenerator, ForestLensOptics> optics = new Dictionary<RunwayGenerator, ForestLensOptics>();

	private readonly MaterialPropertyBlock filtered = new MaterialPropertyBlock();

	private static readonly Color32 Edge = new Color32(byte.MaxValue, 241, 214, byte.MaxValue);

	private static readonly Color32 Threshold = new Color32(74, byte.MaxValue, 134, byte.MaxValue);

	private Texture2D opticalAtlas;

	private ForestLightFixture fixture;

	private readonly Plane[] frustum = new Plane[6];

	private Camera viewCamera;

	private int viewFrame = -1;

	private Vector3 eye;

	private Vector3 forward;

	private float focal;

	private float nearClip;

	private float farClip;

	private bool ortho;

	private void RefreshView(Camera camera)
	{
		if (!(viewCamera == camera) || viewFrame != Time.frameCount)
		{
			viewCamera = camera;
			viewFrame = Time.frameCount;
			Transform transform = camera.transform;
			eye = transform.position;
			forward = transform.forward;
			nearClip = camera.nearClipPlane;
			farClip = camera.farClipPlane;
			Matrix4x4 projectionMatrix = camera.projectionMatrix;
			focal = Mathf.Max(0.001f, 0.5f * Mathf.Max(Mathf.Abs(projectionMatrix.m11) * (float)camera.pixelHeight, Mathf.Abs(projectionMatrix.m00) * (float)camera.pixelWidth));
			ortho = camera.orthographic;
			GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix, frustum);
		}
	}

	private bool MayBeVisible(Vector3 center, Vector3 delta, float depth, float radius)
	{
		if (depth + radius < nearClip || depth - radius > farClip)
		{
			return false;
		}
		if (delta.sqrMagnitude <= (radius + 40f) * (radius + 40f))
		{
			return true;
		}
		float num = 0.8f + 4.3f * (ortho ? 1f : Mathf.Max(nearClip, depth + radius)) / focal;
		Plane[] array = frustum;
		foreach (Plane plane in array)
		{
			if (plane.GetDistanceToPoint(center) < 0f - radius - num)
			{
				return false;
			}
		}
		return true;
	}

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
		RefreshView(camera);
		Transform transform = strip.transform;
		Vector3 position = transform.position;
		Vector2 runwaySize = strip.runwaySize;
		float outlineSize = strip.outlineSize;
		Vector3 lossyScale = transform.lossyScale;
		float largest = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
		Vector3 vector = position - eye;
		float num = Vector3.Dot(vector, forward);
		float num2 = ((runwaySize + Vector2.one * Mathf.Max(0f, outlineSize)).magnitude * 0.5f + 2f) * largest;
		if (!MayBeVisible(position, vector, num, num2))
		{
			return;
		}
		float daylight = 1f - darkness;
		if (!ForestRunwayLighting.Allowed(strip))
		{
			darkness = 0f;
		}
		if (darkness <= 0.001f && Pixels(num - num2) < 0.85f)
		{
			return;
		}
		Vector3 vector2 = new Vector3(runwaySize.x, runwaySize.y, outlineSize);
		ForestLightOpenings forestLightOpenings = ForestRunwayLighting.OpeningsFor(strip);
		int num3 = forestLightOpenings?.Revision ?? 0;
		if (!layouts.TryGetValue(strip, out var value) || value.Dimensions != vector2 || value.OpeningsRevision != num3)
		{
			Release(strip);
			layouts.Add(strip, value = Build(strip, vector2, forestLightOpenings, num3));
		}
		Matrix4x4 localToWorldMatrix = transform.localToWorldMatrix;
		float num4 = (strip.plane ? Mathf.Lerp(0.005f, 0.1f, Vector3.Distance(strip.plane.position, position) / 1500f) : 0.005f);
		localToWorldMatrix.m13 += num4;
		if (fixture == null)
		{
			Shader shader = Shader.Find("Legacy Shaders/VertexLit");
			Shader shader2 = Shader.Find("Standard");
			if (!shader2 || !shader2.isSupported)
			{
				shader2 = shader;
			}
			fixture = new ForestLightFixture(shader2, shader);
		}
		Vector3 right = transform.InverseTransformVector(camera.transform.right);
		Vector3 up = transform.InverseTransformVector(camera.transform.up);
		Vector3 vector3 = transform.InverseTransformPoint(eye - Vector3.up * num4);
		optics.TryGetValue(strip, out var value2);
		value2?.Begin();
		foreach (Section section in value.Sections)
		{
			Vector3 vector4 = localToWorldMatrix.MultiplyPoint3x4(section.Center);
			Vector3 vector5 = vector4 - eye;
			num = Vector3.Dot(vector5, forward);
			float num5 = section.Radius * largest;
			if (!MayBeVisible(vector4, vector5, num, num5))
			{
				continue;
			}
			float num6 = Mathf.Max(0f, vector5.magnitude - num5);
			float num7 = Pixels(num - num5);
			bool green = section.Lamps[0].Green;
			if (num7 > 0.85f)
			{
				Mesh mesh = section.Group.Model(fixture, num7 < 8f);
				Matrix4x4 frame = localToWorldMatrix * Matrix4x4.Translate(section.Lamps[0].Position);
				fixture.DrawBody(mesh, frame, strip.gameObject.layer, camera, green, num6 < 40f && num7 > 9f, daylight);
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
				Vector3 vector6 = lamp.Position + fixture.OpticalCenter;
				Vector3 vector7 = localToWorldMatrix.MultiplyPoint3x4(vector6);
				float num8 = Vector3.Dot(vector7 - eye, forward);
				float num9 = darkness;
				if (num8 <= nearClip || num8 > farClip)
				{
					continue;
				}
				float num10 = Pixels(num8);
				float value3 = 0.08787878f * num10;
				Vector3 vector8 = vector3 - vector6;
				float num11 = Mathf.Abs(vector8.normalized.y);
				float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.4f, 0.8f, value3));
				float b = 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.85f, num11));
				float num12 = Mathf.Max(a, b);
				if (num12 < 1f)
				{
					fixture.DrawGlass(fixture.Single, localToWorldMatrix * Matrix4x4.Translate(lamp.Position), strip.gameObject.layer, camera, green, num9 * (1f - num12));
				}
				if (num12 <= 0f || num9 <= 0.001f)
				{
					continue;
				}
				if (value2 == null)
				{
					optics.Add(strip, value2 = new ForestLensOptics(value.Count, value.Radius));
					if (!opticalAtlas)
					{
						opticalAtlas = ForestLensOptics.MakeAtlas();
						filtered.SetTexture("_MainTex", opticalAtlas);
						filtered.SetColor("_Color", Color.white);
					}
				}
				float metresPerPixel = (ortho ? 1f : num8) / focal;
				vector8.y = 0f;
				Vector3 vector9 = ((vector8.sqrMagnitude > 0.0001f) ? vector8.normalized : right.normalized);
				vector6 += vector9 * 0.12f + Vector3.up * Mathf.Lerp(0.015f, 0.037f, num11);
				float prism = PrismWeight((vector7 - eye).magnitude, num10);
				value2.Add(vector6, green ? Threshold : Edge, right, up, metresPerPixel, num10, prism, num9 * num12);
			}
		}
		value2?.Draw(localToWorldMatrix, opticalMaterial, strip.gameObject.layer, camera, filtered);
		float Pixels(float z)
		{
			return 0.66f * largest * focal / (ortho ? 1f : Mathf.Max(0.01f, z));
		}
	}

	private static Layout Build(RunwayGenerator strip, Vector3 dimensions, ForestLightOpenings openings, int revision)
	{
		Layout layout = new Layout
		{
			Dimensions = dimensions,
			OpeningsRevision = revision
		};
		Vector2 runwaySize = strip.runwaySize;
		float num = Mathf.Max(0f, strip.outlineSize) * 0.5f;
		float num2 = Mathf.Min(runwaySize.x * 0.5f + 2f, Mathf.Max(0f, runwaySize.x * 0.5f + num - 0.33f));
		float num3 = runwaySize.y * 0.5f + Mathf.Max(0f, num - 0.33f);
		int num4 = Mathf.Max(2, Mathf.CeilToInt(runwaySize.y / 38f));
		int[] array = new int[2] { -1, 1 };
		foreach (int num5 in array)
		{
			List<Lamp> list = new List<Lamp>();
			for (int j = 1; j < num4; j++)
			{
				Vector3 vector = new Vector3((float)num5 * num2, 0f, ((float)j / (float)num4 - 0.5f) * runwaySize.y);
				if (openings != null && openings.Blocks(vector))
				{
					AddSection(list);
					continue;
				}
				list.Add(new Lamp
				{
					Position = vector
				});
				if (list.Count == 3)
				{
					AddSection(list);
				}
			}
			AddSection(list);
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
			if (lamps.Count != 0)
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
	}

	internal void Release(RunwayGenerator strip)
	{
		if (layouts.TryGetValue(strip, out var value))
		{
			foreach (Group value3 in value.Groups.Values)
			{
				value3.Release();
			}
			layouts.Remove(strip);
		}
		if (optics.TryGetValue(strip, out var value2))
		{
			value2.Release();
			optics.Remove(strip);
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
		foreach (ForestLensOptics value3 in optics.Values)
		{
			value3.Release();
		}
		optics.Clear();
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
