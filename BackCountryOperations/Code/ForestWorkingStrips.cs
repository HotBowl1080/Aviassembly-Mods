using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestWorkingStrips : MonoBehaviour
{
	private enum Course
	{
		Runway,
		Spur,
		Verge,
		Yard
	}

	private sealed class Slab
	{
		internal MeshRenderer Renderer;

		internal MeshFilter Filter;

		internal Mesh Native;

		internal Mesh RenderMesh;

		internal Mesh ContactMesh;

		internal Material Original;

		internal Material Material;

		internal Texture2D Map;

		internal GameObject Contact;

		internal Collider[] Colliders;

		internal Course Kind;

		internal Vector3 Center;

		internal Vector3 Along;

		internal Vector3 Across;

		internal float Length;

		internal float Width;

		internal bool Blob;

		internal bool Drive;

		internal bool TintOnly;
	}

	private readonly List<Slab> slabs = new List<Slab>();

	private static readonly HashSet<Collider> nativeGround = new HashSet<Collider>();

	private bool prepared;

	private bool lumber;

	private Airport airport;

	private float phase;

	private Color ground;

	private Texture2D grainNormals;

	private Color32[] mineralAlbedo;

	internal static bool IsSurfaceCollider(Collider hit)
	{
		if ((bool)hit)
		{
			return nativeGround.Contains(hit);
		}
		return false;
	}

	internal static void Apply(Transform airportRoot, Airport airport, int seed, Color tint)
	{
		if (!airportRoot || !airportRoot.gameObject.activeInHierarchy || airport?.data == null)
		{
			return;
		}
		string text = airport.data.name;
		if (text != "Farm" && text != "Lumbercamp")
		{
			return;
		}
		if (!airportRoot.TryGetComponent<ForestWorkingStrips>(out var component))
		{
			component = airportRoot.gameObject.AddComponent<ForestWorkingStrips>();
		}
		if (component.prepared)
		{
			return;
		}
		component.lumber = text == "Lumbercamp";
		component.airport = airport;
		component.phase = 11f + (float)((uint)seed % 7919u) * 0.008f;
		component.ground = tint;
		component.Survey();
		if (component.slabs.Count == 0)
		{
			return;
		}
		foreach (Slab slab in component.slabs)
		{
			if (slab.Kind == Course.Runway)
			{
				RegionalRunwayWorks.WorkingStrip(airport, airportRoot, slab.Renderer, slab.Center, slab.Along, new Vector2(slab.Width, slab.Length));
			}
		}
		component.prepared = true;
		component.StartCoroutine(component.Install());
	}

	private static bool At(Vector3 p, float x, float z)
	{
		if (Mathf.Abs(p.x - x) < 0.55f)
		{
			return Mathf.Abs(p.z - z) < 0.55f;
		}
		return false;
	}

	private static bool Identify(bool lumber, Vector3 p, string mesh, string mat, out Course kind, out bool drive)
	{
		kind = Course.Spur;
		drive = true;
		bool flag = mat == "DirtRoad 1";
		bool flag2 = mat == "DirtRoad 2";
		if ((!flag && !flag2) || p.y < -0.9f || p.y > 0.65f)
		{
			return false;
		}
		if ((lumber & flag) && mesh.StartsWith("DirtBlob") && (At(p, 37.07f, 76.98f) || At(p, -106.86f, -14.11f) || At(p, -137.55f, 168.68f) || At(p, 38.47f, -68.25f)))
		{
			kind = Course.Yard;
			drive = At(p, 37.07f, 76.98f);
			return true;
		}
		if (!mesh.StartsWith("Cube"))
		{
			return false;
		}
		bool flag3 = (lumber ? At(p, -62.2f, 55.5f) : At(p, -80.8f, 52f));
		bool flag4 = (lumber ? At(p, -24.6f, 61.9f) : (At(p, -51.5f, 52.7f) || At(p, -143.8f, -12.4f)));
		if (flag && (flag3 | flag4))
		{
			kind = ((!flag3) ? Course.Spur : Course.Runway);
			return true;
		}
		if (!flag2)
		{
			return false;
		}
		if (!lumber && At(p, -94.1f, -4f))
		{
			return true;
		}
		if (flag3 || (lumber & flag4) || (!lumber && At(p, -44.68f, 54.09f)))
		{
			kind = Course.Verge;
			drive = false;
			return true;
		}
		if (!lumber && At(p, -20.2f, 58.4f))
		{
			kind = Course.Yard;
			return true;
		}
		return false;
	}

	private void Survey()
	{
		MeshRenderer[] componentsInChildren = GetComponentsInChildren<MeshRenderer>(includeInactive: false);
		foreach (MeshRenderer meshRenderer in componentsInChildren)
		{
			if (!meshRenderer.enabled || !meshRenderer.sharedMaterial || !meshRenderer.TryGetComponent<MeshFilter>(out var component) || !component.sharedMesh)
			{
				continue;
			}
			Transform transform = component.transform;
			Mesh sharedMesh = component.sharedMesh;
			Vector3 vector = transform.TransformPoint(sharedMesh.bounds.center);
			Vector3 p = base.transform.InverseTransformPoint(vector);
			if (!Identify(lumber, p, transform.name, meshRenderer.sharedMaterial.name, out var kind, out var drive))
			{
				continue;
			}
			Vector3 along;
			Vector3 across;
			float length;
			float width;
			if (!sharedMesh.isReadable)
			{
				if (kind == Course.Yard && transform.name.StartsWith("DirtBlob"))
				{
					slabs.Add(new Slab
					{
						Renderer = meshRenderer,
						Filter = component,
						Native = sharedMesh,
						Original = meshRenderer.sharedMaterial,
						Center = vector,
						Kind = kind,
						Blob = true,
						TintOnly = true
					});
				}
			}
			else if (MeasureLane(component, vector, out along, out across, out length, out width) && !(meshRenderer.bounds.size.y > 2f))
			{
				slabs.Add(new Slab
				{
					Renderer = meshRenderer,
					Filter = component,
					Native = sharedMesh,
					Original = meshRenderer.sharedMaterial,
					Center = vector,
					Along = along,
					Across = across,
					Length = length,
					Width = width,
					Kind = kind,
					Drive = drive,
					Blob = transform.name.StartsWith("DirtBlob")
				});
			}
		}
	}

	private static bool MeasureLane(MeshFilter filter, Vector3 center, out Vector3 along, out Vector3 across, out float length, out float width)
	{
		Transform transform = filter.transform;
		Mesh sharedMesh = filter.sharedMesh;
		Vector3 size = sharedMesh.bounds.size;
		Vector3 vector = Vector3.ProjectOnPlane(transform.TransformVector(Vector3.right * size.x), Vector3.up);
		Vector3 vector2 = Vector3.ProjectOnPlane(transform.TransformVector(Vector3.up * size.y), Vector3.up);
		Vector3 vector3 = Vector3.ProjectOnPlane(transform.TransformVector(Vector3.forward * size.z), Vector3.up);
		Vector3 vector4 = ((vector.sqrMagnitude >= vector2.sqrMagnitude) ? vector : vector2);
		if (vector3.sqrMagnitude > vector4.sqrMagnitude)
		{
			vector4 = vector3;
		}
		along = vector4.normalized;
		across = Vector3.Cross(Vector3.up, along);
		length = (width = 0f);
		if (vector4.sqrMagnitude < 36f)
		{
			return false;
		}
		Vector3[] vertices = sharedMesh.vertices;
		foreach (Vector3 position in vertices)
		{
			Vector3 lhs = transform.TransformPoint(position) - center;
			length = Mathf.Max(length, 2f * Mathf.Abs(Vector3.Dot(lhs, along)));
			width = Mathf.Max(width, 2f * Mathf.Abs(Vector3.Dot(lhs, across)));
		}
		if (width >= 3f)
		{
			return length >= 10f;
		}
		return false;
	}

	internal static bool TryGetLaneAxes(Airport site, out Vector3 along, out Vector3 across)
	{
		along = (across = Vector3.zero);
		bool flag = site?.id == "LumbercampDefaultContinentType";
		GameObject gameObject = site?.data?.airportPrefab;
		if (!gameObject || (!flag && site.id != "FarmDefaultContinentType"))
		{
			return false;
		}
		MeshFilter[] componentsInChildren = gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
		foreach (MeshFilter meshFilter in componentsInChildren)
		{
			Mesh sharedMesh = meshFilter.sharedMesh;
			if ((bool)sharedMesh && sharedMesh.isReadable && meshFilter.TryGetComponent<MeshRenderer>(out var component) && component.enabled && (bool)component.sharedMaterial)
			{
				Vector3 vector = meshFilter.transform.TransformPoint(sharedMesh.bounds.center);
				if (Identify(flag, gameObject.transform.InverseTransformPoint(vector), meshFilter.name, component.sharedMaterial.name, out var kind, out var _) && kind == Course.Runway && MeasureLane(meshFilter, vector, out var along2, out var across2, out var length, out var width))
				{
					along = gameObject.transform.InverseTransformVector(along2 * length);
					across = gameObject.transform.InverseTransformVector(across2 * width);
					return true;
				}
			}
		}
		return false;
	}

	private IEnumerator Install()
	{
		foreach (Slab slab in slabs)
		{
			if (!slab.Filter || !slab.Renderer)
			{
				continue;
			}
			if (!grainNormals)
			{
				MakeMineralTile();
			}
			if (slab.TintOnly)
			{
				slab.Material = new Material(slab.Original)
				{
					name = "Weathered timber yard",
					color = new Color(0.47f, 0.413f, 0.327f)
				};
				slab.Renderer.sharedMaterial = slab.Material;
				continue;
			}
			Mesh mesh = slab.Native;
			Vector3[] vertices = mesh.vertices;
			Vector2[] uv = new Vector2[vertices.Length];
			Vector3[] rootVertices = new Vector3[vertices.Length];
			for (int i = 0; i < vertices.Length; i++)
			{
				Vector3 vector = slab.Filter.transform.TransformPoint(vertices[i]);
				rootVertices[i] = transform.InverseTransformPoint(vector);
				uv[i] = new Vector2(Vector3.Dot(vector - slab.Center, slab.Across) / slab.Width + 0.5f, Vector3.Dot(vector - slab.Center, slab.Along) / slab.Length + 0.5f);
			}
			int cols = Mathf.Clamp(Mathf.CeilToInt(slab.Width * 7.5f), 48, 448);
			int rows = Mathf.Clamp(Mathf.CeilToInt(slab.Length * 6f), 64, 1536);
			Color32[] pixels = new Color32[rows * cols];
			Vector3 localCenter = transform.InverseTransformPoint(slab.Center);
			Vector3 localAcross = transform.InverseTransformVector(slab.Across);
			Vector3 localAlong = transform.InverseTransformVector(slab.Along);
			List<Vector2> turns = new List<Vector2>();
			if (slab.Kind == Course.Runway)
			{
				foreach (Slab slab2 in slabs)
				{
					if (slab2.Kind == Course.Spur)
					{
						Vector3 lhs = slab2.Center - slab.Center;
						turns.Add(new Vector2(Mathf.Sign(Vector3.Dot(lhs, slab.Across)), Vector3.Dot(lhs, slab.Along)));
					}
				}
			}
			for (int r = 0; r < rows; r++)
			{
				float num = ((float)r / ((float)rows - 1f) - 0.5f) * slab.Length;
				Vector3 vector2 = localCenter + localAlong * num;
				for (int j = 0; j < cols; j++)
				{
					float num2 = ((float)j / ((float)cols - 1f) - 0.5f) * slab.Width;
					Vector3 vector3 = vector2 + localAcross * num2;
					pixels[r * cols + j] = Earth(slab, num2, num, vector3.x, vector3.z, turns);
				}
				if (r % 48 == 47)
				{
					yield return null;
				}
			}
			if ((bool)slab.Filter && !(slab.Filter.sharedMesh != slab.Native))
			{
				slab.RenderMesh = UnityEngine.Object.Instantiate(mesh);
				slab.RenderMesh.name = mesh.name + " worn earth";
				slab.RenderMesh.uv = uv;
				slab.RenderMesh.RecalculateTangents();
				slab.Map = new Texture2D(cols, rows, TextureFormat.RGBA32, mipChain: true)
				{
					name = "Working strip earth",
					wrapMode = TextureWrapMode.Clamp,
					filterMode = FilterMode.Trilinear,
					anisoLevel = 8
				};
				slab.Map.SetPixels32(pixels);
				slab.Map.Apply(updateMipmaps: true, makeNoLongerReadable: true);
				slab.Material = CourseMaterial(slab);
				slab.Material.renderQueue = 3000 + ((slab.Kind != Course.Verge) ? ((slab.Kind == Course.Yard) ? 1 : ((slab.Kind == Course.Runway) ? 2 : 3)) : 0);
				slab.Filter.sharedMesh = slab.RenderMesh;
				slab.Renderer.sharedMaterial = slab.Material;
				if (slab.Drive)
				{
					RegisterContact(slab, rootVertices, mesh.triangles);
				}
				yield return null;
			}
		}
	}

	private Material CourseMaterial(Slab slab)
	{
		Shader shader = ((slab.Kind == Course.Verge) ? null : Shader.Find("Legacy Shaders/Transparent/Bumped Diffuse"));
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
		}
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Sprites/Default");
		}
		Material material = new Material(shader)
		{
			name = (lumber ? "Lumbercamp " : "Farm ") + slab.Kind,
			mainTexture = slab.Map
		};
		Vector2 value = new Vector2(slab.Width, slab.Length) / 2.65f;
		if (material.HasProperty("_BumpMap"))
		{
			material.SetTexture("_BumpMap", grainNormals);
			material.SetTextureScale("_BumpMap", value);
		}
		return material;
	}

	private void MakeMineralTile()
	{
		float[] array = new float[16384];
		Color32[] array2 = new Color32[16384];
		Color32[] array3 = new Color32[16384];
		System.Random random = new System.Random(lumber ? 8137 : 1303);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)random.NextDouble() * 0.15f;
			byte b = (byte)(118 + random.Next(14));
			array2[i] = new Color32(b, b, b, byte.MaxValue);
		}
		int num = (lumber ? 560 : 395);
		for (int j = 0; j < num; j++)
		{
			int num2 = random.Next(128);
			int num3 = random.Next(128);
			float num4 = 0.63f + (float)random.NextDouble() * 2.35f;
			float f = (float)random.NextDouble() * MathF.PI;
			float num5 = Mathf.Cos(f);
			float num6 = Mathf.Sin(f);
			float num7 = (float)random.NextDouble();
			for (int k = -3; k <= 3; k++)
			{
				for (int l = -3; l <= 3; l++)
				{
					float f2 = (float)l * num5 + (float)k * num6;
					float f3 = (float)k * num5 - (float)l * num6;
					float num8 = 1f - (Mathf.Abs(f2) + 1.6f * Mathf.Abs(f3)) / num4;
					if (!(num8 <= 0f))
					{
						int num9 = (num3 + k + 128) % 128 * 128 + (num2 + l + 128) % 128;
						array[num9] = Mathf.Max(array[num9], num8 * (lumber ? 0.86f : 0.61f));
						byte b2 = (byte)(116f + num7 * 29f + num8 * 9f);
						array2[num9] = new Color32(b2, b2, (byte)(b2 - 2), byte.MaxValue);
					}
				}
			}
		}
		for (int m = 0; m < 128; m++)
		{
			for (int n = 0; n < 128; n++)
			{
				float num10 = array[m * 128 + (n + 128 - 1) % 128] - array[m * 128 + (n + 1) % 128];
				float num11 = array[(m + 128 - 1) % 128 * 128 + n] - array[(m + 1) % 128 * 128 + n];
				Vector3 normalized = new Vector3(num10 * 0.83f, num11 * 0.83f, 1f).normalized;
				array3[m * 128 + n] = new Color(normalized.x * 0.5f + 0.5f, normalized.y * 0.5f + 0.5f, normalized.z * 0.5f + 0.5f, 1f);
			}
		}
		mineralAlbedo = array2;
		grainNormals = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: true, linear: true)
		{
			name = "Mineral face normals",
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 8
		};
		grainNormals.SetPixels32(array3);
		grainNormals.Apply(updateMipmaps: true, makeNoLongerReadable: true);
	}

	private Color Earth(Slab slab, float x, float z, float sx, float sz, List<Vector2> turns)
	{
		float num = Mathf.PerlinNoise(sx * 1.84f + phase, sz * 1.93f) - 0.5f;
		float num2 = Mathf.PerlinNoise(sx * 0.085f + phase, sz * 0.105f);
		float num3 = Mathf.Min(slab.Width * 0.5f - Mathf.Abs(x), slab.Length * 0.5f - Mathf.Abs(z));
		float num4 = 0.8f + (Mathf.PerlinNoise(sx * 0.23f, sz * 0.17f + phase) - 0.5f) * 1.45f;
		float num5 = ((slab.Kind == Course.Verge) ? (0.32f + num4 * 0.31f) : 0.16f);
		float num6 = Mathf.SmoothStep(0f, 1f, (num3 - num5 - 0.3f * num) / (0.48f + num4 * 0.85f));
		float num7 = 0f;
		if (slab.Kind == Course.Runway || slab.Kind == Course.Spur)
		{
			float num8 = (Mathf.PerlinNoise(phase, z * 0.037f) - 0.5f) * 1.65f;
			float num9 = ((x >= num8) ? 7f : 23f);
			float num10 = Mathf.PerlinNoise(phase + num9, z * 0.09f);
			float num11 = (lumber ? 2.16f : 1.74f) + 0.34f * (Mathf.PerlinNoise(phase + 37f, z * 0.062f) - 0.5f);
			float num12 = Mathf.Abs(Mathf.Abs(x - num8) - num11);
			float num13 = 1f - Mathf.Clamp01(Mathf.Abs(Mathf.Abs(z) / slab.Length - 0.34f) / 0.14f);
			float num14 = Mathf.SmoothStep(0.37f, 1f, Mathf.InverseLerp(0.24f, 0.68f, num10));
			num7 = Mathf.Clamp01(1f - num12 / (0.46f + num10 * (lumber ? 1.04f : 0.8f))) * (0.64f + 0.34f * num13) * num14;
			foreach (Vector2 turn in turns)
			{
				float num15 = slab.Width * 0.43f;
				float num16 = x * turn.x;
				float num17 = z - turn.y;
				if (!(num16 < 0f) && !(Mathf.Abs(num17) > num15 + 2f))
				{
					float num18 = Mathf.Abs(new Vector2(num16 - num15, Mathf.Max(0f, num17 + num15)).magnitude - num15);
					num7 = Mathf.Max(num7, Mathf.Clamp01(1f - num18 / 2.2f) * 0.85f);
				}
			}
		}
		else if (slab.Kind == Course.Yard)
		{
			float num19 = Mathf.Abs(new Vector2(x * 0.9f, z).magnitude - slab.Width * 0.25f);
			num7 = Mathf.Clamp01(1f - num19 / 3.1f) * Mathf.Clamp01((x + z + 8f) / 12f) * 0.6f;
			if (slab.Blob)
			{
				float num20 = new Vector2(x / slab.Width, z / slab.Length).magnitude * 2f;
				num6 *= Mathf.SmoothStep(0f, 1f, (1f - num20) * 9f);
			}
		}
		Color a = (lumber ? new Color(0.47f, 0.413f, 0.327f) : new Color(0.56f, 0.471f, 0.343f));
		Color b = (lumber ? new Color(0.366f, 0.326f, 0.277f) : new Color(0.431f, 0.361f, 0.263f));
		Color b2 = Color.Lerp(a, b, Mathf.Clamp01(num7 + num2 * 0.2f));
		b2 = Color.Lerp(Color.Lerp(new Color(0.47f, 0.455f, 0.326f), ground, 0.19f), b2, (slab.Kind == Course.Verge) ? 0.37f : Mathf.SmoothStep(0.25f, 1f, num3 / (0.73f + 0.65f * num4)));
		float num21 = num * (lumber ? 0.09f : 0.063f) + (num2 - 0.5f) * 0.056f;
		int num22 = Mathf.FloorToInt(sx * 5.1f) & 0x7F;
		int num23 = Mathf.FloorToInt(sz * 5.1f) & 0x7F;
		num21 += ((float)(int)mineralAlbedo[num23 * 128 + num22].r - 125f) * (lumber ? 0.0016f : 0.0012f);
		if (lumber && slab.Kind == Course.Yard)
		{
			num21 += 0.065f * Mathf.Max(0f, Mathf.PerlinNoise(sx * 0.62f + phase, sz * 2.9f) - 0.54f);
		}
		if (lumber && (slab.Kind == Course.Spur || slab.Kind == Course.Yard || slab.Kind == Course.Verge))
		{
			Vector2 normalized = new Vector2(61.67f, 15.080002f).normalized;
			Vector2 lhs = new Vector2(sx + 24.6f, sz - 61.9f);
			float value = Vector2.Dot(lhs, normalized);
			float value2 = Mathf.Abs(lhs.x * normalized.y - lhs.y * normalized.x);
			float num24 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, 31f, value)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(64f, 46f, value)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 5f, value2));
			b2 = Color.Lerp(b2, new Color(0.495f, 0.43f, 0.323f), num24 * 0.85f);
		}
		b2.r += num21;
		b2.g += num21 * 0.94f;
		b2.b += num21 * 0.79f;
		b2.a = num6 * ((slab.Kind == Course.Verge) ? 0.82f : 0.98f);
		return b2;
	}

	private void RegisterContact(Slab slab, Vector3[] points, int[] indices)
	{
		List<int> list = new List<int>();
		for (int i = 0; i < indices.Length; i += 3)
		{
			int num = indices[i];
			int num2 = indices[i + 1];
			int num3 = indices[i + 2];
			if (!(Vector3.Cross(points[num2] - points[num], points[num3] - points[num]).normalized.y < 0.72f))
			{
				list.Add(num);
				list.Add(num2);
				list.Add(num3);
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		slab.ContactMesh = new Mesh
		{
			name = "Surveyed working-strip ground",
			vertices = points,
			triangles = list.ToArray()
		};
		slab.Contact = new GameObject("Working strip wheel contact", typeof(MeshFilter));
		slab.Contact.transform.SetParent(transform, worldPositionStays: false);
		slab.Contact.GetComponent<MeshFilter>().sharedMesh = slab.ContactMesh;
		SurfaceHandling.Mesh(slab.Contact, SurfaceKind.Dirt);
		if (slab.Kind == Course.Runway)
		{
			RunwaySurfaceFinish.Install(airport, slab.Renderer, null, slab.Contact.GetComponent<TireSurface>(), new Vector2(slab.Width, slab.Length), town: false);
		}
		slab.Colliders = slab.Renderer.GetComponents<Collider>();
		Collider[] colliders = slab.Colliders;
		foreach (Collider collider in colliders)
		{
			if (!collider.isTrigger)
			{
				nativeGround.Add(collider);
			}
		}
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		foreach (Slab slab in slabs)
		{
			if (slab.Kind == Course.Runway && (bool)slab.Renderer && slab.Renderer.TryGetComponent<RunwaySurfaceFinish>(out var component))
			{
				component.enabled = false;
				UnityEngine.Object.Destroy(component);
				slab.Renderer.sharedMaterial = slab.Original;
			}
			if ((bool)slab.Filter && slab.Filter.sharedMesh == slab.RenderMesh)
			{
				slab.Filter.sharedMesh = slab.Native;
			}
			if ((bool)slab.Renderer && slab.Renderer.sharedMaterial == slab.Material)
			{
				slab.Renderer.sharedMaterial = slab.Original;
			}
			if (slab.Colliders != null)
			{
				Collider[] colliders = slab.Colliders;
				foreach (Collider item in colliders)
				{
					nativeGround.Remove(item);
				}
			}
			if ((bool)slab.Contact)
			{
				slab.Contact.SetActive(value: false);
				UnityEngine.Object.Destroy(slab.Contact);
			}
			if ((bool)slab.ContactMesh)
			{
				UnityEngine.Object.Destroy(slab.ContactMesh);
			}
			if ((bool)slab.RenderMesh)
			{
				UnityEngine.Object.Destroy(slab.RenderMesh);
			}
			if ((bool)slab.Material)
			{
				UnityEngine.Object.Destroy(slab.Material);
			}
			if ((bool)slab.Map)
			{
				UnityEngine.Object.Destroy(slab.Map);
			}
		}
		slabs.Clear();
		prepared = false;
		if ((bool)grainNormals)
		{
			UnityEngine.Object.Destroy(grainNormals);
		}
		mineralAlbedo = null;
		grainNormals = null;
	}
}
