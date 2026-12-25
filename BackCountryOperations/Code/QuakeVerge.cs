using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal static class QuakeVerge
{
	internal static GameObject Build(Transform runway, float edge, float station, float extent, float run, int seed, List<Mesh> meshes, List<Texture2D> maps, List<Material> materials)
	{
		Vector3[] array = new Vector3[403];
		Color[] array2 = new Color[array.Length];
		List<int> list = new List<int>(2160);
		for (int i = 0; i < 31; i++)
		{
			float num = (float)i / 30f;
			float num2 = station + (num - 0.5f) * run;
			float num3 = Mathf.PerlinNoise(num * 5.7f + 20f, (float)seed * 0.87f);
			float num4 = Mathf.SmoothStep(0f, 1f, Mathf.Min(num, 1f - num) * 5f);
			float num5 = extent * Mathf.Lerp(0.32f, 1f, num4) * (0.64f + 0.58f * num3);
			for (int j = 0; j < 13; j++)
			{
				float num6 = (float)j / 12f;
				float num7 = edge + Mathf.Sign(edge) * (num6 * num5 - 0.075f);
				float num8 = num5 * num6 * (0.24f + 0.22f * (num3 - 0.5f));
				if (!Physics.Raycast(runway.TransformPoint(new Vector3(num7, 0f, num2 + num8)) + Vector3.up * 1.4f, Vector3.down, out var hitInfo, 3f, 64, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.73f)
				{
					return null;
				}
				float num9 = Mathf.PerlinNoise(num7 * 0.71f + (float)seed * 4f, num2 * 0.63f + num6 * 3f);
				float num10 = Mathf.SmoothStep(0.09f, 0.84f, num9);
				float num11 = num4 * Mathf.SmoothStep(0f, 1f, (1f - num6) * 2.6f) * (0.63f + 0.37f * num10);
				float num12 = Mathf.Sin(num6 * MathF.PI) * num11 * (0.044f + 0.057f * num9);
				int num13 = i * 13 + j;
				array[num13] = runway.InverseTransformPoint(hitInfo.point + Vector3.up * (0.036f + num12));
				Color a = Color.Lerp(new Color(0.39f, 0.355f, 0.3f), new Color(0.55f, 0.5f, 0.4f), num9);
				Color b = Color.Lerp(new Color(0.47f, 0.415f, 0.32f), new Color(0.56f, 0.48f, 0.36f), num3);
				array2[num13] = Color.Lerp(a, b, Mathf.SmoothStep(0f, 1f, num6));
				array2[num13].a = num11;
				if (i != 0 && j != 0)
				{
					int num14 = num13 - 13 - 1;
					int num15 = num13 - 1;
					int num16 = num13 - 13;
					if (edge < 0f)
					{
						list.AddRange(new int[6] { num14, num13, num15, num14, num16, num13 });
					}
					else
					{
						list.AddRange(new int[6] { num14, num15, num13, num14, num13, num16 });
					}
				}
			}
		}
		Mesh mesh = new Mesh
		{
			name = "Scoured runway shoulder",
			vertices = array
		};
		mesh.SetTriangles(list, 0);
		mesh.RecalculateNormals();
		meshes.Add(mesh);
		Material material = AirfieldGround.GroundMaterial("Scoured runway shoulder", mesh, array2, 13, 31, out var map, 1);
		maps.Add(map);
		materials.Add(material);
		GameObject gameObject = new GameObject("Scoured runway shoulder", typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(runway, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
		component.sharedMaterial = material;
		component.shadowCastingMode = ShadowCastingMode.Off;
		AirfieldGround.GroundLod(gameObject, 13, 31, edge < 0f, meshes);
		return gameObject;
	}
}
