using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace MachWorks.BackCountryOperations;

internal sealed class WindFarmWorks : MonoBehaviour
{
	private enum BasePhase
	{
		Sound,
		Worn,
		Repairing,
		Repaired
	}

	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> Pavement = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("runway");

	private static readonly AccessTools.FieldRef<RunwayGenerator, Vector2> RunwaySize = AccessTools.FieldRefAccess<RunwayGenerator, Vector2>("runwaySize");

	private readonly List<Material> materials = new List<Material>();

	private readonly List<Mesh> meshes = new List<Mesh>();

	private readonly List<GameObject> cracks = new List<GameObject>();

	private readonly List<GameObject> patches = new List<GameObject>();

	private RunwayGenerator runway;

	private Transform surface;

	private Transform cart;

	private GameObject wornMarkings;

	private GameObject finishedMarkings;

	private readonly GameObject[] turnarounds = new GameObject[2];

	private readonly List<Texture2D> groundMaps = new List<Texture2D>();

	private readonly List<Vector3> workStops = new List<Vector3>();

	private MeshRenderer stockPavementRenderer;

	private Material stockPavementMaterial;

	private Material runwayAggregate;

	private MeshFilter pavementFilter;

	private Mesh stockPavementMesh;

	private Mesh renderedPavementMesh;

	private Vector2 dimensions;

	private float animationStart = -1f;

	private BasePhase phase;

	private bool gravelReady;

	private float nextApronCheck;

	private float nextTurnaroundCheck;

	internal const float SpurMouthHalfWidth = 6.2f;

	internal const float PadHalfLength = 19f;

	internal const int PadRows = 25;

	private MeshFilter shoulderFilter;

	private Renderer shoulderRenderer;

	private Mesh stockShoulder;

	private Material stockShoulderMaterial;

	internal bool LightingCommissioned
	{
		get
		{
			if (phase != BasePhase.Sound)
			{
				return phase == BasePhase.Repaired;
			}
			return true;
		}
	}

	private static BasePhase SavedPhase
	{
		get
		{
			if (!CampaignProgress.IsDone(ValleyProgress.WindRunwayRepair))
			{
				if (!OpeningAirfields.QuakeDamageActive)
				{
					return BasePhase.Sound;
				}
				return BasePhase.Worn;
			}
			return BasePhase.Repaired;
		}
	}

	internal static float PadStation(float runwayLength, int end)
	{
		return ((end == 0) ? (-1f) : 1f) * (runwayLength * 0.5f - 21f);
	}

	internal int BuiltPadSide(int end)
	{
		GameObject gameObject = turnarounds[end];
		if (!gameObject || !gameObject.activeSelf)
		{
			return 0;
		}
		if (!(gameObject.GetComponent<MeshFilter>().sharedMesh.bounds.center.x < 0f))
		{
			return 1;
		}
		return -1;
	}

	internal static void PadEdges(float along, out float inside, out float outside, out float entrance)
	{
		float num = Mathf.Sqrt(Mathf.Max(0f, 1f - along * along));
		outside = 11.5f + 11.5f * num;
		entrance = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.82f, Mathf.Abs(along)));
		inside = Mathf.Lerp(11.45f - 6.5f * num, -0.06f, entrance);
	}

	internal static void Prepare(Airport airport)
	{
		if (airport == null || ((bool)Singleton<GameManager>.Instance && Singleton<GameManager>.Instance.Loading))
		{
			return;
		}
		RunwayGenerator[] array = Object.FindObjectsByType<RunwayGenerator>(FindObjectsSortMode.None);
		foreach (RunwayGenerator runwayGenerator in array)
		{
			Vector3 vector = runwayGenerator.transform.position - airport.position;
			if (!(vector.x * vector.x + vector.z * vector.z > 7225f) && (bool)Pavement(runwayGenerator))
			{
				if (!runwayGenerator.TryGetComponent<WindFarmWorks>(out var _))
				{
					WindFarmWorks windFarmWorks = runwayGenerator.gameObject.AddComponent<WindFarmWorks>();
					windFarmWorks.runway = runwayGenerator;
					windFarmWorks.Build();
				}
				break;
			}
		}
	}

	private void Build()
	{
		dimensions = RunwaySize(runway);
		surface = new GameObject("Wind Farm runway repairs").transform;
		surface.SetParent(transform, worldPositionStays: false);
		surface.gameObject.SetActive(value: false);
		Material paint = Paint("Runway paint", new Color(0.89f, 0.87f, 0.81f));
		Material material = Paint("Service yellow", new Color(0.87f, 0.65f, 0.24f));
		Material material2 = Paint("Cart chassis", new Color(0.18f, 0.19f, 0.21f));
		BuildFailures();
		SurfaceHandling.Runway(surface, dimensions);
		surface.GetComponent<AirfieldDetailRange>().IncludeRunway(dimensions);
		Material paint2 = Paint("Weathered runway paint", new Color(0.59f, 0.56f, 0.48f));
		wornMarkings = BuildRunwayMarkings(paint2, repaired: false);
		finishedMarkings = BuildRunwayMarkings(paint, repaired: true);
		cart = new GameObject("Runway maintenance cart").transform;
		cart.SetParent(surface, worldPositionStays: false);
		Box(cart, "Cart bed", Vector3.up * 0.65f, new Vector3(1.9f, 0.35f, 3.1f), material);
		Box(cart, "Cab", new Vector3(0f, 1.12f, 0.74f), new Vector3(1.65f, 0.86f, 1.15f), material);
		Box(cart, "Windscreen", new Vector3(0f, 1.3f, 1.33f), new Vector3(1.48f, 0.38f, 0.035f), material2);
		Box(cart, "Patch material", new Vector3(0f, 1f, -0.75f), new Vector3(1.43f, 0.43f, 1.1f), material2);
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				Box(cart, "Cart wheel", new Vector3((float)i * 0.92f, 0.33f, (float)j * 1.03f), new Vector3(0.36f, 0.63f, 0.64f), material2);
			}
		}
		cart.gameObject.SetActive(value: false);
		SetPhase(SavedPhase);
		surface.gameObject.SetActive(value: true);
	}

	private GameObject BuildRunwayMarkings(Material paint, bool repaired)
	{
		GameObject gameObject = new GameObject(repaired ? "Finished runway markings" : "Worn threshold paint");
		gameObject.transform.SetParent(surface, worldPositionStays: false);
		float num = Mathf.Min(18f, dimensions.y * 0.12f);
		float num2 = dimensions.y * 0.5f - num;
		float num3 = Mathf.Clamp(dimensions.x * 0.045f, 0.45f, 1.4f);
		float num4 = Mathf.Min(9f, num * 0.55f);
		float num5 = dimensions.x * 0.105f;
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -3; j <= 3; j++)
			{
				if (j != 0 && (repaired || (j + i + 4) % 3 == 0))
				{
					float z = (repaired ? num4 : (num4 * (0.4f + 0.13f * (float)Mathf.Abs(j))));
					Box(gameObject.transform, "Threshold bar", new Vector3((float)j * num5, 0.061f, (float)i * num2), new Vector3(num3, 0.018f, z), paint);
				}
			}
			if (repaired)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Box(gameObject.transform, "Aiming point", new Vector3((float)k * dimensions.x * 0.24f, 0.061f, (float)i * (num2 - num * 1.65f)), new Vector3(num3 * 1.65f, 0.018f, num4 * 1.4f), paint);
				}
			}
		}
		return gameObject;
	}

	private void BuildFailures()
	{
		stockPavementRenderer = Pavement(runway).GetComponent<MeshRenderer>();
		Material material = (stockPavementMaterial = stockPavementRenderer.sharedMaterial);
		Color color = (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color);
		AsphaltAggregate.MakeMaps(out var albedo, out var normal);
		groundMaps.Add(albedo);
		groundMaps.Add(normal);
		Texture2D texture2D = AsphaltAggregate.RunwayCourse(dimensions, OpeningAirfields.ServiceOffset.z);
		groundMaps.Add(texture2D);
		Color color2 = color * 1.13f;
		color2.a = 1f;
		runwayAggregate = Paint("Wind Farm runway aggregate", color2);
		AsphaltAggregate.SetFinish(runwayAggregate, texture2D, normal, 0.09f);
		if (runwayAggregate.HasProperty("_DetailNormalMap"))
		{
			runwayAggregate.SetTexture("_BumpMap", null);
			runwayAggregate.SetTexture("_DetailNormalMap", normal);
			runwayAggregate.SetTextureScale("_DetailAlbedoMap", dimensions / 2.7f);
			runwayAggregate.SetFloat("_DetailNormalMapScale", 0.27f);
			runwayAggregate.EnableKeyword("_DETAIL_MULX2");
		}
		pavementFilter = stockPavementRenderer.GetComponent<MeshFilter>();
		stockPavementMesh = pavementFilter.sharedMesh;
		renderedPavementMesh = Object.Instantiate(stockPavementMesh);
		Vector3[] vertices = renderedPavementMesh.vertices;
		Vector2[] array = new Vector2[vertices.Length];
		for (int i = 0; i < vertices.Length; i++)
		{
			Vector3 vector = transform.InverseTransformPoint(pavementFilter.transform.TransformPoint(vertices[i]));
			array[i] = new Vector2(vector.x / dimensions.x + 0.5f, vector.z / dimensions.y + 0.5f);
		}
		renderedPavementMesh.uv = array;
		renderedPavementMesh.RecalculateTangents();
		meshes.Add(renderedPavementMesh);
		Color color3 = Color.Lerp(color, new Color(0.63f, 0.61f, 0.56f), 0.82f);
		Material material2 = Paint("Ravelled stone", color3);
		Material material3 = Paint("Open pavement joint", Color.Lerp(color, Color.black, 0.56f));
		Material material4 = Paint("Exposed base course", Color.Lerp(color3, color, 0.35f));
		Material material5 = Paint("Lifted oxidized binder", Color.Lerp(color, color3, 0.125f));
		Material[] worn = new Material[4] { material2, material3, material4, material5 };
		Material material6 = Paint("Bitumen joint seal", Color.Lerp(color, Color.black, 0.49f));
		Material material7 = Paint("Fresh compacted asphalt", Color.Lerp(color, Color.black, 0.15f));
		Material material8 = Paint("Settled repair asphalt", Color.Lerp(color, new Color(0.28f, 0.26f, 0.24f), 0.21f));
		Material[] array2 = new Material[4] { material3, material6, material7, material8 };
		for (int j = 0; j < array2.Length; j++)
		{
			AsphaltAggregate.SetFinish(array2[j], albedo, normal, 0.34f);
		}
		AsphaltAggregate.MakeMaps(out var albedo2, out var normal2, stripped: true);
		groundMaps.Add(albedo2);
		groundMaps.Add(normal2);
		AsphaltAggregate.SetFinish(material2, albedo2, normal2, 0.83f);
		AsphaltAggregate.SetFinish(material4, albedo2, normal2, 0.72f);
		AsphaltAggregate.SetFinish(material5, albedo, normal, 0.44f);
		array2 = new Material[2] { material7, material8 };
		foreach (Material material9 in array2)
		{
			Texture2D texture2D2 = AsphaltAggregate.RepairMix((material9 == material7) ? 9 : 31);
			groundMaps.Add(texture2D2);
			material9.mainTexture = texture2D2;
			if (material9.HasProperty("_BaseMap"))
			{
				material9.SetTexture("_BaseMap", texture2D2);
			}
		}
		AddFailure(-0.21f, -0.365f, 10.7f, 44f, 0, worn, material7, material6);
		AddFailure(-0.377f, -0.305f, 5.6f, 33f, 1, worn, material8, material6);
		AddFailure(2.55f / dimensions.x, -0.195f, 3.2f, 29f, 5, worn, material7, material6);
		AddFailure(0.273f, OpeningAirfields.ServiceOffset.z / dimensions.y, 10f, 29f, 2, worn, material8, material6);
		AddFailure(-2.55f / dimensions.x, 0.125f, 3.2f, 23f, 6, worn, material8, material6);
		AddFailure(0.173f, 0.27f, 7.5f, 31f, 4, worn, material8, material6);
		AddFailure(0.214f, 0.348f, 11.1f, 49f, 3, worn, material7, material6);
	}

	private void AddFailure(float across, float along, float width, float length, int seed, Material[] worn, Material patch, Material seal)
	{
		Vector3 vector = new Vector3(dimensions.x * across, 0f, dimensions.y * along);
		workStops.Add(vector);
		GameObject gameObject = new GameObject("Runway wear " + (seed + 1));
		gameObject.transform.SetParent(surface, worldPositionStays: false);
		gameObject.transform.localPosition = vector;
		PavementWear pavementWear = new PavementWear();
		PavementWear pavementWear2 = new PavementWear();
		Vector3 center = new Vector3((0f - width) * 0.09f, 0f, (0f - length) * 0.16f);
		pavementWear.Failure(center, width * 0.74f, length * 0.5f, seed);
		pavementWear2.Failure(center, width * 0.74f, length * 0.5f, seed, distant: true);
		Vector3 center2 = new Vector3(width * ((seed == 3) ? 0.13f : 0.23f), 0f, length * 0.22f);
		float width2 = width * ((seed == 3) ? 0.72f : 0.31f);
		float length2 = length * ((seed == 3) ? 0.32f : 0.2f);
		pavementWear.Failure(center2, width2, length2, seed + 7);
		pavementWear2.Failure(center2, width2, length2, seed + 7, distant: true);
		float num = ((seed % 2 == 0) ? 1f : (-1f));
		Vector2 vector2 = new Vector2(num * width * 0.12f, length * 0.19f);
		pavementWear.Fracture(Vector3.zero, 0.17f, new Vector2(0f, length * 0.025f), vector2, new Vector2(num * width * 0.09f, length * 0.3f), new Vector2(num * width * 0.24f, length * 0.35f), new Vector2(num * width * 0.23f, length * 0.44f));
		pavementWear.Fracture(Vector3.zero, 0.095f, vector2, new Vector2((0f - num) * width * 0.11f, length * 0.24f), new Vector2((0f - num) * width * 0.39f, length * 0.22f));
		float num2 = (0f - width) * 0.5f;
		if (seed == 0 || seed == 1)
		{
			Vector2[] path;
			if (seed == 1)
			{
				num2 = (0f - dimensions.x) * 0.5f - vector.x;
				path = new Vector2[6]
				{
					new Vector2(num2 + 0.18f, -2.6f),
					new Vector2(-2.05f, -1.9f),
					new Vector2(-1.34f, -1.95f),
					new Vector2(-0.48f, -0.9f),
					new Vector2(0.42f, -0.62f),
					new Vector2(1.28f, 1.65f)
				};
			}
			else
			{
				path = new Vector2[7]
				{
					new Vector2((0f - width) * 0.38f, (0f - length) * 0.32f),
					new Vector2((0f - width) * 0.24f, (0f - length) * 0.18f),
					new Vector2((0f - width) * 0.28f, (0f - length) * 0.09f),
					new Vector2(0.05f, -0.5f),
					new Vector2(0.48f, 1.34f),
					new Vector2(width * 0.26f, length * 0.17f),
					new Vector2(width * 0.32f, length * 0.37f)
				};
			}
			pavementWear.Rupture(path, (seed == 0) ? 0.88f : 0.62f, seed, distant: false);
			pavementWear2.Rupture(path, (seed == 0) ? 0.88f : 0.62f, seed, distant: true);
		}
		if (seed == 3)
		{
			Vector2[] path2 = new Vector2[6]
			{
				new Vector2((0f - width) * 0.32f, (0f - length) * 0.26f),
				new Vector2((0f - width) * 0.1f, (0f - length) * 0.19f),
				new Vector2(0.1f, (0f - length) * 0.11f),
				new Vector2(width * 0.19f, (0f - length) * 0.08f),
				new Vector2(width * 0.28f, length * 0.07f),
				new Vector2(width * 0.31f, length * 0.12f)
			};
			pavementWear.Rupture(path2, 0.48f, seed, distant: false);
			pavementWear2.Rupture(path2, 0.48f, seed, distant: true);
		}
		BrokenPavement course = new BrokenPavement(width, length, vector.x, dimensions.x * 0.5f, seed);
		PavementWear[] array = new PavementWear[2] { pavementWear, pavementWear2 };
		foreach (PavementWear pavementWear3 in array)
		{
			bool distant = pavementWear3 == pavementWear2;
			if (seed == 0 || seed == 1 || seed == 2)
			{
				pavementWear3.BuckledSlabs(width, length, seed, distant);
			}
			if (seed == 3)
			{
				pavementWear3.RuttedBasin(course, distant);
			}
			if (seed == 4)
			{
				pavementWear3.Failure(new Vector3((0f - width) * 0.12f, 0f, length * 0.08f), width * 0.7f, length * 0.56f, 7, distant);
				pavementWear3.Rupture(new Vector2[5]
				{
					new Vector2((0f - width) * 0.23f, (0f - length) * 0.33f),
					new Vector2((0f - width) * 0.1f, (0f - length) * 0.22f),
					new Vector2(width * 0.03f, (0f - length) * 0.13f),
					new Vector2((0f - width) * 0.06f, length * 0.14f),
					new Vector2(width * 0.2f, length * 0.34f)
				}, 0.81f, seed, distant);
			}
		}
		if (seed == 0 || seed == 3 || seed >= 5)
		{
			bool[] array2 = new bool[2] { true, false };
			foreach (bool primary in array2)
			{
				pavementWear.BrokenPlate(course, width, primary, seed, distant: false);
				pavementWear2.BrokenPlate(course, width, primary, seed, distant: true);
			}
		}
		pavementWear.DisplaceCourses(course);
		pavementWear2.DisplaceCourses(course);
		GameObject gameObject2 = pavementWear.Build("Fractured aggregate and joint", gameObject.transform, worn, meshes);
		GameObject gameObject3 = pavementWear2.Build("Weathered pavement from approach", gameObject.transform, new Material[1] { worn[0] }, meshes);
		SurfaceHandling.Failure(gameObject2, course);
		AirfieldGround.DistanceMeshes(gameObject, gameObject2.GetComponent<Renderer>(), gameObject3.GetComponent<Renderer>());
		cracks.Add(gameObject);
		PavementWear pavementWear4 = new PavementWear();
		pavementWear4.SawCut((seed == 2) ? (width + 1f) : width, length, seed, num2);
		GameObject gameObject4 = pavementWear4.Build("Saw-cut asphalt repair", surface, new Material[2] { patch, seal }, meshes);
		gameObject4.transform.localPosition = vector;
		SurfaceHandling.Mesh(gameObject4, SurfaceKind.RepairedAsphalt);
		patches.Add(gameObject4);
	}

	private void LateUpdate()
	{
		if (!surface)
		{
			return;
		}
		GameObject gameObject = Pavement(runway);
		if ((bool)gameObject && gameObject.TryGetComponent<MeshRenderer>(out var component))
		{
			Vector3 localPosition = surface.localPosition;
			localPosition.y = transform.InverseTransformPoint(new Vector3(transform.position.x, component.bounds.max.y, transform.position.z)).y;
			surface.localPosition = localPosition;
		}
		if (!gravelReady && Time.unscaledTime >= nextApronCheck)
		{
			nextApronCheck = Time.unscaledTime + 1f;
			gravelReady = TryBuildGravelApron();
		}
		BasePhase savedPhase = SavedPhase;
		if (phase != savedPhase && (phase != BasePhase.Repairing || savedPhase != BasePhase.Repaired))
		{
			if (phase == BasePhase.Worn && savedPhase == BasePhase.Repaired)
			{
				phase = BasePhase.Repairing;
				animationStart = Time.time;
				cart.gameObject.SetActive(value: true);
			}
			else
			{
				SetPhase(savedPhase);
			}
		}
		if (phase == BasePhase.Repaired && Time.unscaledTime >= nextTurnaroundCheck && (!turnarounds[0] || !turnarounds[1]))
		{
			nextTurnaroundCheck = Time.unscaledTime + 2f;
			TryBuildTurnarounds();
		}
		if (phase == BasePhase.Repairing)
		{
			float num = Mathf.Clamp01((Time.time - animationStart) / 6f);
			float num2 = num * (float)(patches.Count + 1);
			int num3 = Mathf.Min(Mathf.FloorToInt(num2), workStops.Count - 1);
			Vector3 vector = ((num3 == 0) ? (workStops[0] - Vector3.forward * 12f) : workStops[num3 - 1]);
			Vector3 vector2 = workStops[num3];
			cart.localPosition = Vector3.Lerp(vector, vector2, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num2 - (float)num3))) + Vector3.up * 0.045f;
			cart.localRotation = Quaternion.LookRotation(vector2 - vector, Vector3.up);
			if (num >= 1f)
			{
				SetPhase(BasePhase.Repaired);
			}
			else
			{
				ApplyReveal(Mathf.FloorToInt(num2));
			}
		}
	}

	private void SetPhase(BasePhase next)
	{
		phase = next;
		bool flag = phase == BasePhase.Sound;
		bool flag2 = phase == BasePhase.Repaired;
		pavementFilter.sharedMesh = (flag ? stockPavementMesh : renderedPavementMesh);
		stockPavementRenderer.sharedMaterial = (flag ? stockPavementMaterial : runwayAggregate);
		cart.gameObject.SetActive(value: false);
		GameObject[] array = turnarounds;
		foreach (GameObject gameObject in array)
		{
			if ((bool)gameObject)
			{
				gameObject.SetActive(flag2);
			}
		}
		ApplyReveal(flag2 ? patches.Count : 0);
	}

	private void ApplyReveal(int count)
	{
		bool flag = phase == BasePhase.Worn || phase == BasePhase.Repairing;
		wornMarkings.SetActive(flag);
		finishedMarkings.SetActive(!flag);
		for (int i = 0; i < patches.Count; i++)
		{
			bool flag2 = i < count;
			patches[i].SetActive(flag2);
			cracks[i].SetActive(flag && !flag2);
		}
	}

	private void TryBuildTurnarounds()
	{
		List<MeshCollider> list = new List<MeshCollider>();
		Terrain[] array = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
		for (int i = 0; i < array.Length; i++)
		{
			MeshCollider component = array[i].GetComponent<MeshCollider>();
			if ((bool)component && component.enabled && (bool)component.sharedMesh)
			{
				list.Add(component);
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		for (int j = 0; j < turnarounds.Length; j++)
		{
			if ((bool)turnarounds[j])
			{
				continue;
			}
			float z = PadStation(dimensions.y, j);
			int[] array2 = new int[2] { -1, 1 };
			foreach (int side in array2)
			{
				if (TryBuildTurnaround(list, side, z, out var pad))
				{
					turnarounds[j] = pad;
					break;
				}
			}
		}
	}

	private bool TryBuildTurnaround(List<MeshCollider> grounds, int side, float z, out GameObject pad)
	{
		pad = null;
		float num = dimensions.x * 0.5f;
		Vector3[] array = new Vector3[425];
		Color[] array2 = new Color[array.Length];
		Vector2 shoulder = ShoulderProfile();
		float num2 = float.PositiveInfinity;
		float num3 = float.NegativeInfinity;
		for (int i = 0; i < 25; i++)
		{
			float num4 = (float)i / 24f * 2f - 1f;
			PadEdges(num4, out var inside, out var outside, out var entrance);
			for (int j = 0; j < 17; j++)
			{
				float t = (float)j / 16f;
				float num5 = Mathf.Lerp(inside, outside, t);
				Vector3 position = new Vector3((float)side * (num + num5), 0f, z + num4 * 19f);
				Vector3 point = surface.TransformPoint(position);
				if (!TryTurnaroundGround(grounds, point, out var hit) || hit.normal.y < 0.975f || (j == 0 && Mathf.Abs(hit.point.y - point.y) > 0.65f))
				{
					return false;
				}
				num2 = Mathf.Min(num2, hit.point.y);
				num3 = Mathf.Max(num3, hit.point.y);
				if (num3 - num2 > 2.4f)
				{
					return false;
				}
				int num6 = i * 17 + j;
				array[num6] = SeatGravel(hit.point, shoulder);
				float magnitude = new Vector2((num5 - 10f) / 7.4f, num4 * 19f / 11.8f).magnitude;
				float a = Mathf.Clamp01(1f - Mathf.Abs(magnitude - 1f) * 3.2f);
				float b = entrance * Mathf.Clamp01(1f - Mathf.Abs(num4 * 19f) / 6.5f);
				float a2 = Mathf.Min(outside - num5, (1f - Mathf.Abs(num4)) * 19f);
				a2 = Mathf.Min(a2, num5 - inside + 3f * entrance);
				array2[num6] = GravelSample(position.x, position.z, Mathf.Max(a, b), a2);
			}
		}
		Vector3 center = surface.TransformPoint(new Vector3((float)side * (num + 11.5f), 0f, z));
		center.y = num3 + 2.4f;
		GameObject gameObject = Pavement(runway);
		Collider[] array3 = Physics.OverlapBox(center, new Vector3(11.5f, 4.8f, 19f), surface.rotation, -5, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array3)
		{
			if (!(collider.GetComponentInParent<PlaneContainer>() != null) && (!gameObject || !collider.transform.IsChildOf(gameObject.transform)) && (!(collider is MeshCollider item) || !grounds.Contains(item)))
			{
				return false;
			}
		}
		pad = BuildGravel("Runway end turnaround", array, array2, 17, 25, side < 0);
		return true;
	}

	private static bool TryTurnaroundGround(List<MeshCollider> grounds, Vector3 point, out RaycastHit hit)
	{
		Ray ray = new Ray(point + Vector3.up * 12f, Vector3.down);
		foreach (MeshCollider ground in grounds)
		{
			Bounds bounds = ground.bounds;
			if (point.x >= bounds.min.x && point.x <= bounds.max.x && point.z >= bounds.min.z && point.z <= bounds.max.z && ground.Raycast(ray, out hit, 24f))
			{
				return true;
			}
		}
		hit = default;
		return false;
	}

	private bool TryBuildGravelApron()
	{
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		Camera main = Camera.main;
		float num = 2011.6799f + dimensions.y * 0.5f;
		if ((!main || (main.transform.position - transform.position).sqrMagnitude > num * num) && (!instance || (instance.transform.position - transform.position).sqrMagnitude > num * num))
		{
			return false;
		}
		List<MeshCollider> list = new List<MeshCollider>();
		Terrain[] array = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].TryGetComponent<MeshCollider>(out var component) && component.enabled && (bool)component.sharedMesh)
			{
				list.Add(component);
			}
		}
		Vector3 serviceOffset = OpeningAirfields.ServiceOffset;
		Vector3[] array2 = new Vector3[825];
		Color[] array3 = new Color[array2.Length];
		Vector2 shoulder = ShoulderProfile();
		for (int j = 0; j < 25; j++)
		{
			for (int k = 0; k < 33; k++)
			{
				float num2 = (float)k / 32f;
				float num3 = (float)j / 24f * 2f - 1f;
				float num4 = 2.8f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.57f, 1f, Mathf.Abs(num3)));
				float num5 = serviceOffset.x + 16f - num4 + 0.65f * Mathf.Sin(num3 * 4.1f);
				float num6 = Mathf.Lerp(dimensions.x * 0.5f - 0.06f, num5, num2);
				float num7 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.45f, num2));
				float num8 = Mathf.Lerp(6.2f, 16.3f, num7) + num7 * 0.65f * Mathf.Sin(num6 * 0.61f + num3);
				float num9 = serviceOffset.z + num3 * num8;
				Vector3 point = surface.TransformPoint(new Vector3(num6, 0f, num9));
				if (!TryTurnaroundGround(list, point, out var hit))
				{
					return false;
				}
				int num10 = j * 33 + k;
				array2[num10] = SeatGravel(hit.point, shoulder);
				float edgeDistance = Mathf.Min(num5 - num6, (1f - Mathf.Abs(num3)) * num8);
				float num11 = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(num9 - serviceOffset.z) - 2.1f) / 2.1f);
				float b = 1f - Mathf.Clamp01(new Vector2((num6 - serviceOffset.x) / 10f, (num9 - serviceOffset.z) / 7f).magnitude);
				array3[num10] = GravelSample(num6, num9, Mathf.Max(num11 * (1f - 0.65f * num7), b), edgeDistance);
				float value = Mathf.Max(Mathf.Abs(num6 - serviceOffset.x) - 8.6f, Mathf.Abs(num9 - serviceOffset.z) - 9.2f);
				float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 3.2f, value));
				float t2 = Mathf.PerlinNoise(num6 * 0.37f, num9 * 0.31f);
				Color b2 = Color.Lerp(new Color(0.39f, 0.395f, 0.37f), new Color(0.53f, 0.535f, 0.5f), t2);
				array3[num10] = Color.Lerp(array3[num10], b2, t);
			}
		}
		GameObject gameObject = BuildGravel("Wind Farm gravel taxi spur", array2, array3, 33, 25, reverse: false);
		float num12 = array2[428].y;
		Vector3 vector = OpeningAirfields.ServiceOffset + new Vector3(31.5f, 0f, 3f);
		float[] array4 = new float[2] { -7f, 7f };
		foreach (float x in array4)
		{
			float[] array5 = new float[2] { -11f, 11f };
			foreach (float z in array5)
			{
				if (TryTurnaroundGround(list, surface.TransformPoint(vector + new Vector3(x, 0f, z)), out var hit2))
				{
					num12 = Mathf.Max(num12, surface.InverseTransformPoint(hit2.point).y);
				}
			}
		}
		vector.y = num12;
		WindServiceWorkshop.Build(gameObject.transform, vector, array2, 33, 25);
		DressShoulder();
		return true;
	}

	private Vector2 ShoulderProfile()
	{
		Vector2 result = new Vector2(dimensions.x * 0.5f, 0f);
		GameObject gameObject = AccessTools.Field(typeof(RunwayGenerator), "outline")?.GetValue(runway) as GameObject;
		MeshFilter meshFilter = (gameObject ? gameObject.GetComponent<MeshFilter>() : null);
		if (!meshFilter || !meshFilter.sharedMesh)
		{
			return result;
		}
		Bounds bounds = meshFilter.sharedMesh.bounds;
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 position = bounds.center + Vector3.Scale(bounds.extents, new Vector3(i, j, k));
					Vector3 vector = surface.InverseTransformPoint(meshFilter.transform.TransformPoint(position));
					result.x = Mathf.Max(result.x, Mathf.Abs(vector.x));
					result.y = Mathf.Max(result.y, vector.y);
				}
			}
		}
		return result;
	}

	private Vector3 SeatGravel(Vector3 ground, Vector2 shoulder)
	{
		Vector3 result = surface.InverseTransformPoint(ground + Vector3.up * 0.018f);
		float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 1.7f, Mathf.Abs(result.x) - shoulder.x));
		result.y = Mathf.Lerp(result.y, Mathf.Max(result.y, shoulder.y + 0.012f), t);
		return result;
	}

	private static Color GravelSample(float x, float z, float traffic, float edgeDistance)
	{
		float num = Mathf.SmoothStep(0f, 1f, edgeDistance / (2f + 1.6f * Mathf.PerlinNoise(x * 0.22f, z * 0.18f)));
		Color result = Color.Lerp(new Color(0.46f, 0.45f, 0.33f), AirfieldGround.Gravel(x, z, traffic), num);
		result.a = num;
		return result;
	}

	private GameObject BuildGravel(string name, Vector3[] vertices, Color[] colors, int columns, int rows, bool reverse)
	{
		List<int> list = new List<int>((rows - 1) * (columns - 1) * 6);
		for (int i = 1; i < rows; i++)
		{
			for (int j = 1; j < columns; j++)
			{
				int num = i * columns + j;
				int num2 = num - columns - 1;
				int num3 = num - 1;
				int num4 = num - columns;
				if (reverse)
				{
					list.AddRange(new int[6] { num2, num, num3, num2, num4, num });
				}
				else
				{
					list.AddRange(new int[6] { num2, num3, num, num2, num, num4 });
				}
			}
		}
		Mesh mesh = new Mesh
		{
			name = name,
			vertices = vertices
		};
		mesh.SetTriangles(list, 0);
		mesh.RecalculateNormals();
		meshes.Add(mesh);
		Material sharedMaterial = GravelMaterial(name, mesh, vertices, colors, columns, rows);
		GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(surface, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		gameObject.GetComponent<MeshRenderer>().sharedMaterial = sharedMaterial;
		SurfaceHandling.Gravel(gameObject, columns, rows, colors);
		AirfieldGround.GroundLod(gameObject, columns, rows, reverse, meshes);
		gameObject.transform.SetParent(transform, worldPositionStays: true);
		return gameObject;
	}

	private Material GravelMaterial(string name, Mesh mesh, Vector3[] points, Color[] samples, int columns, int rows)
	{
		int num = (columns - 1) * 8 + 1;
		int num2 = (rows - 1) * 8 + 1;
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = (float)j / 8f;
				float num4 = (float)i / 8f;
				int num5 = Mathf.Min((int)num3, columns - 2);
				int num6 = Mathf.Min((int)num4, rows - 2);
				int num7 = num6 * columns + num5;
				int num8 = num7 + columns;
				num3 -= (float)num5;
				num4 -= (float)num6;
				Vector3 vector = Vector3.Lerp(Vector3.Lerp(points[num7], points[num7 + 1], num3), Vector3.Lerp(points[num8], points[num8 + 1], num3), num4);
				Color color = Color.Lerp(Color.Lerp(samples[num7], samples[num7 + 1], num3), Color.Lerp(samples[num8], samples[num8 + 1], num3), num4);
				array[i * num + j] = Aggregate(color, vector.x, vector.z);
			}
		}
		Vector2[] array2 = new Vector2[points.Length];
		for (int k = 0; k < array2.Length; k++)
		{
			array2[k] = new Vector2(((float)(k % columns * 8) + 0.5f) / (float)num, ((float)(k / columns * 8) + 0.5f) / (float)num2);
		}
		mesh.uv = array2;
		return GroundBlend(name, array, num, num2);
	}

	private static Color Aggregate(Color color, float x, float z)
	{
		float num = Mathf.PerlinNoise(x * 4.6f + 31f, z * 4.6f);
		float num2 = Mathf.PerlinNoise(x * 2.7f, z * 3.1f + 9f);
		float num3 = 0.095f * (num - 0.5f) + 0.055f * (num2 - 0.5f);
		if (num2 > 0.69f)
		{
			num3 += 0.022f;
		}
		color.r += num3;
		color.g += num3;
		color.b += num3 * 0.88f;
		return color;
	}

	private Material GroundBlend(string name, Color32[] pixels, int width, int height)
	{
		Texture2D texture2D = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true)
		{
			name = name,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		texture2D.SetPixels32(pixels);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		groundMaps.Add(texture2D);
		Shader shader = ((UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) ? Shader.Find("Legacy Shaders/Transparent/Diffuse") : null);
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Sprites/Default");
		}
		Material material = new Material(shader)
		{
			name = name,
			mainTexture = texture2D,
			color = Color.white
		};
		materials.Add(material);
		return material;
	}

	private void DressShoulder()
	{
		GameObject gameObject = AccessTools.Field(typeof(RunwayGenerator), "outline")?.GetValue(runway) as GameObject;
		if (!gameObject || !gameObject.TryGetComponent<MeshFilter>(out shoulderFilter) || !gameObject.TryGetComponent<Renderer>(out shoulderRenderer) || !shoulderFilter.sharedMesh)
		{
			return;
		}
		stockShoulder = shoulderFilter.sharedMesh;
		stockShoulderMaterial = shoulderRenderer.sharedMaterial;
		if (!stockShoulder.isReadable)
		{
			Material material = new Material(stockShoulderMaterial)
			{
				name = "Wind Farm verge",
				color = new Color(0.45f, 0.44f, 0.36f)
			};
			materials.Add(material);
			shoulderRenderer.sharedMaterial = material;
			return;
		}
		Mesh mesh = Object.Instantiate(stockShoulder);
		mesh.name = "Wind Farm gravel verge";
		Vector3[] vertices = mesh.vertices;
		Bounds bounds = default;
		for (int i = 0; i < vertices.Length; i++)
		{
			vertices[i] = surface.InverseTransformPoint(shoulderFilter.transform.TransformPoint(vertices[i]));
			if (i == 0)
			{
				bounds = new Bounds(vertices[i], Vector3.zero);
			}
			else
			{
				bounds.Encapsulate(vertices[i]);
			}
		}
		Vector2[] array = new Vector2[vertices.Length];
		for (int j = 0; j < array.Length; j++)
		{
			array[j] = new Vector2((0.5f + 96f * Mathf.InverseLerp(bounds.min.x, bounds.max.x, vertices[j].x)) / 97f, (0.5f + 1024f * Mathf.InverseLerp(bounds.min.z, bounds.max.z, vertices[j].z)) / 1025f);
		}
		mesh.uv = array;
		Color32[] array2 = new Color32[99425];
		for (int k = 0; k < 1025; k++)
		{
			for (int l = 0; l < 97; l++)
			{
				float num = Mathf.Lerp(bounds.min.x, bounds.max.x, (float)l / 96f);
				float num2 = Mathf.Lerp(bounds.min.z, bounds.max.z, (float)k / 1024f);
				if (Mathf.Abs(num) < dimensions.x * 0.5f - 1f && Mathf.Abs(num2) < dimensions.y * 0.5f - 1f)
				{
					array2[k * 97 + l] = new Color(0.49f, 0.47f, 0.4f);
					continue;
				}
				float num3 = Mathf.Min(Mathf.Min(num - bounds.min.x, bounds.max.x - num), Mathf.Min(num2 - bounds.min.z, bounds.max.z - num2));
				float num4 = 0.2f + 1.1f * Mathf.PerlinNoise(num * 0.21f, num2 * 0.12f);
				Color color = GravelSample(num, num2, 0.22f, Mathf.Max(0f, num3 - num4));
				color.a *= 0.88f;
				array2[k * 97 + l] = Aggregate(color, num, num2);
			}
		}
		meshes.Add(mesh);
		shoulderFilter.sharedMesh = mesh;
		shoulderRenderer.sharedMaterial = GroundBlend(mesh.name, array2, 97, 1025);
		shoulderRenderer.sharedMaterial.renderQueue = 2999;
	}

	private void RestoreShoulder()
	{
		if ((bool)shoulderFilter && (bool)stockShoulder)
		{
			shoulderFilter.sharedMesh = stockShoulder;
		}
		if ((bool)shoulderRenderer && (bool)stockShoulderMaterial)
		{
			shoulderRenderer.sharedMaterial = stockShoulderMaterial;
		}
	}

	private Material Paint(string name, Color color)
	{
		Material material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
		{
			name = name,
			color = color
		};
		if (material.HasProperty("_Smoothness"))
		{
			material.SetFloat("_Smoothness", 0.11f);
		}
		materials.Add(material);
		return material;
	}

	internal static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
		gameObject.name = name;
		Collider component = gameObject.GetComponent<Collider>();
		component.enabled = false;
		Object.Destroy(component);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = position;
		gameObject.transform.localScale = scale;
		gameObject.GetComponent<MeshRenderer>().sharedMaterial = material;
		return gameObject;
	}

	private void OnDestroy()
	{
		RestoreShoulder();
		if ((bool)pavementFilter && pavementFilter.sharedMesh == renderedPavementMesh)
		{
			pavementFilter.sharedMesh = stockPavementMesh;
		}
		if ((bool)stockPavementRenderer && stockPavementRenderer.sharedMaterial == runwayAggregate)
		{
			stockPavementRenderer.sharedMaterial = stockPavementMaterial;
		}
		foreach (Texture2D groundMap in groundMaps)
		{
			if ((bool)groundMap)
			{
				Object.Destroy(groundMap);
			}
		}
		foreach (Mesh mesh in meshes)
		{
			if ((bool)mesh)
			{
				Object.Destroy(mesh);
			}
		}
		foreach (Material material in materials)
		{
			if ((bool)material)
			{
				Object.Destroy(material);
			}
		}
	}
}
