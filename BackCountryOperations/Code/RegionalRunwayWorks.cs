using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class RegionalRunwayWorks : MonoBehaviour
{
	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> Pavement = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("runway");

	private Airport airport;

	private Vector2 size;

	private bool earth;

	private Func<Vector2, float> ground;

	private Renderer deck;

	private Vector2? entrance;

	private Color baseColor;

	private Texture2D soilMap;

	private int phase;

	private float nextCheck;

	private GameObject works;

	private GameObject contacts;

	private readonly List<Mesh> meshes = new List<Mesh>();

	private readonly List<Material> materials = new List<Material>();

	private readonly List<Texture2D> groundMaps = new List<Texture2D>();

	private static Texture2D mineral;

	private static Texture2D normals;

	private static Texture2D rolledMix;

	private static int mapUsers;

	private bool ownsMaps;

	internal static void Paved(Airport airport, RunwayGenerator runway)
	{
		GameObject gameObject = Pavement(runway);
		if ((bool)gameObject && gameObject.TryGetComponent<Renderer>(out var component) && (bool)component.sharedMaterial)
		{
			Material sharedMaterial = component.sharedMaterial;
			Color color;
			if (sharedMaterial.HasProperty("_BaseColor"))
			{
				color = sharedMaterial.GetColor("_BaseColor");
			}
			else
			{
				color = (sharedMaterial.HasProperty("_Color") ? sharedMaterial.color : new Color(0.27f, 0.27f, 0.27f));
			}
			RegionalRunwayWorks regionalRunwayWorks = Create(airport, runway.transform, runway.runwaySize, color);
			regionalRunwayWorks.deck = component;
			if (StockRunwayVerge.TryServicePoint(runway, airport, out var local))
			{
				regionalRunwayWorks.entrance = local;
			}
		}
	}

	internal static void WorkingStrip(Airport airport, Transform root, Renderer lane, Vector3 center, Vector3 along, Vector2 size)
	{
		RegionalRunwayWorks regionalRunwayWorks = Create(airport, root, size, new Color(0.405f, 0.419f, 0.285f));
		regionalRunwayWorks.earth = true;
		regionalRunwayWorks.transform.SetPositionAndRotation(new Vector3(center.x, lane.bounds.max.y, center.z), Quaternion.LookRotation(along, Vector3.up));
	}

	internal static bool TryWorkPoint(Airport site, out Vector3 point)
	{
		RegionalRunwayWorks[] array = UnityEngine.Object.FindObjectsByType<RegionalRunwayWorks>(FindObjectsSortMode.None);
		foreach (RegionalRunwayWorks regionalRunwayWorks in array)
		{
			if (regionalRunwayWorks.airport == site)
			{
				Vector2 arg = regionalRunwayWorks.entrance ?? new Vector2(regionalRunwayWorks.size.x * 0.3f, (0f - regionalRunwayWorks.size.y) * 0.12f);
				arg.x = Mathf.Sign(arg.x) * regionalRunwayWorks.size.x * 0.33f;
				point = regionalRunwayWorks.transform.TransformPoint(new Vector3(arg.x, regionalRunwayWorks.ground?.Invoke(arg) ?? 0f, arg.y));
				return true;
			}
		}
		point = default;
		return false;
	}

	internal static void Village(Airport airport, Transform runway, Vector2 size, Vector3[] grid, int columns, int rows)
	{
		if (airport != null)
		{
			RegionalRunwayWorks regionalRunwayWorks = Create(airport, runway, size, new Color(0.5f, 0.41f, 0.3f));
			regionalRunwayWorks.earth = true;
			Vector3 first = grid[0];
			Vector3 last = grid[grid.Length - 1];
			regionalRunwayWorks.ground = (Vector2 p) =>
			{
				float num = Mathf.Clamp01((p.x - first.x) / (last.x - first.x)) * (float)(columns - 1);
				float num2 = Mathf.Clamp01((p.y - first.z) / (last.z - first.z)) * (float)(rows - 1);
				int num3 = Mathf.Min(Mathf.FloorToInt(num), columns - 2);
				int num4 = Mathf.Min(Mathf.FloorToInt(num2), rows - 2);
				float num5 = num - (float)num3;
				float num6 = num2 - (float)num4;
				int num7 = num4 * columns + num3;
				float y = grid[num7 + 1].y;
				float y2 = grid[num7 + columns].y;
				return (!(num5 + num6 <= 1f)) ? (grid[num7 + columns + 1].y * (num5 + num6 - 1f) + y * (1f - num6) + y2 * (1f - num5)) : (grid[num7].y * (1f - num5 - num6) + y * num5 + y2 * num6);
			};
		}
	}

	private static RegionalRunwayWorks Create(Airport airport, Transform parent, Vector2 size, Color color)
	{
		Transform transform = parent.Find("Forest runway earthquake works");
		if ((bool)transform && transform.TryGetComponent<RegionalRunwayWorks>(out var component))
		{
			return component;
		}
		GameObject gameObject = new GameObject("Forest runway earthquake works");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		RegionalRunwayWorks regionalRunwayWorks = gameObject.AddComponent<RegionalRunwayWorks>();
		regionalRunwayWorks.airport = airport;
		regionalRunwayWorks.size = size;
		regionalRunwayWorks.baseColor = color;
		return regionalRunwayWorks;
	}

	private void LateUpdate()
	{
		if (airport?.id != "HospitalDefaultContinentType")
		{
			return;
		}
		if ((bool)deck && (bool)works)
		{
			Vector3 position = works.transform.position;
			position.y = deck.bounds.max.y;
			works.transform.position = position;
		}
		if (Time.unscaledTime < nextCheck)
		{
			return;
		}
		nextCheck = Time.unscaledTime + 0.3f;
		int num = ((OpeningAirfields.CareerOpening && OpeningAirfields.QuakeDamageActive) ? ((!HospitalRunwayRepair.Repaired) ? 1 : 2) : 0);
		if (num != phase)
		{
			StopAllCoroutines();
			Release();
			phase = num;
			if (phase != 0)
			{
				StartCoroutine(Build(phase == 2));
			}
		}
	}

	private IEnumerator Build(bool repaired)
	{
		if (!earth)
		{
			if (!mineral)
			{
				AsphaltAggregate.MakeMaps(out mineral, out normals, stripped: true);
			}
			mapUsers++;
			ownsMaps = true;
		}
		Material[] palette = Palette(repaired);
		works = new GameObject(repaired ? "Repaired runway sections" : "Damaged runway sections");
		works.transform.SetParent(transform, worldPositionStays: false);
		works.SetActive(value: false);
		if (!earth && !repaired)
		{
			contacts = new GameObject("Runway rupture suspension surfaces");
			contacts.transform.SetParent(transform, worldPositionStays: false);
			contacts.SetActive(value: false);
		}
		float sign = 1f;
		float shift = 0f;
		switch (airport.id)
		{
		case "HospitalDefaultContinentType":
			shift = -0.013f;
			break;
		case "RadioTowerDefaultContinentType":
			sign = -1f;
			shift = 0.017f;
			break;
		case "LumbercampDefaultContinentType":
			sign = -1f;
			shift = 0.049f;
			break;
		case "Village2DefaultContinentType":
			shift = 0.041f;
			break;
		case "Village3DefaultContinentType":
			sign = -1f;
			shift = -0.023f;
			break;
		}
		for (int i = 0; i < 4; i++)
		{
			Vector2 center = new Vector2(sign * size.x * i switch
			{
				1 => 0.21f, 
				0 => -0.2f, 
				_ => 0.38f, 
			}, size.y * (i switch
			{
				1 => 0.29f, 
				0 => -0.34f, 
				_ => -0.13f, 
			} + shift));
			if (i == 2 && entrance.HasValue)
			{
				center = new Vector2(Mathf.Sign(entrance.Value.x) * size.x * 0.38f, Mathf.Clamp(entrance.Value.y, (0f - size.y) * 0.38f, size.y * 0.38f));
			}
			float num = Mathf.Min(10f, size.x * ((i == 2) ? 0.31f : 0.35f));
			float l = Mathf.Min(32f, size.y * 0.12f);
			if (earth && i < 2)
			{
				num = Mathf.Min(16f, size.x * 0.56f);
				l = Mathf.Min(46f, size.y * 0.17f);
			}
			if (i == 3)
			{
				num = Mathf.Min(3.2f, size.x * 0.13f);
				l = Mathf.Min(24f, size.y * 0.085f);
				center = new Vector2(sign * (0.95f + num * 0.5f), size.y * (0.09f + shift));
			}
			if (!earth)
			{
				num = Mathf.Min((i == 3) ? 9.2f : 15.5f, size.x * ((i == 3) ? 0.22f : 0.39f));
				l = Mathf.Min((i == 3) ? 34f : 59f, size.y * ((i == 3) ? 0.081f : 0.102f));
				center.x = sign * size.x * i switch
				{
					2 => 0.365f, 
					1 => 0.182f, 
					0 => -0.146f, 
					_ => 0.091f, 
				};
				if (i == 2 && entrance.HasValue)
				{
					center.x = Mathf.Sign(entrance.Value.x) * size.x * 0.32f;
				}
				if (i == 3 && airport.id == "HospitalDefaultContinentType")
				{
					center.y = (0f - size.y) * 0.26f;
				}
			}
			GameObject gameObject = new GameObject(i switch
			{
				2 => "Shoulder failure", 
				1 => "Braking failure", 
				0 => "Touchdown failure", 
				_ => "Wheel track failure", 
			});
			gameObject.transform.SetParent(works.transform, worldPositionStays: false);
			gameObject.transform.localPosition = new Vector3(center.x, 0f, center.y);
			BuildZone(gameObject, center, num, l, i, palette, repaired);
			yield return null;
		}
		if ((bool)contacts)
		{
			Vector2 vector = entrance ?? new Vector2(sign, size.y * (-0.13f + shift));
			float edge = Mathf.Sign(vector.x) * (size.x * 0.5f - 0.9f);
			QuakeVerge.Build(works.transform, edge, vector.y, (airport.id == "HospitalDefaultContinentType") ? 11f : 8f, 28f, (airport.id == "HospitalDefaultContinentType") ? 13 : 29, meshes, groundMaps, materials);
			contacts.SetActive(value: true);
		}
		if (works.TryGetComponent<AirfieldDetailRange>(out var component))
		{
			component.IncludeRunway(size);
		}
		works.SetActive(value: true);
	}

	private void BuildZone(GameObject zone, Vector2 center, float w, float l, int i, Material[] palette, bool repaired)
	{
		int seed = i + ((airport.id == "HospitalDefaultContinentType") ? 8 : 16);
		float lean = ((i % 2 == 0) ? 1f : (-1f)) * (Mathf.Sign(center.x) * 0.97f);
		PavementFault fault = new PavementFault(w, l, center.x, size.x * 0.5f, lean, i switch
		{
			3 => 0.19f, 
			2 => 0.26f, 
			_ => 0.235f, 
		}, seed);
		PavementWear pavementWear = new PavementWear();
		PavementWear pavementWear2 = new PavementWear();
		PavementWear[] array = new PavementWear[2] { pavementWear, pavementWear2 };
		foreach (PavementWear pavementWear3 in array)
		{
			bool flag = pavementWear3 == pavementWear2;
			if (earth)
			{
				float crossfall = ((i == 2) ? (Mathf.Sign(center.x) * size.x * 0.33f) : (((i == 1) ? (-0.7f) : 0.46f) * w));
				pavementWear3.EarthSlip(w, l, i + 2, repaired, flag, crossfall);
				pavementWear3.FollowSurface(center, ground);
			}
			else if (repaired)
			{
				pavementWear3.SawCut(w, l, i, (0f - w) * 0.5f, !flag, (0f - size.x) * 0.5f - center.x, size.x * 0.5f - center.x);
			}
			else
			{
				pavementWear3.DisplacedFault(fault, flag);
			}
		}
		string text;
		if (earth)
		{
			text = (repaired ? "Regraded fill" : "Slumped earth and wheel ruts");
		}
		else
		{
			text = (repaired ? "Saw-cut paving and sealed joints" : "Lifted pavement and exposed aggregate");
		}
		GameObject gameObject = pavementWear.Build(text, zone.transform, palette, meshes);
		GameObject gameObject2 = pavementWear2.Build("Runway surface from approach", zone.transform, (!repaired) ? palette : new Material[1] { palette[0] }, meshes);
		AirfieldGround.DistanceMeshes(zone, gameObject.GetComponent<Renderer>(), gameObject2.GetComponent<Renderer>());
		if (earth && !repaired)
		{
			gameObject.AddComponent<TireSurface>().SetRutMesh(center, ground);
		}
		else if (earth)
		{
			SurfaceHandling.Mesh(gameObject, SurfaceKind.Dirt);
		}
		else if (!repaired)
		{
			SurfaceHandling.Failure(gameObject, contacts.transform, new Vector3(center.x, 0f, center.y), fault, meshes).SetActive(value: true);
		}
		else
		{
			SurfaceHandling.Mesh(gameObject2, SurfaceKind.RepairedAsphalt);
		}
	}

	private Material[] Palette(bool repaired)
	{
		if (!earth)
		{
			Color color = Color.Lerp(baseColor, new Color(0.57f, 0.53f, 0.46f), 0.89f);
			Color color2 = Color.Lerp(baseColor, Color.black, 0.55f);
			if (repaired)
			{
				if (!rolledMix)
				{
					rolledMix = AsphaltAggregate.RepairMix(23);
				}
				Material material = Finish("Rolled asphalt infill", Color.Lerp(baseColor, Color.black, 0.14f), 0.14f);
				AsphaltAggregate.SetFinish(material, rolledMix, normals, 0.14f);
				return new Material[2]
				{
					material,
					Finish("Sealed paving joint", color2, 0.15f)
				};
			}
			return new Material[4]
			{
				Finish("Fractured aggregate", color, 0.77f),
				Finish("Open asphalt joint", color2, 0.46f),
				Finish("Displaced surface", Color.Lerp(baseColor, color, 0.64f), 0.68f),
				Finish("Weathered roadway", Color.Lerp(baseColor, color, 0.18f), 0.39f)
			};
		}
		return new Material[1] { Soil(repaired) };
	}

	private Material Soil(bool filled)
	{
		Color32[] array = new Color32[12288];
		for (int i = 0; i < 192; i++)
		{
			for (int j = 0; j < 64; j++)
			{
				float num = (float)j / 63f;
				float num2 = (float)i / 191f;
				float num3 = Mathf.PerlinNoise(num * 9f + 3f, num2 * 28f + 8f);
				float num4 = Mathf.PerlinNoise(num * 3.7f, num2 * 9.1f + 13f) - 0.5f;
				float num5 = 1.09f + 0.075f * (num3 - 0.5f);
				Color color = baseColor * num5;
				if (!filled)
				{
					float num6 = num + num4 * 0.11f;
					float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.075f, 0.26f, Mathf.Abs(num6 - 0.285f)));
					float t2 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.07f, 0.225f, Mathf.Abs(num6 - 0.57f)));
					Color b = new Color(0.73f, 0.64f, 0.48f);
					color = Color.Lerp(b: new Color(0.185f, 0.133f, 0.095f), a: Color.Lerp(baseColor, b, t), t: t2);
					color *= 0.94f + 0.12f * num3;
				}
				float value = Mathf.Min(num, 1f - num) + 0.13f * num4;
				float num7 = Mathf.SmoothStep(0f, 1f, filled ? Mathf.InverseLerp(0.12f, 0.44f, value) : Mathf.InverseLerp(0.095f, 0.22f, value));
				float num8 = Mathf.SmoothStep(0f, 1f, Mathf.Min(num2, 1f - num2) * 12f);
				color.a = num7 * num8 * (filled ? (0.56f * (0.76f + 0.24f * num3)) : 0.96f);
				array[i * 64 + j] = color;
			}
		}
		soilMap = new Texture2D(64, 192, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Feathered soil bank",
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 6
		};
		soilMap.SetPixels32(array);
		soilMap.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		Material material = new Material(Shader.Find("Legacy Shaders/Transparent/Diffuse"))
		{
			name = (filled ? "Graded and compacted fill" : "Exposed soil and gravel"),
			mainTexture = soilMap,
			renderQueue = 3005
		};
		materials.Add(material);
		return material;
	}

	private Material Finish(string name, Color color, float relief)
	{
		Material material = new Material(Shader.Find("Standard"))
		{
			name = name,
			color = color
		};
		AsphaltAggregate.SetFinish(material, mineral, normals, relief);
		materials.Add(material);
		return material;
	}

	private void Release()
	{
		if ((bool)works)
		{
			works.SetActive(value: false);
			UnityEngine.Object.Destroy(works);
			works = null;
		}
		if ((bool)contacts)
		{
			contacts.SetActive(value: false);
			UnityEngine.Object.Destroy(contacts);
			contacts = null;
		}
		foreach (Mesh mesh in meshes)
		{
			UnityEngine.Object.Destroy(mesh);
		}
		foreach (Material material in materials)
		{
			UnityEngine.Object.Destroy(material);
		}
		foreach (Texture2D groundMap in groundMaps)
		{
			UnityEngine.Object.Destroy(groundMap);
		}
		meshes.Clear();
		materials.Clear();
		groundMaps.Clear();
		if ((bool)soilMap)
		{
			UnityEngine.Object.Destroy(soilMap);
			soilMap = null;
		}
		if (ownsMaps && --mapUsers == 0)
		{
			UnityEngine.Object.Destroy(mineral);
			UnityEngine.Object.Destroy(normals);
			if ((bool)rolledMix)
			{
				UnityEngine.Object.Destroy(rolledMix);
			}
			mineral = (normals = (rolledMix = null));
		}
		ownsMaps = false;
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		Release();
		phase = 0;
		nextCheck = 0f;
	}
}
