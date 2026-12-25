using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class WingCatalogExporter
{
	[Serializable]
	public sealed class Catalog
	{
		public int schemaVersion = 1;

		public string coverage = "Loaded Wing assets; verify against the game's part catalog.";

		public List<Entry> wings = new List<Entry>();

		public List<string> warnings = new List<string>();
	}

	[Serializable]
	public sealed class Entry
	{
		public string id;

		public string name;

		public List<Shape> meshes = new List<Shape>();
	}

	[Serializable]
	public sealed class Shape
	{
		public string name;

		public string role;

		public float[] positions;

		public float[] normals;

		public List<SubMesh> submeshes = new List<SubMesh>();
	}

	[Serializable]
	public sealed class SubMesh
	{
		public int[] triangles;
	}

	public static Catalog Capture()
	{
		Catalog catalog = new Catalog();
		HashSet<string> hashSet = new HashSet<string>();
		Wing[] array = Resources.FindObjectsOfTypeAll<Wing>();
		foreach (Wing wing in array)
		{
			if (!wing)
			{
				continue;
			}
			string text = wing.name.Replace("(Clone)", "").Trim();
			MeshFilter component = wing.GetComponent<MeshFilter>();
			string text2 = text + "|" + (((bool)component && (bool)component.sharedMesh) ? (component.sharedMesh.name + "|" + component.sharedMesh.vertexCount) : "children");
			if (!hashSet.Add(text2))
			{
				continue;
			}
			Entry entry = new Entry
			{
				id = text2,
				name = text
			};
			List<Transform> list = new List<Transform>();
			WingVisual[] componentsInChildren = wing.GetComponentsInChildren<WingVisual>(includeInactive: true);
			foreach (WingVisual wingVisual in componentsInChildren)
			{
				if ((bool)wingVisual.controlSurface)
				{
					list.Add(wingVisual.controlSurface);
				}
			}
			MeshFilter[] componentsInChildren2 = wing.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren2)
			{
				Mesh sharedMesh = meshFilter.sharedMesh;
				if (!sharedMesh || !sharedMesh.isReadable)
				{
					catalog.warnings.Add(text + "/" + meshFilter.name + ": mesh is not readable");
					continue;
				}
				Matrix4x4 matrix4x = wing.transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
				Matrix4x4 transpose = matrix4x.inverse.transpose;
				Vector3[] vertices = sharedMesh.vertices;
				Vector3[] normals = sharedMesh.normals;
				Shape shape = new Shape();
				shape.name = meshFilter.name;
				shape.role = "wing";
				shape.positions = new float[vertices.Length * 3];
				shape.normals = new float[vertices.Length * 3];
				Shape shape2 = shape;
				foreach (Transform item in list)
				{
					if (meshFilter.transform == item || meshFilter.transform.IsChildOf(item))
					{
						shape2.role = "aileron";
					}
				}
				for (int l = 0; l < vertices.Length; l++)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(vertices[l]);
					Vector3 vector2 = ((normals.Length == vertices.Length) ? transpose.MultiplyVector(normals[l]).normalized : Vector3.zero);
					shape2.positions[l * 3] = vector.x;
					shape2.positions[l * 3 + 1] = vector.y;
					shape2.positions[l * 3 + 2] = vector.z;
					shape2.normals[l * 3] = vector2.x;
					shape2.normals[l * 3 + 1] = vector2.y;
					shape2.normals[l * 3 + 2] = vector2.z;
				}
				bool flag = matrix4x.determinant < 0f;
				for (int m = 0; m < sharedMesh.subMeshCount; m++)
				{
					int[] triangles = sharedMesh.GetTriangles(m);
					if (flag)
					{
						for (int n = 0; n < triangles.Length; n += 3)
						{
							int num = triangles[n + 1];
							triangles[n + 1] = triangles[n + 2];
							triangles[n + 2] = num;
						}
					}
					shape2.submeshes.Add(new SubMesh
					{
						triangles = triangles
					});
				}
				entry.meshes.Add(shape2);
			}
			if (entry.meshes.Count > 0)
			{
				catalog.wings.Add(entry);
			}
		}
		catalog.wings.Sort((Entry a, Entry b) => StringComparer.OrdinalIgnoreCase.Compare(a.name, b.name));
		return catalog;
	}

	public static void Export(string absolutePath)
	{
		if (!Path.IsPathRooted(absolutePath))
		{
			throw new ArgumentException("Use an absolute catalog path");
		}
		File.WriteAllText(absolutePath, JsonUtility.ToJson(Capture(), prettyPrint: true));
	}
}
