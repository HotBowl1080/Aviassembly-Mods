using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Atmosphere;

internal sealed class WaterFog : MonoBehaviour
{
	private sealed class Tile
	{
		internal MeshRenderer Renderer;

		internal Material Original;

		internal Material Ordered;

		internal int Seen;
	}

	internal float Strength;

	private const int OceanQueue = 2990;

	private static readonly AccessTools.FieldRef<ChunckManager, Dictionary<Vector3, Chunk>> loaded = AccessTools.FieldRefAccess<ChunckManager, Dictionary<Vector3, Chunk>>("currentChunkMap");

	private static readonly int[] waterColors = new int[4]
	{
		Shader.PropertyToID("_ShallowColor"),
		Shader.PropertyToID("_DeepColor"),
		Shader.PropertyToID("_FoamColor"),
		Shader.PropertyToID("_SurfaceNoiseColor")
	};

	private Color lastTint;

	private readonly Dictionary<Chunk, Tile> tiles = new Dictionary<Chunk, Tile>();

	private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();

	private readonly List<Chunk> retired = new List<Chunk>();

	private int generation;

	private readonly List<Vector3> vertices = new List<Vector3>(128);

	private readonly List<Vector2> uvs = new List<Vector2>(128);

	private readonly List<Color> colors = new List<Color>(128);

	private readonly List<int> indices = new List<int>(192);

	private readonly Vector2[] viewport = new Vector2[4]
	{
		Vector2.zero,
		Vector2.right,
		Vector2.one,
		Vector2.up
	};

	private readonly Vector2[] clipped = new Vector2[8];

	private readonly Vector2[] band = new Vector2[8];

	private Camera view;

	private Mesh mesh;

	private MeshRenderer surfaceRenderer;

	private readonly Vector3[] corners = new Vector3[4];

	private Vector3 cameraUp;

	private float surfaceY;

	private Material material;

	private RenderTexture background;

	private CommandBuffer capture;

	private Matrix4x4 previousProjection;

	private Quaternion previousRotation;

	private float previousOffset;

	private float previousStrength;

	private float previousNear;

	private float previousFar;

	private bool hasSurface;

	private Vector3 origin;

	private Vector3 horizontal;

	private Vector3 vertical;

	private float height;

	private float side;

	private float farOpacity;

	private void Awake()
	{
		view = GetComponent<Camera>();
		material = new Material(Shader.Find("Sprites/Default"))
		{
			name = "Atmosphere ocean scattering",
			renderQueue = 2991
		};
		mesh = new Mesh
		{
			name = "Ocean visibility across the viewport"
		};
		mesh.MarkDynamic();
		GameObject gameObject = new GameObject("Ocean visibility", typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(transform, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		surfaceRenderer = gameObject.GetComponent<MeshRenderer>();
		surfaceRenderer.sharedMaterial = material;
		surfaceRenderer.shadowCastingMode = ShadowCastingMode.Off;
		surfaceRenderer.receiveShadows = false;
		surfaceRenderer.lightProbeUsage = LightProbeUsage.Off;
		surfaceRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
		surfaceRenderer.allowOcclusionWhenDynamic = false;
		surfaceRenderer.enabled = false;
	}

	private void PrepareCapture()
	{
		int num = Mathf.Max(1, view.scaledPixelWidth);
		int num2 = Mathf.Max(1, view.scaledPixelHeight);
		if (!background || background.width != num || background.height != num2)
		{
			ReleaseCapture();
			RenderTextureFormat format = (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.Default);
			background = new RenderTexture(num, num2, 0, format)
			{
				name = "Scene before native water",
				filterMode = FilterMode.Bilinear
			};
			background.Create();
			material.mainTexture = background;
			capture = new CommandBuffer
			{
				name = "Atmosphere capture before ocean"
			};
			capture.Blit(BuiltinRenderTextureType.CameraTarget, background);
			capture.SetRenderTarget(BuiltinRenderTextureType.CameraTarget, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
			view.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, capture);
		}
	}

	private void ReleaseCapture()
	{
		if (capture != null)
		{
			view.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, capture);
			capture.Release();
			capture = null;
		}
		if ((bool)background)
		{
			background.Release();
			Object.Destroy(background);
			background = null;
		}
	}

	private Vector3 Ray(Vector2 uv)
	{
		return origin + horizontal * uv.x + vertical * uv.y;
	}

	private float TowardWater(Vector2 uv)
	{
		return side * Vector3.Dot(Ray(uv), cameraUp);
	}

	private int Clip(Vector2[] input, int count, Vector2[] output, float boundary, bool above)
	{
		if (count == 0)
		{
			return 0;
		}
		int result = 0;
		Vector2 vector = input[count - 1];
		float num = TowardWater(vector) - boundary;
		for (int i = 0; i < count; i++)
		{
			Vector2 vector2 = input[i];
			float num2 = TowardWater(vector2) - boundary;
			if (num > 0f != num2 > 0f)
			{
				output[result++] = Vector2.LerpUnclamped(vector, vector2, num / (num - num2));
			}
			if (num2 > 0f == above)
			{
				output[result++] = vector2;
			}
			vector = vector2;
			num = num2;
		}
		return result;
	}

	private void Add(Vector2[] polygon, int count, float end, float depth, bool distant)
	{
		if (count < 3)
		{
			return;
		}
		int count2 = vertices.Count;
		for (int i = 0; i < count; i++)
		{
			Vector2 vector = polygon[i];
			vertices.Add(Ray(vector) * depth);
			uvs.Add(vector);
			float a = (distant ? farOpacity : Mathf.Min(farOpacity, Mathf.InverseLerp(12f, end, height / Mathf.Max(1E-06f, TowardWater(vector)))));
			colors.Add(new Color(1f, 1f, 1f, a));
			if (i > 1)
			{
				indices.Add(count2);
				indices.Add(count2 + i - 1);
				indices.Add(count2 + i);
			}
		}
	}

	private void UpdateSurface()
	{
		Matrix4x4 projectionMatrix = view.projectionMatrix;
		Quaternion rotation = view.transform.rotation;
		float num = surfaceY - view.transform.position.y;
		float nearClipPlane = view.nearClipPlane;
		float farClipPlane = view.farClipPlane;
		if (!hasSurface || !previousProjection.Equals(projectionMatrix) || !previousRotation.Equals(rotation) || previousOffset != num || previousStrength != Strength || previousNear != nearClipPlane || previousFar != farClipPlane)
		{
			hasSurface = true;
			previousProjection = projectionMatrix;
			previousRotation = rotation;
			previousOffset = num;
			previousStrength = Strength;
			previousNear = nearClipPlane;
			previousFar = farClipPlane;
			float num2 = view.farClipPlane * 0.999f;
			view.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), 1f, Camera.MonoOrStereoscopicEye.Mono, corners);
			origin = corners[0];
			horizontal = corners[3] - origin;
			vertical = corners[1] - origin;
			cameraUp = view.transform.InverseTransformDirection(Vector3.up);
			height = Mathf.Max(0.01f, Mathf.Abs(num));
			side = ((num >= 0f) ? 1 : (-1));
			float num3 = LowCloudFogPass.FullFogDistance(Strength);
			farOpacity = Mathf.InverseLerp(12f, num3, view.farClipPlane);
			vertices.Clear();
			indices.Clear();
			colors.Clear();
			uvs.Clear();
			int count = Clip(viewport, 4, clipped, height / num2, above: false);
			Add(clipped, count, num3, num2, distant: true);
			float num4 = 12f;
			while (num4 < num2)
			{
				float num5 = Mathf.Min(num2, num4 * 1.16f);
				int count2 = Clip(viewport, 4, clipped, height / num5, above: true);
				float depth = Mathf.Max(view.nearClipPlane + 0.01f, num4 - 0.05f);
				Add(band, Clip(clipped, count2, band, height / num4, above: false), num3, depth, num4 >= num3);
				num4 = num5;
			}
			mesh.Clear();
			mesh.SetVertices(vertices);
			mesh.SetUVs(0, uvs);
			mesh.SetColors(colors);
			mesh.SetTriangles(indices, 0);
		}
	}

	private static void TintWater(Material source, Material target, Color tint)
	{
		int[] array = waterColors;
		foreach (int nameID in array)
		{
			if (source.HasProperty(nameID))
			{
				target.SetColor(nameID, source.GetColor(nameID) * tint);
			}
		}
	}

	private Tile Bind(Chunk chunk)
	{
		Tile tile = new Tile();
		foreach (Transform item in chunk.transform)
		{
			if (!item.TryGetComponent<MeshRenderer>(out var component))
			{
				continue;
			}
			Material sharedMaterial = component.sharedMaterial;
			if ((bool)sharedMaterial && !(sharedMaterial.shader.name != "Custom/Water"))
			{
				if (!materials.TryGetValue(sharedMaterial, out var value))
				{
					value = new Material(sharedMaterial)
					{
						name = "Atmosphere native ocean",
						renderQueue = 2990
					};
					TintWater(sharedMaterial, value, lastTint);
					materials.Add(sharedMaterial, value);
				}
				tile.Renderer = component;
				tile.Original = sharedMaterial;
				tile.Ordered = value;
				component.sharedMaterial = value;
				break;
			}
		}
		return tile;
	}

	private static void Restore(Tile tile)
	{
		if ((bool)tile.Renderer && tile.Renderer.sharedMaterial == tile.Ordered)
		{
			tile.Renderer.sharedMaterial = tile.Original;
		}
	}

	private void OnDisable()
	{
		foreach (Tile value in tiles.Values)
		{
			Restore(value);
		}
		tiles.Clear();
		hasSurface = false;
		if ((bool)surfaceRenderer)
		{
			surfaceRenderer.enabled = false;
		}
		ReleaseCapture();
		foreach (Material value2 in materials.Values)
		{
			Object.Destroy(value2);
		}
		materials.Clear();
	}

	private void OnPreCull()
	{
		Color skyTint = DayClock.SkyTint;
		if (skyTint != lastTint)
		{
			lastTint = skyTint;
			foreach (KeyValuePair<Material, Material> material in materials)
			{
				TintWater(material.Key, material.Value, skyTint);
			}
		}
		Dictionary<Vector3, Chunk> dictionary = (Singleton<ChunckManager>.Instance ? loaded(Singleton<ChunckManager>.Instance) : null);
		if (dictionary == null)
		{
			surfaceRenderer.enabled = false;
			ReleaseCapture();
			return;
		}
		generation++;
		float num = 0f;
		int num2 = -1;
		int cullingMask = view.cullingMask;
		foreach (KeyValuePair<Vector3, Chunk> item in dictionary)
		{
			Chunk value = item.Value;
			if ((bool)value)
			{
				if (!tiles.TryGetValue(value, out var value2))
				{
					tiles.Add(value, value2 = Bind(value));
				}
				value2.Seen = generation;
				MeshRenderer renderer = value2.Renderer;
				if ((bool)renderer && renderer.enabled && renderer.gameObject.activeInHierarchy && (cullingMask & (1 << renderer.gameObject.layer)) != 0 && num2 < 0)
				{
					num2 = renderer.gameObject.layer;
					num = renderer.bounds.center.y;
				}
			}
		}
		retired.Clear();
		foreach (KeyValuePair<Chunk, Tile> tile in tiles)
		{
			if (tile.Value.Seen != generation)
			{
				retired.Add(tile.Key);
			}
		}
		foreach (Chunk item2 in retired)
		{
			Restore(tiles[item2]);
			tiles.Remove(item2);
		}
		surfaceRenderer.enabled = num2 >= 0 && Strength > 0.0001f;
		if (!surfaceRenderer.enabled)
		{
			ReleaseCapture();
			return;
		}
		surfaceY = num;
		surfaceRenderer.gameObject.layer = num2;
		PrepareCapture();
		UpdateSurface();
	}

	private void OnPreRender()
	{
		if (surfaceRenderer.enabled)
		{
			UpdateSurface();
		}
	}

	private void OnPostRender()
	{
		surfaceRenderer.enabled = false;
	}

	private void OnDestroy()
	{
		if ((bool)surfaceRenderer)
		{
			Object.Destroy(surfaceRenderer.gameObject);
		}
		Object.Destroy(mesh);
		Object.Destroy(material);
	}
}
