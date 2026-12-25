using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestLensOptics
{
	private const int Tile = 32;

	private const int Steps = 24;

	private const float Support = 2.35f;

	internal readonly int Capacity;

	private readonly Mesh mesh;

	private readonly Vector3[] positions;

	private readonly Color32[] colors;

	private readonly Vector2[] uv;

	private int count;

	private int drawnCount = -1;

	private bool geometryChanged;

	private bool colorChanged;

	private bool uvChanged;

	public ForestLensOptics(int lamps, float radius)
	{
		Capacity = lamps;
		positions = new Vector3[4 * lamps];
		colors = new Color32[positions.Length];
		uv = new Vector2[positions.Length];
		int[] array = new int[6 * lamps];
		for (int i = 0; i < lamps; i++)
		{
			int num = i * 4;
			int num2 = i * 6;
			array[num2] = num;
			array[num2 + 1] = num + 1;
			array[num2 + 2] = num + 2;
			array[num2 + 3] = num;
			array[num2 + 4] = num + 2;
			array[num2 + 5] = num + 3;
		}
		mesh = new Mesh
		{
			name = "Runway filtered lenses"
		};
		mesh.MarkDynamic();
		mesh.vertices = positions;
		mesh.triangles = array;
		mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (2f * radius + 150f));
	}

	private static float Kernel(float x)
	{
		x = Mathf.Abs(x);
		if (x < 0.5f)
		{
			return 0.75f - x * x;
		}
		if (!(x < 1.5f))
		{
			return 0f;
		}
		return 0.5f * (1.5f - x) * (1.5f - x);
	}

	internal static Texture2D MakeAtlas()
	{
		int num = 800;
		Texture2D texture2D = new Texture2D(num, 32, TextureFormat.RGBA32, mipChain: false, linear: true)
		{
			name = "Runway lens and prism footprints",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear
		};
		Color32[] array = new Color32[num * 32];
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				float u = (2f * (float)j / 31f - 1f) * 2.35f;
				float v = (2f * (float)i / 31f - 1f) * 2.35f;
				float a = (Sample(-0.22f, 0f) + Sample(0.22f, 0f) + Sample(0f, -0.13f) + Sample(0f, 0.13f)) * 0.25f;
				float b = (Sample(-0.4f, -0.14f) + Sample(0.4f, -0.14f) + Sample(0f, 0.28f)) / 3f;
				for (int k = 0; k <= 24; k++)
				{
					array[i * num + k * 32 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)Mathf.RoundToInt(255f * Mathf.Lerp(a, b, (float)k / 24f)));
				}
				float Sample(float dx, float dy)
				{
					return Kernel(u - dx) * Kernel(v - dy);
				}
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return texture2D;
	}

	internal void Begin()
	{
		count = 0;
		geometryChanged = (colorChanged = (uvChanged = false));
	}

	internal void Add(Vector3 center, Color32 color, Vector3 right, Vector3 up, float metresPerPixel, float fixturePixels, float prism, float contribution)
	{
		float num = 2.35f * metresPerPixel;
		int num2 = count * 4;
		float num3 = 0.015f * metresPerPixel;
		float num4 = num3 * num3 * Mathf.Min(right.sqrMagnitude, up.sqrMagnitude);
		right *= num * Mathf.Max(1f, 0.18f * fixturePixels);
		up *= num * Mathf.Max(1f, 0.035f * fixturePixels);
		Vector3 vector = center - right - up;
		Vector3 vector2 = center - right + up;
		Vector3 vector3 = center + right + up;
		if ((positions[num2] - vector).sqrMagnitude > num4 || (positions[num2 + 1] - vector2).sqrMagnitude > num4 || (positions[num2 + 2] - vector3).sqrMagnitude > num4)
		{
			positions[num2] = vector;
			positions[num2 + 1] = vector2;
			positions[num2 + 2] = vector3;
			positions[num2 + 3] = center + right - up;
			geometryChanged = true;
		}
		int num5 = Mathf.RoundToInt(prism * 24f);
		float num6 = ((float)num5 + 1f / 64f) / 25f;
		float x = ((float)(num5 + 1) - 1f / 64f) / 25f;
		if (uv[num2].x != num6)
		{
			uv[num2] = new Vector2(num6, 1f / 64f);
			uv[num2 + 1] = new Vector2(num6, 63f / 64f);
			uv[num2 + 2] = new Vector2(x, 63f / 64f);
			uv[num2 + 3] = new Vector2(x, 1f / 64f);
			uvChanged = true;
		}
		color.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(contribution * Mathf.Min(1f, 0.24f + 0.54f * fixturePixels)));
		Color32 color2 = colors[num2];
		if (color2.a != color.a || color2.g != color.g || color2.r != color.r || color2.b != color.b)
		{
			colors[num2] = (colors[num2 + 1] = (colors[num2 + 2] = (colors[num2 + 3] = color)));
			colorChanged = true;
		}
		count++;
	}

	internal void Draw(Matrix4x4 frame, Material material, int layer, Camera camera, MaterialPropertyBlock properties)
	{
		if (count != 0)
		{
			if (geometryChanged)
			{
				mesh.SetVertices(positions, 0, positions.Length, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
			}
			if (colorChanged)
			{
				mesh.SetColors(colors, 0, colors.Length, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
			}
			if (uvChanged)
			{
				mesh.SetUVs(0, uv, 0, uv.Length, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
			}
			if (count != drawnCount)
			{
				mesh.SetSubMesh(0, new SubMeshDescriptor(0, 6 * count)
				{
					bounds = mesh.bounds,
					vertexCount = 4 * count
				}, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
				drawnCount = count;
			}
			Graphics.DrawMesh(mesh, frame, material, layer, camera, 0, properties, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
		}
	}

	internal void Release()
	{
		Object.Destroy(mesh);
	}
}
