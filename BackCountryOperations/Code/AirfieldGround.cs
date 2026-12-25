using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal static class AirfieldGround
{
	internal static Color Gravel(float x, float z, float traffic)
	{
		float t = Mathf.PerlinNoise(x * 0.21f + 4f, z * 0.19f);
		return Color.Lerp(Color.Lerp(new Color(0.45f, 0.43f, 0.37f), new Color(0.56f, 0.53f, 0.45f), t), new Color(0.41f, 0.39f, 0.34f), traffic * 0.53f);
	}

	internal static void DistanceMeshes(GameObject group, Renderer near, Renderer far)
	{
		ShadowCastingMode shadowCastingMode = (far.shadowCastingMode = ShadowCastingMode.Off);
		near.shadowCastingMode = shadowCastingMode;
		Transform parent = group.transform.parent;
		if (!parent.TryGetComponent<AirfieldDetailRange>(out var component))
		{
			component = parent.gameObject.AddComponent<AirfieldDetailRange>();
		}
		component.Register(near, far);
	}

	internal static void GroundLod(GameObject surface, int columns, int rows, bool reverse, List<Mesh> owned)
	{
		Mesh sharedMesh = surface.GetComponent<MeshFilter>().sharedMesh;
		Vector3[] vertices = sharedMesh.vertices;
		Vector2[] uv = sharedMesh.uv;
		List<Vector3> list = new List<Vector3>();
		List<Vector2> list2 = new List<Vector2>();
		List<int> list3 = new List<int>();
		int num = (columns + 2) / 2;
		for (int i = 0; i <= rows / 2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				int num2 = Mathf.Min(2 * i, rows - 1) * columns + Mathf.Min(2 * j, columns - 1);
				int count = list.Count;
				list.Add(vertices[num2]);
				list2.Add(uv[num2]);
				if (i != 0 && j != 0)
				{
					int num3 = count - num - 1;
					int num4 = count - 1;
					int num5 = count - num;
					list3.AddRange((!reverse) ? new int[6] { num3, num4, count, num3, count, num5 } : new int[6] { num3, count, num4, num3, num5, count });
				}
			}
		}
		Mesh mesh = new Mesh
		{
			name = sharedMesh.name + " approach"
		};
		mesh.SetVertices(list);
		mesh.SetUVs(0, list2);
		mesh.SetTriangles(list3, 0);
		mesh.RecalculateNormals();
		owned.Add(mesh);
		GameObject gameObject = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(surface.transform, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer component = surface.GetComponent<MeshRenderer>();
		MeshRenderer component2 = gameObject.GetComponent<MeshRenderer>();
		component2.sharedMaterial = component.sharedMaterial;
		DistanceMeshes(surface, component, component2);
	}

	internal static Material GroundMaterial(string name, Mesh mesh, Color[] samples, int columns, int rows, out Texture2D map, int order = 0)
	{
		map = new Texture2D(columns, rows, TextureFormat.RGBA32, mipChain: true)
		{
			name = name,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		map.SetPixels(samples);
		map.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		Vector2[] array = new Vector2[samples.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new Vector2(((float)(i % columns) + 0.5f) / (float)columns, ((float)(i / columns) + 0.5f) / (float)rows);
		}
		mesh.uv = array;
		Shader shader = ((UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) ? Shader.Find("Legacy Shaders/Transparent/Diffuse") : null);
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Sprites/Default");
		}
		return new Material(shader)
		{
			name = name,
			mainTexture = map,
			color = Color.white,
			renderQueue = 3000 + order
		};
	}
}
