using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachLights : IDisposable
{
	private sealed class EndModel
	{
		internal RunwayGenerator Owner;

		internal Matrix4x4 Frame;

		internal Vector2 Size;

		internal float OuterEdge;

		internal bool Full;

		internal float AimingPoint;

		internal float PapiEdge;

		internal float SurveyAfter;

		internal int PapiSide;

		internal Mesh Mesh;

		internal float[] RowHeight;
	}

	private struct Obstacle
	{
		internal Bounds World;

		internal Bounds Local;

		internal Matrix4x4 ToLocal;

		internal bool Blocks(Vector3 start, Vector3 end, Ray ray, float distance)
		{
			if (!World.Contains(start) && (!World.IntersectRay(ray, out var distance2) || distance2 >= distance))
			{
				return false;
			}
			Vector3 vector = ToLocal.MultiplyPoint3x4(start);
			Vector3 vector2 = ToLocal.MultiplyPoint3x4(end) - vector;
			if (!Local.Contains(vector))
			{
				if (Local.IntersectRay(new Ray(vector, vector2.normalized), out distance2))
				{
					return distance2 < vector2.magnitude;
				}
				return false;
			}
			return true;
		}
	}

	private const float Station = 60.96f;

	private RunwayGenerator[] strips;

	private float refreshAt;

	private Mesh threshold;

	private Mesh lamp;

	private Material material;

	private Material fogLenses;

	private Mesh fogBar;

	private Mesh fogCross;

	private readonly MaterialPropertyBlock fogTint = new MaterialPropertyBlock();

	private MaterialPropertyBlock white;

	private MaterialPropertyBlock green;

	private MaterialPropertyBlock red;

	private MaterialPropertyBlock steel;

	private MaterialPropertyBlock housing;

	private MaterialPropertyBlock cabinet;

	private MaterialPropertyBlock supports;

	private readonly Dictionary<long, EndModel> fixtures = new Dictionary<long, EndModel>();

	private readonly List<long> expired = new List<long>();

	private readonly List<MeshRenderer> scenery = new List<MeshRenderer>();

	private readonly List<Obstacle> obstacles = new List<Obstacle>();

	private static readonly float[] shoulderOffsets = new float[7] { 0f, 5f, -4f, 12f, 20f, 30f, 42f };

	private bool missingShader;

	private static readonly float[] sightDistances = new float[2] { 140f, 450f };

	private float fogStrength;

	private float lensVisibility;

	internal float AimFor(ArrivalEnd end)
	{
		return RunwayGlide.Aim(end.Size.y);
	}

	internal void Draw(Camera camera, Vector3 aircraft)
	{
		if (missingShader)
		{
			return;
		}
		fogStrength = (Plugin.Instance?.Visuals?.LowVisibility).GetValueOrDefault();
		float num = 1f - (Plugin.Instance?.Clock?.Daylight ?? 1f);
		lensVisibility = Mathf.Max(Mathf.Clamp01(fogStrength * 2f), num * 0.9f);
		if (strips == null || Time.unscaledTime >= refreshAt)
		{
			strips = UnityEngine.Object.FindObjectsByType<RunwayGenerator>(FindObjectsSortMode.None);
			refreshAt = Time.unscaledTime + 2f;
			expired.Clear();
			foreach (KeyValuePair<long, EndModel> fixture in fixtures)
			{
				if (!fixture.Value.Owner)
				{
					expired.Add(fixture.Key);
				}
			}
			foreach (long item in expired)
			{
				UnityEngine.Object.Destroy(fixtures[item].Mesh);
				fixtures.Remove(item);
			}
		}
		RunwayGenerator[] array = strips;
		foreach (RunwayGenerator runwayGenerator in array)
		{
			if (!runwayGenerator || !runwayGenerator.isActiveAndEnabled)
			{
				continue;
			}
			Vector2 runwaySize = runwayGenerator.runwaySize;
			if (!(runwaySize.x > 0f) || !(runwaySize.y > 0f))
			{
				continue;
			}
			float num2 = Mathf.Min(camera.farClipPlane + 731.52f, 3800f) + runwaySize.y * 0.5f;
			if (!((camera.transform.position - runwayGenerator.transform.position).sqrMagnitude > num2 * num2))
			{
				if (!material && !Initialize())
				{
					break;
				}
				DrawEnd(runwayGenerator, 1, camera, aircraft);
				DrawEnd(runwayGenerator, -1, camera, aircraft);
			}
		}
	}

	private void DrawEnd(RunwayGenerator strip, int direction, Camera camera, Vector3 aircraft)
	{
		Vector2 runwaySize = strip.runwaySize;
		Matrix4x4 matrix4x = strip.transform.localToWorldMatrix * Matrix4x4.TRS(Vector3.back * ((float)direction * runwaySize.y * 0.5f), (direction == 1) ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), Vector3.one);
		Vector3 viewer = matrix4x.inverse.MultiplyPoint3x4(camera.transform.position);
		float num = (runwaySize.x + Mathf.Max(0f, strip.outlineSize)) * 0.5f;
		bool flag = ApproachZones.Sequenced(matrix4x.MultiplyPoint3x4(Vector3.zero), strip.transform.forward * direction, direction);
		int layer = strip.gameObject.layer;
		long key = (long)strip.GetInstanceID() * 2L + ((direction == 1) ? 1 : 0);
		fixtures.TryGetValue(key, out var value);
		bool flag2 = value == null || value.Owner != strip || value.Size != runwaySize || value.OuterEdge != num || value.Full != flag || value.Frame != matrix4x;
		if (flag2 || Time.unscaledTime >= value.SurveyAfter)
		{
			float num2 = RunwayGlide.Aim(runwaySize.y);
			ChoosePapiSite(strip, matrix4x, num, num2, out var papiEdge, out var side);
			if (flag2 || papiEdge != value.PapiEdge || side != value.PapiSide)
			{
				if (value != null)
				{
					UnityEngine.Object.Destroy(value.Mesh);
				}
				ApproachFixtures approachFixtures = new ApproachFixtures(matrix4x, runwaySize, num, flag, num2, side, papiEdge);
				value = new EndModel
				{
					Owner = strip,
					Size = runwaySize,
					OuterEdge = num,
					Frame = matrix4x,
					Full = flag,
					AimingPoint = num2,
					PapiEdge = papiEdge,
					PapiSide = side,
					Mesh = approachFixtures.Model,
					RowHeight = approachFixtures.RowHeight
				};
				fixtures[key] = value;
			}
			value.SurveyAfter = Time.unscaledTime + (flag2 ? 2f : 12f);
		}
		float aimingPoint = value.AimingPoint;
		Graphics.DrawMesh(value.Mesh, matrix4x, material, layer, camera, 0, steel, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		Graphics.DrawMesh(value.Mesh, matrix4x, material, layer, camera, 1, housing, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		if (value.PapiSide != 0)
		{
			Graphics.DrawMesh(value.Mesh, matrix4x, material, layer, camera, 2, cabinet, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
			Graphics.DrawMesh(value.Mesh, matrix4x, material, layer, camera, 3, supports, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		}
		bool flag3 = viewer.z < 0f;
		Quaternion q = (flag3 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f));
		float z = (flag3 ? (-0.205f) : 0.205f);
		float num3 = ApproachFixtures.EndInnerX(num) + 2.4f;
		for (int i = -1; i <= 1; i += 2)
		{
			Vector3 pos = new Vector3((float)i * num3, 0.39f, z);
			Submit(threshold, matrix4x * Matrix4x4.TRS(pos, q, Vector3.one), flag3 ? green : red, camera, layer);
		}
		if (viewer.z > aimingPoint || Mathf.Abs(viewer.x) > runwaySize.x + Mathf.Max(0f, 0f - viewer.z) * 1.4f)
		{
			return;
		}
		if (viewer.z < 0f)
		{
			for (int j = 1; j <= 7; j++)
			{
				float num4 = value.RowHeight[j];
				if (!float.IsNaN(num4))
				{
					Submit((j == 5) ? fogCross : fogBar, matrix4x * Matrix4x4.Translate(new Vector3(0f, num4, (float)(-j) * 60.96f)), white, camera, layer);
				}
			}
			int num5 = Mathf.FloorToInt(Mathf.Repeat(Time.time, 0.5f) * 20f);
			if (flag && num5 < 5 && !float.IsNaN(value.RowHeight[12 - num5]))
			{
				DrawLamp(matrix4x, new Vector3(0f, value.RowHeight[12 - num5], (float)(-(12 - num5)) * 60.96f), viewer, white, camera, layer);
			}
		}
		if (value.PapiSide == 0)
		{
			return;
		}
		Vector3 vector = matrix4x.inverse.MultiplyPoint3x4(aircraft);
		float num6 = aimingPoint - vector.z;
		if (!(num6 <= 0f) && !(Mathf.Abs(vector.x) > runwaySize.x * 0.5f + num6 * 0.22f))
		{
			int num7 = RunwayGlide.WhiteLights(vector.y, num6);
			for (int k = 0; k < 4; k++)
			{
				float x = ApproachFixtures.PapiX(value.PapiEdge, value.PapiSide, k);
				DrawLamp(position: new Vector3(x, 0.77f, aimingPoint - 0.031f), frame: matrix4x, viewer: viewer, color: (k < num7) ? white : red, camera: camera, layer: layer);
			}
		}
	}

	private void ChoosePapiSite(RunwayGenerator strip, Matrix4x4 frame, float edge, float aim, out float papiEdge, out int side)
	{
		Transform transform = strip.transform;
		Chunk componentInParent = strip.GetComponentInParent<Chunk>();
		if ((bool)componentInParent)
		{
			while ((bool)transform.parent && transform.parent != componentInParent.transform && transform != componentInParent.transform)
			{
				transform = transform.parent;
			}
		}
		transform.GetComponentsInChildren(includeInactive: false, scenery);
		obstacles.Clear();
		float y = frame.MultiplyPoint3x4(Vector3.zero).y;
		foreach (MeshRenderer item in scenery)
		{
			if (item.enabled)
			{
				Bounds bounds = item.bounds;
				if (!(bounds.max.y < y + 0.35f))
				{
					bounds.Expand(new Vector3(2.3f, 0.85f, 2.5f));
					Bounds localBounds = item.localBounds;
					Matrix4x4 worldToLocalMatrix = item.worldToLocalMatrix;
					Vector3 lossyScale = item.transform.lossyScale;
					localBounds.Expand(new Vector3(2.3f / Mathf.Max(0.001f, Mathf.Abs(lossyScale.x)), 0.85f / Mathf.Max(0.001f, Mathf.Abs(lossyScale.y)), 2.5f / Mathf.Max(0.001f, Mathf.Abs(lossyScale.z))));
					obstacles.Add(new Obstacle
					{
						World = bounds,
						Local = localBounds,
						ToLocal = worldToLocalMatrix
					});
				}
			}
		}
		papiEdge = edge;
		float[] array = shoulderOffsets;
		foreach (float num in array)
		{
			for (side = -1; side <= 1; side += 2)
			{
				if (SightlinesClear(frame, edge + num, aim, side))
				{
					papiEdge = edge + num;
					return;
				}
			}
		}
		side = 0;
	}

	private bool SightlinesClear(Matrix4x4 frame, float edge, float aim, int side)
	{
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector = frame.MultiplyPoint3x4(new Vector3(ApproachFixtures.PapiX(edge, side, i), 0.77f, aim));
			float[] array = sightDistances;
			foreach (float num in array)
			{
				float y = 0.77f + (aim + num) * 0.034921f;
				for (int k = -1; k <= 1; k++)
				{
					Vector3 vector2 = frame.MultiplyPoint3x4(new Vector3(k * 5, y, 0f - num));
					Vector3 vector3 = vector2 - vector;
					Ray ray = new Ray(vector, vector3.normalized);
					float magnitude = vector3.magnitude;
					foreach (Obstacle obstacle in obstacles)
					{
						if (obstacle.Blocks(vector, vector2, ray, magnitude))
						{
							return false;
						}
					}
				}
			}
		}
		return true;
	}

	private void DrawLamp(Matrix4x4 frame, Vector3 position, Vector3 viewer, MaterialPropertyBlock color, Camera camera, int layer)
	{
		float num = Mathf.Max(0f, position.z - viewer.z);
		float num2 = Mathf.Clamp((camera.orthographic ? (2f * camera.orthographicSize / (float)Mathf.Max(1, camera.pixelHeight)) : (2f * num * Mathf.Tan(camera.fieldOfView * 0.5f * (MathF.PI / 180f)) / (float)Mathf.Max(1, camera.pixelHeight))) * 1.45f, 0.22f, 1.5f);
		Vector3 s = new Vector3(Mathf.Max(0.4f, num2), num2, 1f);
		Submit(lamp, frame * Matrix4x4.TRS(position, Quaternion.identity, s), color, camera, layer);
	}

	private void Submit(Mesh mesh, Matrix4x4 pose, MaterialPropertyBlock color, Camera camera, int layer)
	{
		Graphics.DrawMesh(mesh, pose, material, layer, camera, 0, color, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		if (lensVisibility > 0.01f)
		{
			Color color2;
			if (color == red)
			{
				color2 = new Color(1f, 0.045f, 0.025f);
			}
			else
			{
				color2 = ((color == green) ? new Color(0.06f, 1f, 0.35f) : Color.white);
			}
			FogGlow(mesh, pose, color2, camera, layer);
		}
	}

	private void FogGlow(Mesh mesh, Matrix4x4 pose, Color color, Camera cam, int layer)
	{
		float t = fogStrength;
		if (!(lensVisibility <= 0.01f) && (bool)fogLenses)
		{
			float value = Vector3.Distance(cam.transform.position, pose.MultiplyPoint3x4(Vector3.zero));
			color.a = lensVisibility * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(90f, Mathf.Lerp(890f, 390f, t), value))) * 0.88f;
			if (!(color.a < 0.01f))
			{
				fogTint.SetColor("_Color", color);
				Graphics.DrawMesh(mesh, pose, fogLenses, layer, cam, 0, fogTint, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
			}
		}
	}

	private bool Initialize()
	{
		Shader shader = Shader.Find("Legacy Shaders/VertexLit");
		if (!shader || !shader.isSupported)
		{
			missingShader = true;
			Debug.LogWarning("Atmosphere approach lights could not load the opaque emissive shader.");
			return false;
		}
		Shader shader2 = Shader.Find("Sprites/Default");
		if ((bool)shader2)
		{
			fogLenses = new Material(shader2)
			{
				name = "Approach lenses in mist",
				renderQueue = 3004
			};
		}
		material = new Material(shader)
		{
			name = "Atmosphere approach lamps"
		};
		material.color = Color.black;
		material.SetColor("_SpecColor", Color.black);
		material.SetColor("_Emission", Color.white);
		white = Tint(new Color(1f, 0.98f, 0.9f));
		green = Tint(new Color(0.06f, 1f, 0.35f));
		red = Tint(new Color(1f, 0.045f, 0.025f));
		steel = Tint(new Color(0.48f, 0.3f, 0.09f));
		steel.SetColor("_Color", new Color(0.32f, 0.23f, 0.14f));
		housing = Tint(new Color(0.1f, 0.11f, 0.12f));
		housing.SetColor("_Color", new Color(0.24f, 0.25f, 0.26f));
		cabinet = Tint(new Color(0.31f, 0.3f, 0.26f));
		cabinet.SetColor("_Color", new Color(0.86f, 0.84f, 0.75f));
		supports = Tint(new Color(0.17f, 0.17f, 0.16f));
		supports.SetColor("_Color", new Color(0.48f, 0.48f, 0.45f));
		List<Vector3> list = new List<Vector3>();
		List<Vector3> list2 = new List<Vector3>();
		for (int i = -2; i <= 2; i++)
		{
			list2.Add(Vector3.right * ((float)i * 1.5f));
		}
		fogBar = Discs("Fog light row", list2, 0.42f, 0.28f);
		for (int j = -1; j <= 1; j += 2)
		{
			for (int k = -2; k <= 2; k++)
			{
				list2.Add(Vector3.right * (12.2f * (float)j + (float)k * 1.5f));
			}
		}
		fogCross = Discs("Fog light crossbar", list2, 0.42f, 0.28f);
		for (int l = 0; l < 4; l++)
		{
			list.Add(Vector3.right * (((float)l - 1.5f) * 1.6f));
		}
		threshold = Discs("Bidirectional runway end markers", list, 0.4f, 0.23f);
		list.Clear();
		list.Add(Vector3.zero);
		lamp = Discs("Directional lamp", list, 1f, 1f);
		return true;
	}

	private static MaterialPropertyBlock Tint(Color color)
	{
		MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
		materialPropertyBlock.SetColor("_Emission", color);
		return materialPropertyBlock;
	}

	private static Mesh Discs(string name, List<Vector3> centers, float rx, float ry)
	{
		List<Vector3> list = new List<Vector3>();
		List<int> list2 = new List<int>();
		foreach (Vector3 center in centers)
		{
			int count = list.Count;
			list.Add(center);
			for (int i = 0; i < 8; i++)
			{
				float f = (float)(i * 2) * MathF.PI / 8f;
				list.Add(center + new Vector3(Mathf.Cos(f) * rx, Mathf.Sin(f) * ry, 0f));
				list2.Add(count);
				list2.Add(count + 1 + (i + 1) % 8);
				list2.Add(count + 1 + i);
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = name;
		mesh.SetVertices(list);
		mesh.SetTriangles(list2, 0);
		mesh.RecalculateNormals();
		mesh.UploadMeshData(markNoLongerReadable: true);
		return mesh;
	}

	public void Dispose()
	{
		UnityEngine.Object.Destroy(fogBar);
		UnityEngine.Object.Destroy(fogCross);
		UnityEngine.Object.Destroy(fogLenses);
		UnityEngine.Object.Destroy(threshold);
		UnityEngine.Object.Destroy(lamp);
		UnityEngine.Object.Destroy(material);
		foreach (EndModel value in fixtures.Values)
		{
			UnityEngine.Object.Destroy(value.Mesh);
		}
		fixtures.Clear();
		strips = null;
	}
}
