using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestServiceApron : MonoBehaviour
{
	private Mesh mesh;

	private Material material;

	private Texture2D texture;

	private readonly HashSet<Collider> slabs = new HashSet<Collider>();

	internal static bool IsSurfaceCollider(Collider hit)
	{
		ForestServiceApron componentInParent = hit.GetComponentInParent<ForestServiceApron>();
		if ((bool)componentInParent)
		{
			return componentInParent.slabs.Contains(hit);
		}
		return false;
	}

	internal static void Apply(Transform root, RunwayGenerator runway, Airport airport, int seed)
	{
		ForestServiceApron forestServiceApron = root.gameObject.AddComponent<ForestServiceApron>();
		List<Vector3> list = new List<Vector3>();
		List<int> list2 = new List<int>();
		Color baseColor = Color.gray;
		MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>();
		foreach (MeshFilter meshFilter in componentsInChildren)
		{
			if (!meshFilter.sharedMesh || !meshFilter.TryGetComponent<MeshRenderer>(out var component) || !component.enabled || !component.sharedMaterial)
			{
				continue;
			}
			string text = component.sharedMaterial.name;
			bool num;
			if (!airport.data.baseAirport)
			{
				if (!(airport.data.name == "Hospital"))
				{
					if (!(text == "Gray 6"))
					{
						continue;
					}
					num = meshFilter.transform.parent?.name == "Runway";
				}
				else
				{
					if (!(text == "Gray 3"))
					{
						continue;
					}
					num = meshFilter.transform.parent == root;
				}
			}
			else
			{
				if (!(meshFilter.transform.parent?.name == "Ground"))
				{
					continue;
				}
				num = text == "Gray";
			}
			if (!num || !meshFilter.name.StartsWith("Cube"))
			{
				continue;
			}
			Bounds bounds = meshFilter.sharedMesh.bounds;
			Transform transform = meshFilter.transform;
			Vector3 vector = transform.TransformVector(Vector3.up * bounds.extents.y);
			Vector3 vector2 = transform.TransformVector(Vector3.right * bounds.extents.x);
			Vector3 vector3 = transform.TransformVector(Vector3.forward * bounds.extents.z);
			if (Mathf.Abs(vector.normalized.y) < 0.995f || vector.magnitude > 0.85f || vector2.magnitude < 2f || vector3.magnitude < 2f)
			{
				continue;
			}
			Vector3 vector4 = transform.TransformPoint(bounds.center) + Vector3.up * (Mathf.Abs(vector.y) + 0.004f);
			if (!(Mathf.Abs(runway.transform.InverseTransformPoint(vector4).y) > 1.5f))
			{
				int count = list.Count;
				Vector3[] array = new Vector3[4]
				{
					vector4 - vector2 - vector3,
					vector4 - vector2 + vector3,
					vector4 + vector2 + vector3,
					vector4 + vector2 - vector3
				};
				foreach (Vector3 position in array)
				{
					list.Add(runway.transform.InverseTransformPoint(position));
				}
				bool flag = Vector3.Cross(list[count + 1] - list[count], list[count + 2] - list[count]).y > 0f;
				list2.AddRange((!flag) ? new int[6]
				{
					count,
					count + 2,
					count + 1,
					count,
					count + 3,
					count + 2
				} : new int[6]
				{
					count,
					count + 1,
					count + 2,
					count,
					count + 2,
					count + 3
				});
				if (meshFilter.TryGetComponent<Collider>(out var component2))
				{
					forestServiceApron.slabs.Add(component2);
				}
				if (component.sharedMaterial.HasProperty("_Color"))
				{
					baseColor = component.sharedMaterial.color;
				}
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		GameObject gameObject = new GameObject("Forest service pavement", typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(runway.transform, worldPositionStays: false);
		forestServiceApron.mesh = new Mesh
		{
			name = "Existing service slabs"
		};
		forestServiceApron.mesh.SetVertices(list);
		forestServiceApron.mesh.SetTriangles(list2, 0);
		forestServiceApron.mesh.RecalculateNormals();
		Bounds bounds2 = forestServiceApron.mesh.bounds;
		List<Vector2> list3 = new List<Vector2>(list.Count);
		foreach (Vector3 item in list)
		{
			list3.Add(new Vector2((item.x - bounds2.min.x) / bounds2.size.x, (item.z - bounds2.min.z) / bounds2.size.z));
		}
		forestServiceApron.mesh.SetUVs(0, list3);
		Shader shader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Sprites/Default");
		}
		forestServiceApron.texture = Bake(bounds2, runway, airport, seed, baseColor);
		forestServiceApron.material = new Material(shader)
		{
			name = "Forest service pavement",
			mainTexture = forestServiceApron.texture,
			color = Color.white
		};
		gameObject.GetComponent<MeshFilter>().sharedMesh = forestServiceApron.mesh;
		MeshRenderer component3 = gameObject.GetComponent<MeshRenderer>();
		component3.sharedMaterial = forestServiceApron.material;
		component3.shadowCastingMode = ShadowCastingMode.Off;
		SurfaceHandling.Mesh(gameObject, SurfaceKind.Asphalt);
	}

	private static Texture2D Bake(Bounds b, RunwayGenerator rw, Airport airport, int seed, Color baseColor)
	{
		int num = Mathf.Clamp(Mathf.CeilToInt(b.size.x * 2f), 32, 512);
		int num2 = Mathf.Clamp(Mathf.CeilToInt(b.size.z * 2f), 32, 512);
		Color32[] array = new Color32[num * num2];
		bool flag = StockRunwayVerge.TryServicePoint(rw, airport, out var local);
		bool flag2 = airport.data.name == "Hospital";
		float num3 = (float)(seed & 0xFF) * 0.29f;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num4 = b.min.x + ((float)j + 0.5f) * b.size.x / (float)num;
				float num5 = b.min.z + ((float)i + 0.5f) * b.size.z / (float)num2;
				float num6 = Mathf.PerlinNoise(num4 * 0.88f + num3, num5 * 0.68f);
				float num7 = Mathf.PerlinNoise(num4 * 0.14f + num3, num5 * 0.13f);
				float num8 = 0.96f + 0.16f * (num7 - 0.5f) + 0.12f * (num6 - 0.5f);
				float num9 = (airport.data.baseAirport ? (b.center.x + 0.16f * b.size.x) : local.x);
				float num10 = Mathf.Abs(Mathf.Abs(num4 - num9) - 2f);
				float b2 = Mathf.Abs(Mathf.Abs(num5 - local.y) - 1.8f);
				float num11 = (flag ? Mathf.Min(num10, b2) : num10);
				num8 -= (flag2 ? 0.065f : 0.105f) * (0.65f + 0.35f * num7) / (1f + num11 * num11);
				if (flag2)
				{
					float num12 = Mathf.Floor((num4 + num3) / 7.2f);
					float num13 = num5 + num3 + 4.7f * Mathf.Repeat(num12, 2f);
					float num14 = Mathf.Min(Mathf.Abs(Mathf.Repeat(num4 + num3 + 3.6f, 7.2f) - 3.6f), Mathf.Abs(Mathf.Repeat(num13 + 6.1f, 12.2f) - 6.1f));
					num8 += 0.025f * (Mathf.PerlinNoise(num12 + 38f, Mathf.Floor(num13 / 12.2f) + 64f) - 0.5f);
					num8 -= 0.036f * Mathf.Clamp01(1f - num14 / 0.18f);
				}
				Color color = baseColor * num8;
				color.a = Mathf.Clamp01((Mathf.Abs(num4) - rw.runwaySize.x * 0.5f) * 2f);
				array[i * num + j] = color;
			}
		}
		Texture2D texture2D = new Texture2D(num, num2, TextureFormat.RGBA32, mipChain: true);
		texture2D.name = "Ground service traffic";
		texture2D.wrapMode = TextureWrapMode.Clamp;
		texture2D.filterMode = FilterMode.Trilinear;
		texture2D.anisoLevel = 8;
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		return texture2D;
	}

	private void OnDestroy()
	{
		if ((bool)mesh)
		{
			Object.Destroy(mesh);
		}
		if ((bool)material)
		{
			Object.Destroy(material);
		}
		if ((bool)texture)
		{
			Object.Destroy(texture);
		}
	}
}
