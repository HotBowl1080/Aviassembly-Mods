using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Performance240;

internal sealed class SortedMist : MonoBehaviour
{
	private sealed class Slice
	{
		internal Mesh mesh;

		internal MeshRenderer renderer;

		internal readonly Vector3[] vertices = new Vector3[25];

		internal readonly Color32[] colors = new Color32[25];
	}

	private const string AtmosphereId = "rylan.aviassembly.atmosphere";

	private const int Side = 5;

	private const int Count = 25;

	private static readonly List<SortedMist> instances = new List<SortedMist>();

	private static readonly int[] triangles = MakeTriangles();

	private Camera owner;

	private MeshRenderer original;

	private Material material;

	private Slice[] slices;

	internal static void Install(Harmony harmony)
	{
		if (Chainloader.PluginInfos.TryGetValue("rylan.aviassembly.atmosphere", out var value) && !(value.Metadata.Version != new Version(0, 7, 0)))
		{
			Type type = value.Instance.GetType().Assembly.GetType("Aviassembly.Atmosphere.LowCloudMist");
			if (!(type == null))
			{
				harmony.Patch(AccessTools.DeclaredMethod(type, "Draw", new Type[3]
				{
					typeof(Camera),
					typeof(float),
					typeof(float)
				}), null, new HarmonyMethod(typeof(SortedMist), "AfterDraw"));
			}
		}
	}

	private static void AfterDraw(Camera __0, GameObject ___field, Vector3[] ___vertices, Color32[] ___colors)
	{
		if ((bool)___field && ___field.activeSelf && ___vertices.Length == 325 && ___colors.Length == ___vertices.Length)
		{
			if (!___field.TryGetComponent<SortedMist>(out var component))
			{
				component = ___field.AddComponent<SortedMist>();
				component.Initialize(___vertices.Length / 25);
			}
			component.owner = __0;
			component.CopySlices(___vertices, ___colors);
		}
	}

	private void Initialize(int count)
	{
		original = GetComponent<MeshRenderer>();
		material = new Material(original.sharedMaterial)
		{
			renderQueue = 3000
		};
		slices = new Slice[count];
		for (int i = 0; i < count; i++)
		{
			GameObject gameObject = new GameObject("Mist layer " + i, typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.layer = base.gameObject.layer;
			gameObject.transform.SetParent(transform, worldPositionStays: false);
			Slice slice = (slices[i] = new Slice());
			slice.mesh = new Mesh
			{
				name = gameObject.name
			};
			slice.mesh.MarkDynamic();
			slice.mesh.vertices = slice.vertices;
			slice.mesh.triangles = triangles;
			gameObject.GetComponent<MeshFilter>().sharedMesh = slice.mesh;
			slice.renderer = gameObject.GetComponent<MeshRenderer>();
			slice.renderer.sharedMaterial = material;
			slice.renderer.shadowCastingMode = ShadowCastingMode.Off;
			slice.renderer.receiveShadows = false;
			slice.renderer.allowOcclusionWhenDynamic = false;
		}
		original.enabled = false;
		instances.Add(this);
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine(Camera.onPreCull, new Camera.CameraCallback(Align));
	}

	private void Align(Camera camera)
	{
		if (camera == owner && isActiveAndEnabled)
		{
			transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
		}
	}

	private static int[] MakeTriangles()
	{
		int[] array = new int[96];
		int num = 0;
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				int num2 = i * 5 + j;
				array[num++] = num2;
				array[num++] = num2 + 5;
				array[num++] = num2 + 5 + 1;
				array[num++] = num2;
				array[num++] = num2 + 5 + 1;
				array[num++] = num2 + 1;
			}
		}
		return array;
	}

	private void CopySlices(Vector3[] vertices, Color32[] colors)
	{
		for (int i = 0; i < slices.Length; i++)
		{
			int num = i * 25;
			Slice slice = slices[i];
			bool flag = vertices[num] != vertices[num + 25 - 1];
			if (slice.renderer.enabled != flag)
			{
				slice.renderer.enabled = flag;
			}
			if (!flag)
			{
				continue;
			}
			if (Changed(vertices[num], slice.vertices[0]) || Changed(vertices[num + 5 - 1], slice.vertices[4]) || Changed(vertices[num + 25 - 1], slice.vertices[24]))
			{
				Array.Copy(vertices, num, slice.vertices, 0, 25);
				slice.mesh.vertices = slice.vertices;
				slice.mesh.RecalculateBounds();
			}
			for (int j = 0; j < 25; j++)
			{
				if (!colors[num + j].Equals(slice.colors[j]))
				{
					Array.Copy(colors, num, slice.colors, 0, 25);
					slice.mesh.colors32 = slice.colors;
					break;
				}
			}
		}
	}

	private static bool Changed(Vector3 a, Vector3 b)
	{
		return (a - b).sqrMagnitude > 1E-06f;
	}

	internal static void RestoreAll()
	{
		for (int num = instances.Count - 1; num >= 0; num--)
		{
			if ((bool)instances[num])
			{
				UnityEngine.Object.DestroyImmediate(instances[num]);
			}
		}
	}

	private void OnDestroy()
	{
		Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove(Camera.onPreCull, new Camera.CameraCallback(Align));
		instances.Remove(this);
		if ((bool)original)
		{
			original.enabled = true;
		}
		if (slices != null)
		{
			Slice[] array = slices;
			foreach (Slice slice in array)
			{
				if ((bool)slice?.renderer)
				{
					slice.renderer.enabled = false;
					UnityEngine.Object.Destroy(slice.renderer.gameObject);
				}
				if ((bool)slice?.mesh)
				{
					UnityEngine.Object.Destroy(slice.mesh);
				}
			}
		}
		if ((bool)material)
		{
			UnityEngine.Object.Destroy(material);
		}
	}
}
