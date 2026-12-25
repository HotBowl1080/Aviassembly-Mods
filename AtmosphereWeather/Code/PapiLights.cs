using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Atmosphere;

internal sealed class PapiLights : IDisposable
{
	private sealed class EndModel
	{
		internal RunwayGenerator Owner;

		internal Matrix4x4 Frame;

		internal Vector2 Size;

		internal float OuterEdge;

		internal float AimingPoint;

		internal float PapiEdge;

		internal float SurveyAfter;

		internal int PapiSide;

		internal Mesh Mesh;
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

	private RunwayGenerator[] strips;

	private float refreshAt;

	private Mesh lamp;

	private Material material;

	private Material fogLenses;

	private Texture2D signalTexture;

	private readonly MaterialPropertyBlock signalTint = new MaterialPropertyBlock();

	private static readonly Color SignalWhite = new Color(1f, 0.98f, 0.91f);

	private static readonly Color SignalRed = new Color(1f, 0.025f, 0.03f);

	private MaterialPropertyBlock white;

	private MaterialPropertyBlock red;

	private MaterialPropertyBlock housing;

	private MaterialPropertyBlock cabinet;

	private MaterialPropertyBlock supports;

	private readonly Dictionary<long, EndModel> fixtures = new Dictionary<long, EndModel>();

	private readonly List<long> expired = new List<long>();

	private readonly List<MeshRenderer> scenery = new List<MeshRenderer>();

	private readonly List<Obstacle> obstacles = new List<Obstacle>();

	private readonly List<Obstacle> treesInApproach = new List<Obstacle>();

	private Tree[] trees;

	private int treeSurveyFrame = -1;

	private static readonly float[] shoulderOffsets = new float[8] { 0f, 5f, -4f, -8f, 12f, 20f, 30f, 42f };

	private readonly AirportLighting airport = new AirportLighting();

	private readonly RunwayLights runwayLights = new RunwayLights();

	private bool missingShader;

	private static readonly float[] treeDistances = new float[5] { 180f, 300f, 450f, 650f, 850f };

	private static readonly float[] sightDistances = new float[2] { 140f, 450f };

	private float lensVisibility;

	internal void LightsOff()
	{
		airport.DisableLights();
		runwayLights.Points.Disable();
	}

	internal void Draw(Camera camera, Vector3 aircraft, bool showLights)
	{
		if (missingShader)
		{
			return;
		}
		lensVisibility = 1f - (Plugin.Instance?.Clock?.Daylight ?? 1f);
		if (strips == null || Time.unscaledTime >= refreshAt)
		{
			strips = UnityEngine.Object.FindObjectsByType<RunwayGenerator>(FindObjectsSortMode.None);
			runwayLights.Prune();
			Plugin.Instance.Visuals.TrackGrass(strips);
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
		if (!showLights)
		{
			LightsOff();
			return;
		}
		runwayLights.Points.Begin(Plugin.LowQuality);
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
			float num = Mathf.Min(camera.farClipPlane, 3800f) + runwaySize.y * 0.5f;
			if (!((camera.transform.position - runwayGenerator.transform.position).sqrMagnitude > num * num))
			{
				if (!material && !Initialize())
				{
					return;
				}
				runwayLights.Draw(runwayGenerator, camera, fogLenses, lensVisibility);
				DrawEnd(runwayGenerator, 1, camera, aircraft);
				DrawEnd(runwayGenerator, -1, camera, aircraft);
			}
		}
		runwayLights.Points.Apply();
		airport.Draw(strips, camera, fogLenses, lensVisibility);
	}

	private void DrawEnd(RunwayGenerator strip, int direction, Camera camera, Vector3 aircraft)
	{
		Vector2 runwaySize = strip.runwaySize;
		Matrix4x4 matrix4x = strip.transform.localToWorldMatrix * Matrix4x4.TRS(Vector3.back * ((float)direction * runwaySize.y * 0.5f), (direction == 1) ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), Vector3.one);
		Vector3 vector = matrix4x.inverse.MultiplyPoint3x4(camera.transform.position);
		float num = (runwaySize.x + Mathf.Max(0f, strip.outlineSize)) * 0.5f;
		int layer = strip.gameObject.layer;
		long key = (long)strip.GetInstanceID() * 2L + ((direction == 1) ? 1 : 0);
		fixtures.TryGetValue(key, out var value);
		bool flag = value == null || value.Owner != strip || value.Size != runwaySize || value.OuterEdge != num || value.Frame != matrix4x;
		Vector3 vector2 = matrix4x.inverse.MultiplyPoint3x4(aircraft);
		float num2 = Mathf.Min(260f, runwaySize.y * 0.25f);
		float num3 = num2 - vector2.z;
		bool flag2 = num3 > 0f && Mathf.Abs(vector2.x) <= runwaySize.x * 0.5f + num3 * 0.22f;
		if (flag || (Time.unscaledTime >= value.SurveyAfter && (!flag2 || num3 > 900f || value.PapiSide == 0)))
		{
			ChoosePapiSite(strip, matrix4x, num, num2, out var papiEdge, out var side);
			if (flag || papiEdge != value.PapiEdge || side != value.PapiSide)
			{
				if (value != null)
				{
					UnityEngine.Object.Destroy(value.Mesh);
				}
				value = new EndModel
				{
					Owner = strip,
					Size = runwaySize,
					OuterEdge = num,
					Frame = matrix4x,
					AimingPoint = num2,
					PapiEdge = papiEdge,
					PapiSide = side,
					Mesh = ((side == 0) ? null : new PapiFixtures(matrix4x, num2, side, papiEdge).Model)
				};
				fixtures[key] = value;
			}
			value.SurveyAfter = Time.unscaledTime + (flag ? 2f : 12f);
		}
		if (value.PapiSide == 0)
		{
			return;
		}
		Graphics.DrawMesh(value.Mesh, matrix4x, material, layer, camera, 0, housing, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		Graphics.DrawMesh(value.Mesh, matrix4x, material, layer, camera, 1, cabinet, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		Graphics.DrawMesh(value.Mesh, matrix4x, material, layer, camera, 2, supports, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		float aimingPoint = value.AimingPoint;
		if (!(vector.z > aimingPoint) && !(Mathf.Abs(vector.x) > runwaySize.x + Mathf.Max(0f, 0f - vector.z) * 1.4f) && flag2)
		{
			int num4 = WhiteLights(vector2.y, num3);
			for (int i = 0; i < 4; i++)
			{
				float x = PapiFixtures.PapiX(value.PapiEdge, value.PapiSide, i);
				DrawLamp(position: new Vector3(x, 0.77f, aimingPoint - 0.031f), frame: matrix4x, isWhite: i < num4, camera: camera, layer: layer);
			}
		}
	}

	internal static int WhiteLights(float height, float along)
	{
		if (along <= 0f)
		{
			return -1;
		}
		float num = Mathf.Atan2(height - 0.77f, along) * 57.29578f;
		int num2 = 0;
		for (int i = 0; i < 4; i++)
		{
			if (num >= 2.5f + (float)i / 3f)
			{
				num2++;
			}
		}
		return num2;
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
		SurveyTrees(frame, edge, aim, y);
		papiEdge = edge;
		side = 0;
		int num = -1;
		float[] array = shoulderOffsets;
		foreach (float num2 in array)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				float num3 = edge + num2;
				if (!SightlinesClear(frame, num3, aim, j))
				{
					continue;
				}
				int num4 = TreeSightlines(frame, num3, aim, j);
				if (num4 > num)
				{
					num = num4;
					papiEdge = num3;
					side = j;
					if (num4 == 4 * treeDistances.Length * 6)
					{
						return;
					}
				}
			}
		}
	}

	private void SurveyTrees(Matrix4x4 frame, float edge, float aim, float height)
	{
		if (treeSurveyFrame != Time.frameCount)
		{
			trees = UnityEngine.Object.FindObjectsByType<Tree>(FindObjectsSortMode.None);
			treeSurveyFrame = Time.frameCount;
		}
		treesInApproach.Clear();
		Matrix4x4 inverse = frame.inverse;
		Tree[] array = trees;
		foreach (Tree tree in array)
		{
			if (!tree || !tree.LOD0Renderer)
			{
				continue;
			}
			Vector3 vector = inverse.MultiplyPoint3x4(tree.transform.position);
			if (!(Mathf.Abs(vector.x) > edge + 95f) && !(vector.z < aim - 940f) && !(vector.z > aim + 18f))
			{
				Bounds bounds = tree.LOD0Renderer.bounds;
				if ((bool)tree.LOD1Renderer)
				{
					bounds.Encapsulate(tree.LOD1Renderer.bounds);
				}
				if (!(bounds.max.y < height + 0.35f))
				{
					treesInApproach.Add(new Obstacle
					{
						World = bounds,
						Local = bounds,
						ToLocal = Matrix4x4.identity
					});
				}
			}
		}
	}

	private int TreeSightlines(Matrix4x4 frame, float edge, float aim, int side)
	{
		int num = 0;
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector = frame.MultiplyPoint3x4(new Vector3(PapiFixtures.PapiX(edge, side, i), 0.77f, aim));
			float[] array = treeDistances;
			foreach (float num2 in array)
			{
				for (int k = -1; k <= 1; k++)
				{
					for (int l = 2; l <= 3; l++)
					{
						float num3 = num2 * ((l == 2) ? 0.034921f : 0.052408f);
						Vector3 vector2 = frame.MultiplyPoint3x4(new Vector3(k * 6, 0.77f + num3 + 6f, aim - num2 - 20f));
						Vector3 vector3 = vector2 - vector;
						Ray ray = new Ray(vector, vector3.normalized);
						float magnitude = vector3.magnitude;
						bool flag = true;
						foreach (Obstacle item in treesInApproach)
						{
							if (item.Blocks(vector, vector2, ray, magnitude))
							{
								flag = false;
								break;
							}
						}
						if (flag)
						{
							num++;
						}
					}
				}
			}
		}
		return num;
	}

	private bool SightlinesClear(Matrix4x4 frame, float edge, float aim, int side)
	{
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector = frame.MultiplyPoint3x4(new Vector3(PapiFixtures.PapiX(edge, side, i), 0.77f, aim));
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

	internal static Vector2 SignalRadii(float gapPixels, float pixelsPerMetre, float blend)
	{
		float a = 0.4f * pixelsPerMetre;
		float a2 = 0.2f * pixelsPerMetre;
		return new Vector2(Mathf.Min(0.39f * gapPixels, Mathf.Lerp(a, 2.5f, blend)), Mathf.Lerp(a2, 2.15f, blend));
	}

	private void DrawLamp(Matrix4x4 frame, Vector3 position, bool isWhite, Camera camera, int layer)
	{
		Matrix4x4 matrix = frame * Matrix4x4.TRS(position, Quaternion.identity, new Vector3(0.4f, 0.2f, 1f));
		if (!signalTexture)
		{
			Graphics.DrawMesh(lamp, matrix, material, layer, camera, 0, isWhite ? white : red, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
			return;
		}
		Vector3 vector = frame.MultiplyPoint3x4(position);
		Vector3 vector2 = camera.WorldToScreenPoint(vector);
		if (vector2.z <= camera.nearClipPlane || vector2.z >= camera.farClipPlane)
		{
			return;
		}
		float num = Plugin.Instance.Visuals.Transmission(vector2.z);
		if (!(num <= 0.001f))
		{
			float num2 = 0.5f * (float)camera.pixelHeight * Mathf.Abs(camera.projectionMatrix.m11) / (camera.orthographic ? 1f : vector2.z);
			float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.5f, 1.8f, 0.4f * num2));
			if (num3 > 0f)
			{
				Vector2 vector3 = camera.WorldToScreenPoint(frame.MultiplyPoint3x4(position + Vector3.right * 6f)) - vector2;
				Vector2 vector4 = SignalRadii(vector3.magnitude, num2, num3) / num2;
				float z = Mathf.Atan2(vector3.y, vector3.x) * 57.29578f;
				Quaternion b = camera.transform.rotation * Quaternion.Euler(0f, 0f, z);
				matrix = Matrix4x4.TRS(vector, Quaternion.Slerp(frame.rotation, b, num3), new Vector3(vector4.x, vector4.y, 1f));
			}
			Color value = (isWhite ? SignalWhite : SignalRed);
			value.a = num;
			signalTint.SetColor("_Color", value);
			Graphics.DrawMesh(lamp, matrix, fogLenses, layer, camera, 0, signalTint, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		}
	}

	private static Texture2D MakeSignalTexture()
	{
		Color32[] array = new Color32[1024];
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				float num = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.66f, 0.98f, new Vector2(((float)(2 * j) + 1f) / 32f - 1f, ((float)(2 * i) + 1f) / 32f - 1f).magnitude));
				array[j + i * 32] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)Mathf.RoundToInt(255f * num));
			}
		}
		Texture2D texture2D = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false, linear: true);
		texture2D.name = "PAPI lens profile";
		texture2D.wrapMode = TextureWrapMode.Clamp;
		texture2D.filterMode = FilterMode.Bilinear;
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return texture2D;
	}

	private bool Initialize()
	{
		Shader shader = Shader.Find("Legacy Shaders/VertexLit");
		if (!shader || !shader.isSupported)
		{
			missingShader = true;
			Debug.LogWarning("Atmosphere PAPI lights could not load the opaque emissive shader.");
			return false;
		}
		Shader shader2 = Shader.Find("Sprites/Default");
		if ((bool)shader2)
		{
			fogLenses = new Material(shader2)
			{
				name = "Airport lens optics",
				renderQueue = 3004
			};
			signalTexture = MakeSignalTexture();
			signalTint.SetTexture("_MainTex", signalTexture);
		}
		material = new Material(shader)
		{
			name = "Atmosphere PAPI lamps"
		};
		material.color = Color.black;
		material.SetColor("_SpecColor", Color.black);
		material.SetColor("_Emission", Color.white);
		white = Tint(SignalWhite);
		red = Tint(SignalRed);
		housing = Tint(new Color(0.012f, 0.014f, 0.018f));
		housing.SetColor("_Color", new Color(0.24f, 0.25f, 0.26f));
		cabinet = Tint(new Color(0.025f, 0.026f, 0.025f));
		cabinet.SetColor("_Color", new Color(0.86f, 0.84f, 0.75f));
		supports = Tint(new Color(0.014f, 0.015f, 0.016f));
		supports.SetColor("_Color", new Color(0.48f, 0.48f, 0.45f));
		lamp = Discs("PAPI directional lens", new List<Vector3> { Vector3.zero }, 1f, 1f);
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
		List<Vector2> list2 = new List<Vector2>();
		List<Color32> list3 = new List<Color32>();
		List<int> list4 = new List<int>();
		foreach (Vector3 center in centers)
		{
			int count = list.Count;
			list.Add(center);
			list2.Add(new Vector2(0.5f, 0.5f));
			list3.Add(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue));
			for (int i = 0; i < 8; i++)
			{
				float f = (float)(i * 2) * MathF.PI / 8f;
				list.Add(center + new Vector3(Mathf.Cos(f) * rx, Mathf.Sin(f) * ry, 0f));
				list2.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(f), 0.5f + 0.5f * Mathf.Sin(f)));
				list3.Add(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue));
				list4.Add(count);
				list4.Add(count + 1 + (i + 1) % 8);
				list4.Add(count + 1 + i);
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = name;
		mesh.SetVertices(list);
		mesh.SetUVs(0, list2);
		mesh.SetColors(list3);
		mesh.SetTriangles(list4, 0);
		mesh.RecalculateNormals();
		mesh.UploadMeshData(markNoLongerReadable: true);
		return mesh;
	}

	public void Dispose()
	{
		airport.Dispose();
		runwayLights.Dispose();
		UnityEngine.Object.Destroy(fogLenses);
		UnityEngine.Object.Destroy(signalTexture);
		UnityEngine.Object.Destroy(lamp);
		UnityEngine.Object.Destroy(material);
		foreach (EndModel value in fixtures.Values)
		{
			UnityEngine.Object.Destroy(value.Mesh);
		}
		fixtures.Clear();
		strips = null;
		trees = null;
		treesInApproach.Clear();
	}
}
