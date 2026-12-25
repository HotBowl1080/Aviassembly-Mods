using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class ForestLightFixture
{
	private sealed class Geometry
	{
		internal Vector3[] Positions;

		internal Vector3[] Normals;

		internal Vector2[] Uv;

		internal int[] Body;

		internal int[] Aperture;
	}

	private readonly Geometry full;

	private readonly Geometry reduced;

	private readonly Texture2D whiteFinish;

	private readonly Texture2D greenFinish;

	private readonly Texture2D metalGloss;

	internal readonly Material Body;

	internal readonly Material Aperture;

	internal readonly Mesh Single;

	internal readonly Vector3 OpticalCenter;

	internal readonly float LightRange;

	internal readonly float LightIntensity;

	internal readonly MaterialPropertyBlock WhiteBody = new MaterialPropertyBlock();

	internal readonly MaterialPropertyBlock GreenBody = new MaterialPropertyBlock();

	private readonly MaterialPropertyBlock emitted = new MaterialPropertyBlock();

	private readonly SphericalHarmonicsL2[] daylightProbe = new SphericalHarmonicsL2[1];

	private Color previousAmbient;

	private float previousDaylight = -1f;

	private int probeFrame = -1;

	private static readonly int Emission = Shader.PropertyToID("_Emission");

	private static readonly int Albedo = Shader.PropertyToID("_Color");

	internal ForestLightFixture(Shader bodyShader, Shader apertureShader)
	{
		Color32[] array = new Color32[8];
		Color32[] array2 = new Color32[8];
		using (Stream input = typeof(ForestLightFixture).Assembly.GetManifestResourceStream("BackCountryOperations.RunwayFixture.mesh"))
		{
			using BinaryReader binaryReader = new BinaryReader(input);
			if (binaryReader.ReadUInt32() != 843862593)
			{
				throw new InvalidDataException("Invalid runway fixture asset.");
			}
			OpticalCenter = Vector(binaryReader);
			LightRange = binaryReader.ReadSingle();
			LightIntensity = binaryReader.ReadSingle();
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = new Color32(binaryReader.ReadByte(), binaryReader.ReadByte(), binaryReader.ReadByte(), byte.MaxValue);
				array2[i] = new Color32(binaryReader.ReadByte(), 0, 0, binaryReader.ReadByte());
			}
			full = Read(binaryReader);
			reduced = Read(binaryReader);
		}
		whiteFinish = Palette("Edge fixture finishes", array, linear: false);
		array[4] = new Color32(57, 126, 93, byte.MaxValue);
		array[5] = new Color32(103, 171, 130, byte.MaxValue);
		greenFinish = Palette("Threshold fixture finishes", array, linear: false);
		metalGloss = Palette("Fixture metal and smoothness", array2, linear: true);
		Body = new Material(bodyShader)
		{
			name = "Runway casting and passive glass",
			color = Color.white,
			mainTexture = whiteFinish
		};
		if (Body.HasProperty("_MetallicGlossMap"))
		{
			Body.SetTexture("_MetallicGlossMap", metalGloss);
			Body.EnableKeyword("_METALLICGLOSSMAP");
			Body.SetFloat("_GlossMapScale", 0.85f);
		}
		Body.DisableKeyword("_EMISSION");
		if (Body.HasProperty("_EmissionColor"))
		{
			Body.SetColor("_EmissionColor", Color.black);
		}
		if (Body.HasProperty("_Emission"))
		{
			Body.SetColor("_Emission", Color.black);
		}
		WhiteBody.SetTexture("_MainTex", whiteFinish);
		GreenBody.SetTexture("_MainTex", greenFinish);
		Aperture = new Material(apertureShader)
		{
			name = "Runway optical aperture"
		};
		Aperture.SetColor("_SpecColor", Color.black);
		Single = Batch(new Vector3[1] { Vector3.zero }, simplify: false);
	}

	private static Vector3 Vector(BinaryReader r)
	{
		return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
	}

	private static Geometry Read(BinaryReader r)
	{
		int num = r.ReadInt32();
		int num2 = r.ReadInt32();
		int num3 = r.ReadInt32();
		Geometry geometry = new Geometry
		{
			Positions = new Vector3[num],
			Normals = new Vector3[num],
			Uv = new Vector2[num],
			Body = new int[num2],
			Aperture = new int[num3]
		};
		for (int i = 0; i < num; i++)
		{
			geometry.Positions[i] = Vector(r);
			geometry.Normals[i] = Vector(r);
			geometry.Uv[i] = new Vector2(((float)(int)r.ReadByte() + 0.5f) / 8f, 0.5f);
		}
		for (int j = 0; j < num2; j++)
		{
			geometry.Body[j] = r.ReadUInt16();
		}
		for (int k = 0; k < num3; k++)
		{
			geometry.Aperture[k] = r.ReadUInt16();
		}
		return geometry;
	}

	private static Texture2D Palette(string name, Color32[] colors, bool linear)
	{
		Texture2D texture2D = new Texture2D(colors.Length, 1, TextureFormat.RGBA32, mipChain: false, linear);
		texture2D.name = name;
		texture2D.filterMode = FilterMode.Point;
		texture2D.wrapMode = TextureWrapMode.Clamp;
		texture2D.SetPixels32(colors);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return texture2D;
	}

	internal Mesh Batch(Vector3[] offsets, bool simplify)
	{
		Geometry geometry = (simplify ? reduced : full);
		int num = geometry.Positions.Length;
		int num2 = num * offsets.Length;
		Vector3[] array = new Vector3[num2];
		Vector3[] array2 = new Vector3[num2];
		Vector2[] array3 = new Vector2[num2];
		int[] array4 = new int[geometry.Body.Length * offsets.Length];
		int[] array5 = new int[geometry.Aperture.Length * offsets.Length];
		for (int i = 0; i < offsets.Length; i++)
		{
			int num3 = i * num;
			for (int j = 0; j < num; j++)
			{
				array[num3 + j] = offsets[i] + geometry.Positions[j];
				array2[num3 + j] = geometry.Normals[j];
				array3[num3 + j] = geometry.Uv[j];
			}
			for (int k = 0; k < geometry.Body.Length; k++)
			{
				array4[i * geometry.Body.Length + k] = num3 + geometry.Body[k];
			}
			for (int l = 0; l < geometry.Aperture.Length; l++)
			{
				array5[i * geometry.Aperture.Length + l] = num3 + geometry.Aperture[l];
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = (simplify ? "Runway Blender fixture LOD" : "Runway Blender fixture");
		mesh.subMeshCount = 2;
		mesh.vertices = array;
		mesh.normals = array2;
		mesh.uv = array3;
		mesh.SetTriangles(array4, 0);
		mesh.SetTriangles(array5, 1);
		mesh.UploadMeshData(markNoLongerReadable: true);
		return mesh;
	}

	internal void DrawBody(Mesh mesh, Matrix4x4 frame, int layer, Camera camera, bool green, bool castShadow, float daylight)
	{
		if (probeFrame != Time.frameCount)
		{
			probeFrame = Time.frameCount;
			UpdateDaylightProbe(daylight);
		}
		Graphics.DrawMesh(mesh, frame, Body, layer, camera, 0, green ? GreenBody : WhiteBody, castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows: true, null, LightProbeUsage.CustomProvided);
	}

	private void UpdateDaylightProbe(float daylight)
	{
		Color ambientLight = RenderSettings.ambientLight;
		if (Mathf.Abs(daylight - previousDaylight) > 0.003f || ambientLight != previousAmbient)
		{
			SphericalHarmonicsL2 ambientProbe = RenderSettings.ambientProbe;
			if (ambientProbe[0, 0] == 0f && ambientProbe[1, 0] == 0f && ambientProbe[2, 0] == 0f)
			{
				Color color = ambientLight * daylight;
				ambientProbe.AddAmbientLight(color * 1.45f);
				ambientProbe.AddDirectionalLight(Vector3.up, color, 0.7f);
			}
			daylightProbe[0] = ambientProbe;
			WhiteBody.CopySHCoefficientArraysFrom(daylightProbe);
			GreenBody.CopySHCoefficientArraysFrom(daylightProbe);
			previousDaylight = daylight;
			previousAmbient = ambientLight;
		}
	}

	internal void DrawGlass(Mesh mesh, Matrix4x4 frame, int layer, Camera camera, bool green, float emission)
	{
		emitted.SetColor(Albedo, green ? new Color(0.27f, 0.61f, 0.42f) : new Color(0.73f, 0.79f, 0.76f));
		Color color = (green ? new Color(0.085f, 0.62f, 0.24f) : new Color(0.7f, 0.65f, 0.55f));
		emitted.SetColor(Emission, color * emission);
		Graphics.DrawMesh(mesh, frame, Aperture, layer, camera, 1, emitted, ShadowCastingMode.Off, receiveShadows: true, null, LightProbeUsage.Off);
	}

	internal void Dispose()
	{
		Object.Destroy(Body);
		Object.Destroy(Aperture);
		Object.Destroy(Single);
		Object.Destroy(whiteFinish);
		Object.Destroy(greenFinish);
		Object.Destroy(metalGloss);
	}
}
