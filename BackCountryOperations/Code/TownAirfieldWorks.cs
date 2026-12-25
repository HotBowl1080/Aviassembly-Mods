using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class TownAirfieldWorks : MonoBehaviour
{
	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> Pavement = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("runway");

	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> Shoulder = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("outline");

	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> LeftMarking = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("leftMarking");

	private static readonly AccessTools.FieldRef<RunwayGenerator, GameObject> RightMarking = AccessTools.FieldRefAccess<RunwayGenerator, GameObject>("rightMarking");

	private static readonly AccessTools.FieldRef<RunwayGenerator, List<GameObject>> CenterMarkings = AccessTools.FieldRefAccess<RunwayGenerator, List<GameObject>>("markings");

	private static readonly AccessTools.FieldRef<RunwayGenerator, Vector2> RunwaySize = AccessTools.FieldRefAccess<RunwayGenerator, Vector2>("runwaySize");

	private readonly List<Material> materials = new List<Material>();

	private readonly List<Texture2D> textures = new List<Texture2D>();

	private Texture2D earthNormals;

	private readonly List<Mesh> meshes = new List<Mesh>();

	private Vector3 bayCenter;

	private Vector2 dimensions;

	private bool maplewood;

	private bool village;

	private Transform bay;

	private Transform intactOutfall;

	private Transform brokenOutfall;

	private Transform rebuiltOutfall;

	private Renderer intactCulvert;

	private Material originalCulvertStone;

	private Material fittedCulvertStone;

	private Renderer apron;

	private Renderer distantApron;

	private Renderer dirtStrip;

	private RunwayGenerator generator;

	private readonly List<Renderer> replacedSurfaces = new List<Renderer>();

	private Material gradedGravel;

	private Material washedGravel;

	private float pavementTop;

	internal static void Prepare(AirportManager manager)
	{
		if (!manager)
		{
			return;
		}
		Airport homeBase = manager.GetHomeBase();
		RunwayGenerator[] array = UnityEngine.Object.FindObjectsByType<RunwayGenerator>(FindObjectsSortMode.None);
		foreach (RunwayGenerator runwayGenerator in array)
		{
			if (!Pavement(runwayGenerator))
			{
				continue;
			}
			Vector3 position = runwayGenerator.transform.position;
			bool flag = Near(position, TownContracts.MaplewoodPosition);
			bool flag2 = flag || Near(position, TownContracts.SpringHillsPosition);
			bool flag3 = homeBase != null && Near(position, homeBase.position) && CampaignProgress.IsDone(ValleyProgress.MaplewoodDrains);
			if (!flag2 && !flag3)
			{
				continue;
			}
			if (!runwayGenerator.TryGetComponent<TownAirfieldWorks>(out var component))
			{
				component = runwayGenerator.gameObject.AddComponent<TownAirfieldWorks>();
				component.Build(runwayGenerator, flag2, flag, flag3);
			}
			component.FitToTerrain();
			component.UpdateOutfall();
			if ((bool)component.apron && (bool)component.washedGravel)
			{
				Material material = ((component.QuakeAtMaplewood() && !CampaignProgress.IsDone(ValleyProgress.MaplewoodDrains)) ? component.washedGravel : component.gradedGravel);
				if (component.apron.sharedMaterial != material)
				{
					Renderer renderer = component.apron;
					Material sharedMaterial = (component.distantApron.sharedMaterial = material);
					renderer.sharedMaterial = sharedMaterial;
				}
			}
		}
	}

	private static bool Near(Vector3 position, Vector3 airport)
	{
		return new Vector2(position.x - airport.x, position.z - airport.z).sqrMagnitude < 7225f;
	}

	private void Build(RunwayGenerator runway, bool village, bool isMaplewood, bool baseBay)
	{
		dimensions = RunwaySize(runway);
		generator = runway;
		this.village = village;
		maplewood = isMaplewood;
		GameObject gameObject = Pavement(runway);
		if ((bool)gameObject && gameObject.TryGetComponent<Renderer>(out var component))
		{
			pavementTop = transform.InverseTransformPoint(new Vector3(transform.position.x, component.bounds.max.y, transform.position.z)).y;
		}
		if (village)
		{
			Material material = Paint("Compacted dirt", new Color(0.51f, 0.39f, 0.27f));
			material.mainTexture = Grain("Dirt and aggregate", 0.6f);
			material.mainTextureScale = new Vector2(4f, 50f);
			SetSurface(Pavement(runway), material);
			Material material2 = Paint("Grassy runway shoulder", new Color(0.41f, 0.41f, 0.29f));
			material2.mainTexture = material.mainTexture;
			material2.mainTextureScale = material.mainTextureScale;
			SetSurface(Shoulder(runway), material2);
			SetSurface(LeftMarking(runway), null);
			SetSurface(RightMarking(runway), null);
			List<GameObject> list = CenterMarkings(runway);
			if (list != null)
			{
				foreach (GameObject item in list)
				{
					SetSurface(item, null);
				}
			}
			Material material3 = Paint("Chalk runway edge markers", new Color(0.76f, 0.74f, 0.61f));
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = -4; j <= 4; j++)
				{
					WindFarmWorks.Box(transform, "Dirt runway edge marker", new Vector3((float)i * (dimensions.x * 0.5f - 0.65f), 0.045f, dimensions.y * 0.111f * (float)j), new Vector3(0.62f, 0.025f, (j == -4 || j == 4) ? 4f : 1.5f), material3);
				}
			}
		}
		if (!maplewood && !baseBay)
		{
			return;
		}
		bayCenter = (maplewood ? TownContracts.MaplewoodBay : TownContracts.BaseBay);
		bay = new GameObject(maplewood ? "Maplewood delivery bay" : "Base pump return bay").transform;
		bay.SetParent(transform, worldPositionStays: false);
		Material material4 = Paint("Delivery bay paint", new Color(0.85f, 0.64f, 0.32f));
		for (int k = -1; k <= 1; k += 2)
		{
			for (int l = -1; l <= 1; l += 2)
			{
				WindFarmWorks.Box(bay, "Delivery bay corner", bayCenter + new Vector3((float)k * 8.9f, 0.09f, (float)l * 10.5f), new Vector3(3.2f, 0.035f, 0.32f), material4);
				WindFarmWorks.Box(bay, "Delivery bay corner", bayCenter + new Vector3((float)k * 10.5f, 0.09f, (float)l * 8.9f), new Vector3(0.32f, 0.035f, 3.2f), material4);
			}
		}
	}

	private static void SetSurface(GameObject item, Material material)
	{
		if (!item)
		{
			return;
		}
		Renderer[] componentsInChildren = item.GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer renderer in componentsInChildren)
		{
			if ((bool)material)
			{
				renderer.sharedMaterial = material;
			}
			else
			{
				renderer.enabled = false;
			}
		}
	}

	private void FitToTerrain()
	{
		bool flag = maplewood && (!intactOutfall || (NeedsOutfallVariants() && !brokenOutfall));
		if ((!village || (bool)dirtStrip) && (!bay || (bool)apron) && !flag)
		{
			return;
		}
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		Camera main = Camera.main;
		if (!main && !instance)
		{
			return;
		}
		float num = 2011.6799f + dimensions.y * 0.5f + 50f;
		if ((!main || (main.transform.position - transform.position).sqrMagnitude > num * num) && (!instance || (instance.transform.position - transform.position).sqrMagnitude > num * num))
		{
			return;
		}
		List<MeshCollider> list = new List<MeshCollider>();
		Terrain[] array = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].TryGetComponent<MeshCollider>(out var component) && component.enabled && (bool)component.sharedMesh)
			{
				list.Add(component);
			}
		}
		if (village && !dirtStrip)
		{
			BuildDirtStrip(list);
		}
		if ((bool)bay && !apron)
		{
			TryBuildApron(list);
		}
		if ((bool)apron & flag)
		{
			BuildOutfall(list);
		}
	}

	private void BuildDirtStrip(List<MeshCollider> ground)
	{
		int num = Mathf.CeilToInt((dimensions.y + 8f) / 2.5f) + 1;
		Vector3[] array = new Vector3[33 * num];
		Color[] array2 = new Color[array.Length];
		float[] array3 = new float[array.Length];
		float[] array4 = new float[array.Length];
		List<int> triangles = new List<int>();
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < 33; j++)
			{
				float num2 = (float)i / ((float)num - 1f);
				float num3 = (float)j / 32f;
				float num4 = (num2 - 0.5f) * (dimensions.y + 8f);
				float num5 = (num3 - 0.5f) * (dimensions.x + 8f);
				if (!TryGround(ground, new Vector3(num5, 0f, num4), out var result))
				{
					return;
				}
				int num6 = i * 33 + j;
				array[num6] = result + Vector3.up * 0.018f;
				Mathf.PerlinNoise(num5 * 0.19f, num4 * 0.13f);
				float num7 = Mathf.Min(dimensions.x * 0.5f - Mathf.Abs(num5), dimensions.y * 0.5f - Mathf.Abs(num4));
				float num8 = (Mathf.PerlinNoise(num5 * 0.24f + 3.1f, num4 * 0.16f) - 0.5f) * 1.65f;
				float num9 = Mathf.SmoothStep(0f, 1f, (num7 + 0.9f + num8) / 2.9f);
				float num10 = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(num5 - 0.25f * Mathf.Sin(num4 * 0.12f)) - 2f) / 1.5f);
				float num11 = (maplewood ? (Mathf.Clamp01(1f - Mathf.Abs(num4 - bayCenter.z) / 10f) * Mathf.InverseLerp(0f, dimensions.x * 0.45f, num5)) : 0f);
				float num12 = Mathf.InverseLerp(0.31f, 0.47f, Mathf.Abs(num2 - 0.5f));
				array4[num6] = Mathf.Clamp01(num9 * (0.69f + 0.16f * num10 + 0.09f * num12) + 0.21f * num11);
				float num13 = Mathf.SmoothStep(0f, 1f, (num7 + 4f - 0.9f + num8) / 3.25f);
				array3[num6] = (array2[num6].a = num13 * Mathf.Lerp(0.76f, 0.98f, num9));
				AddQuad(triangles, i, j, num6, 33);
			}
		}
		dirtStrip = CreateSurface(transform, "Graded dirt strip", array, array2, triangles, 33, num);
		Airport airport = Singleton<AirportManager>.Instance?.GetClosestAirport(transform.position);
		RegionalRunwayWorks.Village(airport, transform, dimensions, array, 33, num);
		SurfaceHandling.BushStrip(dirtStrip.gameObject, 33, num, array3, array4);
		RunwaySurfaceFinish.Install(airport, dirtStrip, dirtStrip.transform.GetChild(0).GetComponent<Renderer>(), dirtStrip.GetComponent<TireSurface>(), dimensions, town: true);
		HideReplacedSurface(Pavement(generator));
		HideReplacedSurface(Shoulder(generator));
	}

	private void HideReplacedSurface(GameObject item)
	{
		if ((bool)item && item.TryGetComponent<Renderer>(out var component) && component.enabled)
		{
			replacedSurfaces.Add(component);
			component.enabled = false;
		}
	}

	internal static float MaplewoodTaxiAxis(float x, Vector3 bayCenter)
	{
		float num = Mathf.Max(0f, bayCenter.x - x);
		return bayCenter.z - 0.45f * num * Mathf.SmoothStep(0f, 1f, num / 8f);
	}

	internal static Color DirtAppearance(float x, float z, Vector2 dimensions, bool maplewood)
	{
		float num = (maplewood ? 27f : 83f);
		float num2 = dimensions.x * 0.5f;
		float num3 = dimensions.y * 0.5f;
		float num4 = Mathf.Min(num2 - Mathf.Abs(x), num3 - Mathf.Abs(z));
		if (num4 <= -4f)
		{
			return Color.clear;
		}
		float num5 = (Mathf.PerlinNoise(num, z * 0.024f + 19f) - 0.5f) * 1.3f;
		float num6 = num3 - Mathf.Abs(z);
		float num7 = Mathf.Min(num2 * 0.42f, 6.3f);
		float y = num6 - 16f;
		float num8 = Mathf.Abs(new Vector2(x * ((z > 0f) ? 1f : (-1f)) - num7, y).magnitude - num7);
		float num9 = Mathf.Clamp01(1f - num8 / 2.6f) * Mathf.Clamp01((20f - num6) / 3.5f);
		float num10 = 0f;
		if (maplewood && x > -3f && x <= num2 + 0.5f)
		{
			float num11 = Mathf.Abs(z - MaplewoodTaxiAxis(x, TownContracts.MaplewoodBay));
			num10 = Mathf.Clamp01(1f - Mathf.Abs(num11 - 1.8f) / 2.1f) * Mathf.SmoothStep(0f, 1f, (x + 3f) / 8f);
		}
		float num12 = Mathf.Abs(x - num5);
		float num13 = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(num12 - 1.95f) / 1.25f);
		float num14 = Mathf.SmoothStep(0f, 1f, (num6 - 7f) / 18f);
		float num15 = 0.51f + 0.31f * Mathf.PerlinNoise(num + 5f, z * 0.055f);
		float num16 = Mathf.Max(num13 * num14 * num15, Mathf.Max(num10 * 0.86f, num9 * 0.76f));
		float num17 = Mathf.PerlinNoise(x * 0.36f + num, z * 0.29f);
		float num18 = Mathf.PerlinNoise(num + Mathf.Sign(x) * 9f, z * 0.09f) - 0.5f;
		float num19 = num4 + 2.7f * num18 + 0.55f * (num17 - 0.5f);
		float num20 = Mathf.SmoothStep(0f, 1f, (num19 + 0.64f) / 2.9f);
		float num21 = Mathf.PerlinNoise(x * 0.091f + num, z * 0.031f);
		float num22 = Mathf.PerlinNoise(x * 2.72f + num, z * 2.13f) - 0.5f;
		Color a = (maplewood ? new Color(0.46f, 0.401f, 0.317f) : new Color(0.48f, 0.405f, 0.299f));
		Color b = (maplewood ? new Color(0.56f, 0.492f, 0.383f) : new Color(0.61f, 0.512f, 0.365f));
		Color b2 = Color.Lerp(a, b, 0.55f * num21 + 0.45f * num17);
		Color color = Color.Lerp(new Color(0.42f, 0.431f, 0.299f), new Color(0.5f, 0.494f, 0.352f), num21);
		Color color2 = Color.Lerp(color, b2, num20);
		float num23 = num22 * (0.055f - 0.023f * num16) - num16 * (0.046f + 0.012f * num21);
		color2.r += num23;
		color2.g += num23;
		color2.b += 0.89f * num23;
		if (num4 < -2.5f && num20 < 0.04f)
		{
			color2 = Color.Lerp(color2, color, 0.5f);
		}
		color2.a = Mathf.SmoothStep(0f, 1f, (num19 + 2.3f) / 2.4f) * 0.97f;
		return color2;
	}

	internal static Color ApronAppearance(float x, float z, float coverage, Vector3 bayCenter, bool maplewood)
	{
		float num = x - bayCenter.x;
		float num2 = z - bayCenter.z;
		float num3 = (maplewood ? MaplewoodTaxiAxis(x, bayCenter) : bayCenter.z);
		float num4 = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(z - num3) - 1.8f) / 1.25f);
		float b = Mathf.Clamp01(1f - new Vector2(num / 7.8f, num2 / 5f).magnitude);
		Vector2 vector = new Vector2(num + 3.5f, num2 + 4f);
		float num5 = Mathf.Clamp01(1f - Mathf.Abs(vector.magnitude - 4.6f) / 2.1f);
		float traffic = Mathf.Max(b: Mathf.Max(num5 * (Mathf.SmoothStep(0f, 1f, (0.65f * vector.y - vector.x + 0.7f) / 4.5f) * 0.8f), b), a: num4 * Mathf.Clamp01((3f - num) / 7f));
		Color color = AirfieldGround.Gravel(x, z, traffic);
		float num6 = Mathf.PerlinNoise(x * 2.7f + 11f, z * 2.1f) - 0.5f;
		color.r += 0.085f * num6;
		color.g += 0.082f * num6;
		color.b += 0.067f * num6;
		if (maplewood)
		{
			float num7 = Mathf.Clamp01(1f - new Vector2((num - 12f) / 6f, (num2 + 10f) / 4.5f).magnitude);
			color = Color.Lerp(color, new Color(0.445f, 0.424f, 0.339f), num7 * 0.65f);
		}
		color.a = coverage;
		return color;
	}

	private void TryBuildApron(List<MeshCollider> ground)
	{
		Vector3[] array = new Vector3[525];
		Color[] array2 = new Color[array.Length];
		List<int> triangles = new List<int>();
		for (int i = 0; i < 21; i++)
		{
			for (int j = 0; j < 25; j++)
			{
				float num = (float)j / 24f;
				float num2 = (float)i / 20f;
				float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.52f, num));
				float num4 = 2.5f * Mathf.InverseLerp(0.66f, 1f, Mathf.Abs(num2 * 2f - 1f));
				float num5 = bayCenter.x + 14f - num4;
				float num6 = dimensions.x * 0.5f;
				float num7 = (maplewood ? (num6 - 3.5f) : num6);
				float num8 = Mathf.Lerp(num7, num5, num);
				float num9 = Mathf.Lerp(5f, 15f, num3) + num3 * 0.45f * Mathf.Sin(num8 * 0.49f + num2);
				if (maplewood)
				{
					num9 += 1.6f * (1f - num3);
				}
				float num10 = (maplewood ? MaplewoodTaxiAxis(num8, bayCenter) : bayCenter.z) + (num2 * 2f - 1f) * num9;
				if (!TryGround(ground, new Vector3(num8, 0f, num10), out var result))
				{
					return;
				}
				int num11 = i * 25 + j;
				result.y += 0.021f;
				float t = 1f - Mathf.InverseLerp(dimensions.x * 0.5f + 4f, dimensions.x * 0.5f + 8f, num8);
				if (!maplewood)
				{
					result.y = Mathf.Lerp(result.y, Mathf.Max(result.y, pavementTop + 0.006f), t);
				}
				array[num11] = result;
				float num12 = Mathf.Min(num5 - num8, (1f - Mathf.Abs(num2 * 2f - 1f)) * num9);
				if (!village)
				{
					float num13 = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(num10 - bayCenter.z) - 1.7f) / 1.8f);
					float b = 1f - Mathf.Clamp01(new Vector2((num8 - bayCenter.x) / 8f, (num10 - bayCenter.z) / 6f).magnitude);
					array2[num11] = AirfieldGround.Gravel(num8, num10, Mathf.Max((1f - 0.65f * num3) * num13, b));
				}
				array2[num11].a = Mathf.SmoothStep(0f, 1f, num12 / (1.65f + Mathf.PerlinNoise(num8 * 0.23f, num10 * 0.17f)));
				if (maplewood)
				{
					array2[num11].a *= Mathf.SmoothStep(0f, 1f, (num8 - num7) / 2.7f);
				}
				AddQuad(triangles, i, j, num11, 25);
			}
		}
		foreach (Transform item in bay)
		{
			if (TryGround(ground, item.localPosition, out var result2))
			{
				item.localPosition = result2 + Vector3.up * 0.09f;
			}
		}
		apron = CreateSurface(bay, "Gravel taxi spur", array, array2, triangles, 25, 21);
		distantApron = apron.transform.GetChild(0).GetComponent<Renderer>();
		gradedGravel = apron.sharedMaterial;
		gradedGravel.renderQueue = 3001;
		SurfaceHandling.Gravel(apron.gameObject, 25, 21, array2);
		if (maplewood && !CampaignProgress.IsDone(ValleyProgress.MaplewoodDrains))
		{
			washedGravel = new Material(gradedGravel)
			{
				name = "Weathered apron",
				color = new Color(0.88f, 0.79f, 0.67f)
			};
			materials.Add(washedGravel);
		}
	}

	private bool QuakeAtMaplewood()
	{
		if (maplewood && OpeningAirfields.CareerOpening)
		{
			return OpeningAirfields.QuakeDamageActive;
		}
		return false;
	}

	private bool NeedsOutfallVariants()
	{
		if (!QuakeAtMaplewood())
		{
			return CampaignProgress.IsDone(ValleyProgress.MaplewoodDrains);
		}
		return true;
	}

	private void BuildOutfall(List<MeshCollider> ground)
	{
		Vector3 vector = bayCenter + new Vector3(15f, 0f, -11f);
		if (!TryGround(ground, vector, out var result))
		{
			return;
		}
		if (!intactOutfall)
		{
			intactOutfall = Group(bay, "Drainage outfall", result);
			originalCulvertStone = Paint("Drainage culvert concrete", new Color(0.52f, 0.5f, 0.43f));
			Material material = Paint("Drainage culvert opening", new Color(0.23f, 0.22f, 0.19f));
			intactCulvert = WindFarmWorks.Box(intactOutfall, "Drainage culvert", Vector3.up * 0.27f, new Vector3(1.8f, 0.54f, 1.7f), originalCulvertStone).GetComponent<Renderer>();
			WindFarmWorks.Box(intactOutfall, "Drainage culvert mouth", new Vector3(0f, 0.23f, -0.86f), new Vector3(1.12f, 0.34f, 0.025f), material);
		}
		if (NeedsOutfallVariants() && !brokenOutfall && TryGround(ground, vector + new Vector3(1.45f, 0f, -2.3f), out var result2) && TryGround(ground, vector + new Vector3(2.35f, 0f, 0.15f), out var result3))
		{
			brokenOutfall = Group(bay, "Maplewood damaged outfall and cordon", result);
			fittedCulvertStone = OutfallPaint("Outfall facing concrete", new Color(0.52f, 0.5f, 0.43f));
			Material material2 = OutfallPaint("Exposed fractured concrete", new Color(0.41f, 0.39f, 0.32f));
			WindFarmWorks.Box(brokenOutfall, "Standing cheek", new Vector3(-0.72f, 0.23f, 0f), new Vector3(0.32f, 0.54f, 1.7f), fittedCulvertStone);
			WindFarmWorks.Box(brokenOutfall, "Displaced cheek", new Vector3(0.85f, 0.15f, -0.08f), new Vector3(0.34f, 0.5f, 1.68f), material2).transform.localRotation = Quaternion.Euler(3f, 8f, -15f);
			WindFarmWorks.Box(brokenOutfall, "Fractured slab", new Vector3(-0.44f, 0.46f, 0.02f), new Vector3(0.96f, 0.18f, 1.78f), fittedCulvertStone).transform.localRotation = Quaternion.Euler(2f, -3f, -8f);
			WindFarmWorks.Box(brokenOutfall, "Collapsed slab", new Vector3(0.39f, 0.25f, -0.18f), new Vector3(0.73f, 0.18f, 1.67f), material2).transform.localRotation = Quaternion.Euler(-9f, 7f, 22f);
			WindFarmWorks.Box(brokenOutfall, "Dislodged coping", new Vector3(0.34f, 0.07f, -1.09f), new Vector3(0.56f, 0.22f, 0.32f), fittedCulvertStone).transform.localRotation = Quaternion.Euler(12f, 26f, 9f);
			Material timber = OutfallPaint("Cordon timber", new Color(0.39f, 0.31f, 0.22f));
			Material red = OutfallPaint("Oxide cordon paint", new Color(0.72f, 0.34f, 0.19f));
			Material white = OutfallPaint("Limewashed cordon boards", new Color(0.86f, 0.8f, 0.64f));
			Barricade(result2 - result, -12f, timber, white, red);
			Barricade(result3 - result, 79f, timber, white, red);
			rebuiltOutfall = Group(bay, "Maplewood rebuilt outlet collar", result);
			Material material3 = OutfallPaint("Replacement culvert concrete", new Color(0.6f, 0.58f, 0.5f));
			for (int i = -1; i <= 1; i += 2)
			{
				WindFarmWorks.Box(rebuiltOutfall, "Outlet wing wall", new Vector3((float)i * 0.91f, 0.18f, -1.12f), new Vector3(0.22f, 0.42f, 1.04f), material3).transform.localRotation = Quaternion.Euler(0f, (float)(-i) * 24f, 0f);
			}
			WindFarmWorks.Box(rebuiltOutfall, "Cast cap", new Vector3(0f, 0.56f, -0.76f), new Vector3(1.98f, 0.13f, 0.4f), material3);
		}
	}

	private Material OutfallPaint(string name, Color color)
	{
		Shader shader = Shader.Find("Legacy Shaders/VertexLit");
		if (!shader || !shader.isSupported)
		{
			return Paint(name, color);
		}
		Material material = new Material(shader)
		{
			name = name,
			color = color
		};
		if (material.HasProperty("_SpecColor"))
		{
			material.SetColor("_SpecColor", Color.black);
		}
		materials.Add(material);
		return material;
	}

	private void Barricade(Vector3 local, float yaw, Material timber, Material white, Material red)
	{
		Transform transform = Group(brokenOutfall, "Timber barricade", local);
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				WindFarmWorks.Box(transform, "Trestle leg", new Vector3((float)i * 0.77f, 0.4f, (float)j * 0.14f), new Vector3(0.12f, 0.9f, 0.11f), timber).transform.localRotation = Quaternion.Euler((float)(-j) * 18f, 0f, 0f);
			}
		}
		for (int k = -2; k <= 2; k++)
		{
			WindFarmWorks.Box(transform, "Striped cordon board", new Vector3((float)k * 0.44f, 0.79f, 0f), new Vector3(0.44f, 0.28f, 0.12f), (k % 2 == 0) ? white : red);
		}
	}

	private static Transform Group(Transform parent, string name, Vector3 local)
	{
		Transform transform = new GameObject(name).transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.localPosition = local;
		return transform;
	}

	private void UpdateOutfall()
	{
		if ((bool)brokenOutfall)
		{
			bool flag = QuakeAtMaplewood();
			bool flag2 = CampaignProgress.IsDone(ValleyProgress.MaplewoodDrains);
			Material material = (flag2 ? fittedCulvertStone : originalCulvertStone);
			if (intactCulvert.sharedMaterial != material)
			{
				intactCulvert.sharedMaterial = material;
			}
			brokenOutfall.gameObject.SetActive(flag && !flag2);
			intactOutfall.gameObject.SetActive(!flag | flag2);
			rebuiltOutfall.gameObject.SetActive(flag2);
		}
	}

	private static void AddQuad(List<int> triangles, int row, int column, int index, int columns)
	{
		if (column != 0 && row != 0)
		{
			triangles.Add(index - columns - 1);
			triangles.Add(index - 1);
			triangles.Add(index - columns);
			triangles.Add(index - columns);
			triangles.Add(index - 1);
			triangles.Add(index);
		}
	}

	private Renderer CreateSurface(Transform parent, string name, Vector3[] vertices, Color[] colors, List<int> triangles, int columns, int rows)
	{
		Mesh mesh = new Mesh
		{
			name = name,
			vertices = vertices,
			triangles = triangles.ToArray()
		};
		mesh.RecalculateNormals();
		meshes.Add(mesh);
		Material material;
		if (village)
		{
			material = BakeSurface(name, mesh, colors, vertices, columns, rows, parent == transform);
		}
		else
		{
			material = AirfieldGround.GroundMaterial(name, mesh, colors, columns, rows, out var map);
			textures.Add(map);
		}
		materials.Add(material);
		GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
		component.sharedMaterial = material;
		AirfieldGround.GroundLod(gameObject, columns, rows, reverse: false, meshes);
		if (material.HasProperty("_BumpMap"))
		{
			mesh.RecalculateTangents();
			gameObject.transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh.RecalculateTangents();
		}
		parent.GetComponent<AirfieldDetailRange>().IncludeRunway(dimensions);
		return component;
	}

	private Material BakeSurface(string name, Mesh mesh, Color[] samples, Vector3[] grid, int columns, int rows, bool runway)
	{
		int num = (columns - 1) * 5 + 1;
		int num2 = (rows - 1) * 5 + 1;
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			int num3 = Mathf.Min(i / 5, rows - 2);
			float t = (float)(i - num3 * 5) / 5f;
			for (int j = 0; j < num; j++)
			{
				int num4 = Mathf.Min(j / 5, columns - 2);
				float t2 = (float)(j - num4 * 5) / 5f;
				int num5 = num3 * columns + num4;
				int num6 = num5 + columns;
				Vector3 vector = Vector3.Lerp(Vector3.Lerp(grid[num5], grid[num5 + 1], t2), Vector3.Lerp(grid[num6], grid[num6 + 1], t2), t);
				if (runway)
				{
					array[i * num + j] = DirtAppearance(vector.x, vector.z, dimensions, maplewood);
					continue;
				}
				float coverage = Mathf.Lerp(Mathf.Lerp(samples[num5].a, samples[num5 + 1].a, t2), Mathf.Lerp(samples[num6].a, samples[num6 + 1].a, t2), t);
				array[i * num + j] = ApronAppearance(vector.x, vector.z, coverage, bayCenter, maplewood);
			}
		}
		Vector2[] array2 = new Vector2[grid.Length];
		for (int k = 0; k < array2.Length; k++)
		{
			array2[k] = new Vector2((0.5f + (float)(k % columns * 5)) / (float)num, (0.5f + (float)(k / columns * 5)) / (float)num2);
		}
		mesh.uv = array2;
		Texture2D texture2D = new Texture2D(num, num2, TextureFormat.RGBA32, mipChain: true)
		{
			name = name,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		textures.Add(texture2D);
		Shader shader = Shader.Find("Legacy Shaders/Transparent/Bumped Diffuse");
		if (!shader || !shader.isSupported)
		{
			shader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
		}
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
		if (material.HasProperty("_BumpMap"))
		{
			if (!earthNormals)
			{
				earthNormals = MakeEarthNormals();
			}
			material.SetTexture("_BumpMap", earthNormals);
			material.SetTextureScale("_BumpMap", new Vector2(mesh.bounds.size.x, mesh.bounds.size.z) / 3.2f);
		}
		return material;
	}

	private Texture2D MakeEarthNormals()
	{
		float[] array = new float[2304];
		Color32[] array2 = new Color32[array.Length];
		System.Random random = new System.Random(maplewood ? 2603 : 1013);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)random.NextDouble();
		}
		for (int j = 0; j < 48; j++)
		{
			for (int k = 0; k < 48; k++)
			{
				float num = array[j * 48 + (k + 48 - 1) % 48] - array[j * 48 + (k + 1) % 48];
				float num2 = array[(j + 48 - 1) % 48 * 48 + k] - array[(j + 1) % 48 * 48 + k];
				Vector3 normalized = new Vector3(num * 0.19f, num2 * 0.24f, 1f).normalized;
				array2[j * 48 + k] = new Color(0.5f + 0.5f * normalized.x, 0.5f + 0.5f * normalized.y, 0.5f + 0.5f * normalized.z, 1f);
			}
		}
		Texture2D texture2D = new Texture2D(48, 48, TextureFormat.RGBA32, mipChain: true, linear: true)
		{
			name = "Compacted earth mineral normals",
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Trilinear
		};
		texture2D.SetPixels32(array2);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		textures.Add(texture2D);
		return texture2D;
	}

	private bool TryGround(List<MeshCollider> ground, Vector3 local, out Vector3 result)
	{
		Vector3 vector = transform.TransformPoint(local);
		foreach (MeshCollider item in ground)
		{
			if (item.Raycast(new Ray(vector + Vector3.up * 20f, Vector3.down), out var hitInfo, 40f))
			{
				result = transform.InverseTransformPoint(hitInfo.point);
				return true;
			}
		}
		result = default;
		return false;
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
			material.SetFloat("_Smoothness", 0.05f);
		}
		materials.Add(material);
		return material;
	}

	private Texture2D Grain(string name, float brightness)
	{
		Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: true)
		{
			name = name,
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		Color32[] array = new Color32[4096];
		for (int i = 0; i < 64; i++)
		{
			for (int j = 0; j < 64; j++)
			{
				float num = brightness + 0.2f * Mathf.PerlinNoise((float)j * 0.15f, (float)i * 0.15f) + 0.19f * Mathf.PerlinNoise((float)j * 0.57f + 6f, (float)i * 0.51f);
				array[i * 64 + j] = new Color(num, num, num);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		textures.Add(texture2D);
		return texture2D;
	}

	private void OnDestroy()
	{
		foreach (Renderer replacedSurface in replacedSurfaces)
		{
			if ((bool)replacedSurface)
			{
				replacedSurface.enabled = true;
			}
		}
		foreach (Mesh mesh in meshes)
		{
			UnityEngine.Object.Destroy(mesh);
		}
		foreach (Material material in materials)
		{
			UnityEngine.Object.Destroy(material);
		}
		foreach (Texture2D texture in textures)
		{
			UnityEngine.Object.Destroy(texture);
		}
	}
}
