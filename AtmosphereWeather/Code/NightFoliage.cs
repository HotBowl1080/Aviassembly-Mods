using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Atmosphere;

internal sealed class NightFoliage
{
	private sealed class Binding
	{
		public MeshFilter Filter;

		public MeshRenderer Renderer;

		public Mesh Original;

		public Material Native;

		public Material Replacement;

		public Mesh Lit;
	}

	private readonly Dictionary<RunwayGenerator, int> surveyed = new Dictionary<RunwayGenerator, int>();

	private readonly List<RunwayGenerator> expired = new List<RunwayGenerator>();

	private readonly HashSet<MeshRenderer> bound = new HashSet<MeshRenderer>();

	private readonly List<MeshRenderer> found = new List<MeshRenderer>();

	private readonly List<Binding> blades = new List<Binding>();

	private readonly Dictionary<(Mesh, Texture), Mesh> geometry = new Dictionary<(Mesh, Texture), Mesh>();

	private readonly Dictionary<Texture, GrassBladeOutline> outlines = new Dictionary<Texture, GrassBladeOutline>();

	private readonly Dictionary<Material, Material> surfaces = new Dictionary<Material, Material>();

	private readonly Dictionary<Material, Material> fallbacks = new Dictionary<Material, Material>();

	private Texture2D leafDetail;

	private Color32[] rootTones;

	private Color32[] blendedTones;

	private float detailDaylight = -1f;

	private float previous = -1f;

	private bool dirty;

	private static readonly int Albedo = Shader.PropertyToID("_Color");

	private static readonly int Emission = Shader.PropertyToID("_Emission");

	private static bool Grass(Material m)
	{
		if ((bool)m && (bool)m.shader)
		{
			return m.shader.name == "Unlit/Grass";
		}
		return false;
	}

	internal void Track(RunwayGenerator[] strips)
	{
		expired.Clear();
		foreach (KeyValuePair<RunwayGenerator, int> item in surveyed)
		{
			if (!item.Key)
			{
				expired.Add(item.Key);
			}
		}
		foreach (RunwayGenerator item2 in expired)
		{
			surveyed.Remove(item2);
		}
		bound.RemoveWhere((MeshRenderer renderer) => !renderer);
		blades.RemoveAll((Binding blade) => !blade.Renderer);
		foreach (RunwayGenerator runwayGenerator in strips)
		{
			if ((bool)runwayGenerator)
			{
				int childCount = runwayGenerator.transform.childCount;
				if (!surveyed.TryGetValue(runwayGenerator, out var value) || value != childCount)
				{
					surveyed[runwayGenerator] = childCount;
					Track(runwayGenerator.transform);
				}
			}
		}
	}

	internal void Track(Transform root)
	{
		root.GetComponentsInChildren(includeInactive: true, found);
		foreach (MeshRenderer item in found)
		{
			Material sharedMaterial = item.sharedMaterial;
			if (Grass(sharedMaterial) && item.TryGetComponent<MeshFilter>(out var component) && (bool)component.sharedMesh && bound.Add(item))
			{
				blades.Add(new Binding
				{
					Filter = component,
					Renderer = item,
					Original = component.sharedMesh,
					Native = sharedMaterial
				});
				dirty = true;
			}
		}
	}

	internal void Apply(float daylight)
	{
		if (!dirty && Mathf.Abs(daylight - previous) < 0.0001f)
		{
			return;
		}
		bool flag = daylight < 0.9998f;
		bool num = dirty || previous < 0f || flag != previous < 0.9998f;
		previous = daylight;
		if (num)
		{
			for (int num2 = blades.Count - 1; num2 >= 0; num2--)
			{
				Binding binding = blades[num2];
				if (!binding.Filter || !binding.Renderer || !binding.Native)
				{
					blades.RemoveAt(num2);
				}
				else if (!flag)
				{
					Unbind(binding);
				}
				else if (!(binding.Renderer.sharedMaterial != binding.Native) && !(binding.Filter.sharedMesh != binding.Original))
				{
					Texture mainTexture = binding.Native.mainTexture;
					(Mesh, Texture) key = (binding.Original, mainTexture);
					if (!geometry.TryGetValue(key, out binding.Lit))
					{
						try
						{
							if ((bool)mainTexture && !outlines.TryGetValue(mainTexture, out var _))
							{
								outlines.Add(mainTexture, GrassBladeOutline.Read(mainTexture));
							}
							if ((bool)mainTexture && outlines[mainTexture] != null)
							{
								binding.Lit = LightableMesh(binding.Original, binding.Filter.transform.InverseTransformDirection(Vector3.up), outlines[mainTexture]);
							}
						}
						catch (Exception ex)
						{
							Debug.LogWarning("Atmosphere grass mesh: " + ex.Message);
						}
						geometry.Add(key, binding.Lit);
					}
					Shader shader = Shader.Find("Legacy Shaders/VertexLit");
					bool flag2 = (bool)binding.Lit && (bool)shader && shader.isSupported;
					Dictionary<Material, Material> dictionary = (flag2 ? surfaces : fallbacks);
					if (!dictionary.TryGetValue(binding.Native, out binding.Replacement))
					{
						binding.Replacement = (flag2 ? GrassSurface(binding.Native, shader) : new Material(binding.Native));
						dictionary.Add(binding.Native, binding.Replacement);
					}
					if (flag2)
					{
						binding.Filter.sharedMesh = binding.Lit;
					}
					binding.Renderer.sharedMaterial = binding.Replacement;
				}
			}
		}
		if (flag)
		{
			float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.995f, daylight));
			if ((bool)leafDetail && (Mathf.Abs(num3 - detailDaylight) > 0.03f || (num3 == 1f && detailDaylight != 1f) || (num3 == 0f && detailDaylight != 0f)))
			{
				for (int i = 0; i < rootTones.Length; i++)
				{
					blendedTones[i] = Color32.Lerp(rootTones[i], Color.white, num3);
				}
				leafDetail.SetPixels32(blendedTones);
				leafDetail.Apply(updateMipmaps: false, makeNoLongerReadable: false);
				detailDaylight = num3;
			}
			foreach (KeyValuePair<Material, Material> surface in surfaces)
			{
				if ((bool)surface.Key)
				{
					Color color = surface.Key.GetColor(Albedo);
					Color value2 = new Color(color.r * 0.205f, color.g * 0.295f, color.b * 0.36f, color.a) * (1f - num3);
					value2.a = color.a;
					surface.Value.SetColor(Albedo, value2);
					surface.Value.SetColor(Emission, color * num3);
				}
			}
			foreach (KeyValuePair<Material, Material> fallback in fallbacks)
			{
				if ((bool)fallback.Key)
				{
					Color color2 = fallback.Key.GetColor(Albedo);
					Color value3 = color2 * Mathf.Lerp(0.058f, 1f, daylight);
					value3.a = color2.a;
					fallback.Value.SetColor(Albedo, value3);
				}
			}
		}
		dirty = false;
	}

	private Material GrassSurface(Material native, Shader shader)
	{
		Material material = new Material(shader)
		{
			name = "Atmosphere grass under scene lights"
		};
		material.SetColor("_SpecColor", Color.black);
		material.SetColor(Emission, Color.black);
		material.enableInstancing = native.enableInstancing;
		if (!leafDetail)
		{
			leafDetail = new Texture2D(16, 32, TextureFormat.RGB24, mipChain: false, linear: true)
			{
				name = "Grass root shading",
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear
			};
			rootTones = new Color32[512];
			blendedTones = new Color32[rootTones.Length];
			for (int i = 0; i < 32; i++)
			{
				for (int j = 0; j < 16; j++)
				{
					float num = Mathf.SmoothStep(0f, 1f, (float)i / 31f);
					float num2 = 0.5f + 0.5f * Mathf.Cos((float)j * 1.73f + num * 0.8f);
					float num3 = Mathf.Lerp(0.42f, 0.87f, num) + 0.09f * num2;
					rootTones[i * 16 + j] = new Color(num3, num3, num3, 1f);
				}
			}
			leafDetail.SetPixels32(rootTones);
			leafDetail.Apply(updateMipmaps: false, makeNoLongerReadable: false);
			detailDaylight = 0f;
		}
		material.mainTexture = leafDetail;
		return material;
	}

	private static byte[] Buffer(Mesh mesh, VertexAttribute attribute)
	{
		int vertexAttributeStream = mesh.GetVertexAttributeStream(attribute);
		using GraphicsBuffer graphicsBuffer = mesh.GetVertexBuffer(vertexAttributeStream);
		byte[] array = new byte[graphicsBuffer.count * graphicsBuffer.stride];
		graphicsBuffer.GetData(array);
		return array;
	}

	private static float Component(byte[] bytes, int offset, VertexAttributeFormat format)
	{
		if (format != VertexAttributeFormat.Float16)
		{
			return BitConverter.ToSingle(bytes, offset);
		}
		return Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, offset));
	}

	private static Mesh LightableMesh(Mesh source, Vector3 up, GrassBladeOutline outline)
	{
		if (source.subMeshCount != 1 || source.GetTopology(0) != MeshTopology.Triangles || !source.HasVertexAttribute(VertexAttribute.TexCoord0))
		{
			return null;
		}
		Vector3[] array;
		Vector2[] array2;
		int[] array3;
		if (source.isReadable)
		{
			array = source.vertices;
			array2 = source.uv;
			array3 = source.GetTriangles(0);
		}
		else
		{
			VertexAttributeFormat vertexAttributeFormat = source.GetVertexAttributeFormat(VertexAttribute.Position);
			VertexAttributeFormat vertexAttributeFormat2 = source.GetVertexAttributeFormat(VertexAttribute.TexCoord0);
			if (!Floats(vertexAttributeFormat) || !Floats(vertexAttributeFormat2))
			{
				return null;
			}
			byte[] array4 = Buffer(source, VertexAttribute.Position);
			int vertexAttributeStream = source.GetVertexAttributeStream(VertexAttribute.Position);
			int vertexAttributeStream2 = source.GetVertexAttributeStream(VertexAttribute.TexCoord0);
			byte[] bytes = ((vertexAttributeStream == vertexAttributeStream2) ? array4 : Buffer(source, VertexAttribute.TexCoord0));
			int vertexAttributeOffset = source.GetVertexAttributeOffset(VertexAttribute.Position);
			int vertexAttributeOffset2 = source.GetVertexAttributeOffset(VertexAttribute.TexCoord0);
			int vertexBufferStride = source.GetVertexBufferStride(vertexAttributeStream);
			int vertexBufferStride2 = source.GetVertexBufferStride(vertexAttributeStream2);
			int num = ((vertexAttributeFormat == VertexAttributeFormat.Float32) ? 4 : 2);
			int num2 = ((vertexAttributeFormat2 == VertexAttributeFormat.Float32) ? 4 : 2);
			array = new Vector3[source.vertexCount];
			array2 = new Vector2[source.vertexCount];
			for (int i = 0; i < array.Length; i++)
			{
				int num3 = i * vertexBufferStride + vertexAttributeOffset;
				int num4 = i * vertexBufferStride2 + vertexAttributeOffset2;
				array[i] = new Vector3(Component(array4, num3, vertexAttributeFormat), Component(array4, num3 + num, vertexAttributeFormat), Component(array4, num3 + 2 * num, vertexAttributeFormat));
				array2[i] = new Vector2(Component(bytes, num4, vertexAttributeFormat2), Component(bytes, num4 + num2, vertexAttributeFormat2));
			}
			SubMeshDescriptor subMesh = source.GetSubMesh(0);
			array3 = new int[subMesh.indexCount];
			using GraphicsBuffer graphicsBuffer = source.GetIndexBuffer();
			byte[] array5 = new byte[graphicsBuffer.count * graphicsBuffer.stride];
			graphicsBuffer.GetData(array5);
			int num5 = ((source.indexFormat == IndexFormat.UInt16) ? 2 : 4);
			for (int j = 0; j < array3.Length; j++)
			{
				int startIndex = (subMesh.indexStart + j) * num5;
				array3[j] = subMesh.baseVertex + ((num5 == 2) ? BitConverter.ToUInt16(array5, startIndex) : BitConverter.ToInt32(array5, startIndex));
			}
		}
		if (array3.Length % 6 != 0)
		{
			return null;
		}
		int num6 = array3.Length / 6;
		int count = outline.Uv.Count;
		Vector3[] array6 = new Vector3[num6 * count];
		Vector3[] array7 = new Vector3[array6.Length];
		Vector2[] array8 = new Vector2[array6.Length];
		int[] array9 = new int[2 * num6 * outline.Indices.Count];
		int num7 = 0;
		up.Normalize();
		float a = float.PositiveInfinity;
		float num8 = float.NegativeInfinity;
		Vector3[] array10 = array;
		for (int k = 0; k < array10.Length; k++)
		{
			float b = Vector3.Dot(array10[k], up);
			a = Mathf.Min(a, b);
			num8 = Mathf.Max(num8, b);
		}
		for (int l = 0; l < num6; l++)
		{
			int num9 = array3[6 * l];
			int num10 = array3[6 * l + 1];
			int num11 = array3[6 * l + 2];
			Vector2 vector = array2[num10] - array2[num9];
			Vector2 vector2 = array2[num11] - array2[num9];
			float num12 = vector.x * vector2.y - vector.y * vector2.x;
			if (Mathf.Abs(num12) < 1E-05f)
			{
				return null;
			}
			for (int m = 0; m < count; m++)
			{
				Vector2 vector3 = outline.Uv[m];
				Vector2 vector4 = vector3 - array2[num9];
				float num13 = (vector4.x * vector2.y - vector4.y * vector2.x) / num12;
				float num14 = (vector.x * vector4.y - vector.y * vector4.x) / num12;
				int num15 = l * count + m;
				Vector3 vector5 = (array6[num15] = array[num9] + num13 * (array[num10] - array[num9]) + num14 * (array[num11] - array[num9]));
				Vector3 normalized = Vector3.ProjectOnPlane(vector5 - source.bounds.center, up).normalized;
				float num16 = Mathf.InverseLerp(a, num8, Vector3.Dot(vector5, up));
				array8[num15] = new Vector2(vector3.x, num16);
				array7[num15] = (up * Mathf.Lerp(0.38f, 1.3f, num16) + normalized * 0.65f).normalized;
			}
			for (int n = 0; n < outline.Indices.Count; n += 3)
			{
				int num17 = l * count;
				int num18 = num17 + outline.Indices[n];
				int num19 = num17 + outline.Indices[n + 1];
				int num20 = num17 + outline.Indices[n + 2];
				array9[num7++] = num18;
				array9[num7++] = num19;
				array9[num7++] = num20;
				array9[num7++] = num20;
				array9[num7++] = num19;
				array9[num7++] = num18;
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "Atmosphere shaded grass blades";
		mesh.indexFormat = source.indexFormat;
		mesh.vertices = array6;
		mesh.normals = array7;
		mesh.uv = array8;
		mesh.triangles = array9;
		mesh.bounds = source.bounds;
		mesh.UploadMeshData(markNoLongerReadable: true);
		return mesh;
		static bool Floats(VertexAttributeFormat f)
		{
			if (f != VertexAttributeFormat.Float32)
			{
				return f == VertexAttributeFormat.Float16;
			}
			return true;
		}
	}

	private static void Unbind(Binding b)
	{
		if ((bool)b.Renderer && (bool)b.Replacement && b.Renderer.sharedMaterial == b.Replacement)
		{
			b.Renderer.sharedMaterial = b.Native;
		}
		if ((bool)b.Filter && (bool)b.Lit && b.Filter.sharedMesh == b.Lit)
		{
			b.Filter.sharedMesh = b.Original;
		}
	}

	internal void Restore()
	{
		foreach (Binding blade in blades)
		{
			Unbind(blade);
		}
		foreach (Material value in surfaces.Values)
		{
			UnityEngine.Object.Destroy(value);
		}
		foreach (Material value2 in fallbacks.Values)
		{
			UnityEngine.Object.Destroy(value2);
		}
		foreach (Mesh value3 in geometry.Values)
		{
			if ((bool)value3)
			{
				UnityEngine.Object.Destroy(value3);
			}
		}
		if ((bool)leafDetail)
		{
			UnityEngine.Object.Destroy(leafDetail);
		}
		leafDetail = null;
		rootTones = null;
		blendedTones = null;
		detailDaylight = -1f;
		surveyed.Clear();
		expired.Clear();
		bound.Clear();
		blades.Clear();
		geometry.Clear();
		outlines.Clear();
		surfaces.Clear();
		fallbacks.Clear();
		found.Clear();
		previous = -1f;
		dirty = false;
	}
}
