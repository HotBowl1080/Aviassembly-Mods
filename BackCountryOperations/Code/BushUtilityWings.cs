using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class BushUtilityWings : IDisposable
{
	private struct WingState
	{
		internal float Incidence;

		internal float Lift;

		internal float Drag;

		internal bool Applied;
	}

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.utilitywings");

	private readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();

	private readonly Dictionary<string, GameObject> variants = new Dictionary<string, GameObject>();

	private GameObject[] wings;

	private GameObject storage;

	private GameObject controller;

	private GameObject settings;

	private Material wingFinish;

	private ManualLogSource log;

	private static BushUtilityWings current;

	internal static BushUtilityWings Install(ManualLogSource log)
	{
		BushUtilityWings bushUtilityWings = (current = new BushUtilityWings
		{
			log = log
		});
		try
		{
			bushUtilityWings.Patch(typeof(PartPrefabs), "Awake", null, "RegisterParts");
			bushUtilityWings.Patch(typeof(PartPrefabs), "GetPartPrefab", null, "ResolveVariant");
			bushUtilityWings.Patch(typeof(PartBar), "Awake", null, "AddCatalogButtons");
			bushUtilityWings.Patch(typeof(ResearchManager), "Awake", "RegisterResearch");
			bushUtilityWings.Patch(typeof(ResearchManager), "FindPart", "ResolveResearch");
			bushUtilityWings.Patch(typeof(ResearchTreeLayoutBuilder), "BuildLayout", "RegisterLayout");
			bushUtilityWings.Patch(typeof(PartSettingsPanel), "OpenSettings", null, "ConnectSettings");
			bushUtilityWings.Patch(typeof(PlaneContainer), "ActivateFlyMode", null, "PrepareFlight");
			bushUtilityWings.Patch(typeof(Wing), "UpdatePart", "ApplyFlaps", null, "RestoreWing");
			bushUtilityWings.Patch(typeof(BuildingPart), "Load", null, "RestoreLegacyWingColor");
			GroundEffect.Install(bushUtilityWings.harmony);
			return bushUtilityWings;
		}
		catch (Exception arg)
		{
			log.LogError($"Could not install bush wings and flaps: {arg}");
			bushUtilityWings.Dispose();
			return null;
		}
	}

	private void Patch(Type type, string target, string prefix = null, string postfix = null, string finalizer = null)
	{
		harmony.Patch(AccessTools.DeclaredMethod(type, target), (prefix == null) ? null : new HarmonyMethod(typeof(BushUtilityWings), prefix), (postfix == null) ? null : new HarmonyMethod(typeof(BushUtilityWings), postfix), null, (finalizer == null) ? null : new HarmonyMethod(typeof(BushUtilityWings), finalizer), null);
	}

	private static void RegisterParts(PartPrefabs __instance, List<GameObject> ___allPartPrefabs)
	{
		try
		{
			if (current.wings == null)
			{
				current.Build(___allPartPrefabs);
			}
			if (current.wings == null)
			{
				return;
			}
			GameObject[] array = current.wings;
			foreach (GameObject item in array)
			{
				if (!___allPartPrefabs.Contains(item))
				{
					___allPartPrefabs.Add(item);
				}
			}
			current.AddResearch(__instance.researchTree);
		}
		catch (Exception arg)
		{
			current.log.LogError($"Could not build bush wing prefabs: {arg}");
		}
	}

	private static void RegisterResearch(ResearchManager __instance)
	{
		current.AddResearch(__instance.researchTree);
	}

	private static void RegisterLayout(ResearchTreeLayoutBuilder __instance)
	{
		current.AddResearch(__instance.researchTree);
	}

	private void AddResearch(ResearchTree tree)
	{
		if (!tree || wings == null || tree.items.Any((ResearchTreeItem node) => (bool)node && node.Prefab == wings[0]))
		{
			return;
		}
		ResearchTreeItem researchTreeItem = tree.items.FirstOrDefault((ResearchTreeItem node) => (bool)node && (bool)node.Prefab && node.Prefab.name == "BiplaneWing");
		int num = ResearchGrid.InsertAfter(tree, researchTreeItem);
		int num2 = (researchTreeItem ? (ResearchGrid.GridIndex(researchTreeItem.window.x) + 1) : 0);
		for (int num3 = 0; num3 < wings.Length; num3++)
		{
			ResearchTreeItem researchTreeItem2 = ScriptableObject.CreateInstance<ResearchTreeItem>();
			researchTreeItem2.name = wings[num3].name;
			researchTreeItem2.Prefab = wings[num3];
			researchTreeItem2.Cost1 = ((num3 == 0) ? 5 : 10);
			researchTreeItem2.window = new Rect((float)(num2 + num3) * 200f, (float)num * 200f, 200f, 200f);
			tree.items.Add(researchTreeItem2);
			if ((bool)researchTreeItem)
			{
				researchTreeItem.children.Add(researchTreeItem2);
			}
			researchTreeItem = researchTreeItem2;
			assets.Add(researchTreeItem2);
		}
	}

	private static void AddCatalogButtons(PartBar __instance, GameObject[] ___prefabs, GameObject[] ___fullVersionPrefabs)
	{
		if (current.wings != null && (___prefabs ?? Array.Empty<GameObject>()).Concat(___fullVersionPrefabs ?? Array.Empty<GameObject>()).Any((GameObject part) => (bool)part && part.name == "BiplaneWing"))
		{
			AccessTools.DeclaredMethod(typeof(PartBar), "SpawnButtons").Invoke(__instance, new object[1] { current.wings });
		}
	}

	private static void ResolveVariant(string __0, ref GameObject __result)
	{
		if (!__result && !string.IsNullOrEmpty(__0) && current.variants.TryGetValue(BushLandingGear.WithoutClone(__0), out var value))
		{
			__result = value;
		}
	}

	private static void ResolveResearch(ref string __0)
	{
		if (!string.IsNullOrEmpty(__0) && current.variants.TryGetValue(BushLandingGear.WithoutClone(__0), out var value))
		{
			__0 = value.GetComponent<BushWingFlaps>().PartId;
		}
	}

	private static void ConnectSettings(PartSettingsPanel __instance, PlanePart __0, bool __1)
	{
		if (!__1 && __0.TryGetComponent<BushWingFlaps>(out var _) && (bool)__instance.content && __instance.content.TryGetComponent<BushFlapPanel>(out var component2))
		{
			component2.Placer = __instance.partPlacer;
		}
	}

	private static void PrepareFlight(PlaneContainer __instance)
	{
		if ((bool)current.controller)
		{
			current.controller.GetComponent<BushFlapControls>().Prepare(__instance);
		}
	}

	private static void RestoreLegacyWingColor(BuildingPart __instance)
	{
		if (__instance.GetCurrentColor().a == 0f && __instance.TryGetComponent<BushWingFlaps>(out var _))
		{
			__instance.SetColor(current.wingFinish.color, apply: true);
		}
	}

	private static void ApplyFlaps(Wing __instance, out WingState __state)
	{
		__state = default;
		if (__instance.TryGetComponent<BushWingFlaps>(out var component) && !(component.Deflection <= 0f))
		{
			__state = new WingState
			{
				Incidence = __instance.angleOfAttackOffset,
				Lift = __instance.liftForce,
				Drag = __instance.dragForce,
				Applied = true
			};
			float num = component.Deflection / 40f;
			__instance.angleOfAttackOffset += 7.5f * num;
			__instance.liftForce *= 1f + 0.34f * num;
			__instance.dragForce *= 1f + 1.15f * num;
		}
	}

	private static void RestoreWing(Wing __instance, WingState __state)
	{
		if (__state.Applied)
		{
			__instance.angleOfAttackOffset = __state.Incidence;
			__instance.liftForce = __state.Lift;
			__instance.dragForce = __state.Drag;
		}
	}

	private void Build(List<GameObject> catalog)
	{
		GameObject gameObject = catalog.FirstOrDefault((GameObject part) => (bool)part && part.name == "BiplaneWing");
		GameObject gameObject2 = catalog.FirstOrDefault((GameObject part) => (bool)part && part.name == "Wing");
		if (!gameObject || !gameObject2)
		{
			throw new InvalidOperationException("Could not find stock wing templates.");
		}
		Material material = catalog.Where((GameObject part) => (bool)part && part.name == "SmallRearWheel").SelectMany((GameObject part) => part.GetComponentsInChildren<MeshRenderer>(includeInactive: true)).SelectMany((MeshRenderer renderer) => renderer.sharedMaterials)
			.FirstOrDefault((Material entry) => (bool)entry && entry.name == "PartWhite");
		wingFinish = (material ? material : MakeMaterial(gameObject.GetComponentInChildren<MeshRenderer>(includeInactive: true).sharedMaterial, "Utility wing white", new Color(0.92f, 0.92f, 0.92f)));
		storage = new GameObject("BackCountry Utility Wing Templates");
		storage.SetActive(value: false);
		UnityEngine.Object.DontDestroyOnLoad(storage);
		settings = new GameObject("Wing flap settings", typeof(RectTransform), typeof(BushFlapPanel));
		settings.transform.SetParent(storage.transform, worldPositionStays: false);
		BuildingPart component = gameObject.GetComponent<BuildingPart>();
		Wing componentInChildren = gameObject.GetComponentInChildren<Wing>(includeInactive: true);
		if (!TryGetWoodenDimensions(component, componentInChildren, out var span, out var front, out var back))
		{
			span = 3.181f;
			front = 0.676f;
			back = -0.689f;
		}
		float num = front - back;
		wings = new GameObject[2]
		{
			MakeWing(component, componentInChildren, cub: true, span, num, front),
			MakeWing(gameObject2.GetComponent<BuildingPart>(), gameObject2.GetComponentInChildren<Wing>(includeInactive: true), cub: false, num * 2.9f, num, front)
		};
		GameObject[] array = wings;
		foreach (GameObject original in array)
		{
			BushFlapKit[] array2 = new BushFlapKit[2]
			{
				BushFlapKit.Utility,
				BushFlapKit.HighLift
			};
			foreach (BushFlapKit kit in array2)
			{
				GameObject gameObject3 = UnityEngine.Object.Instantiate(original, storage.transform, worldPositionStays: false);
				gameObject3.GetComponent<BushWingFlaps>().SetKit(kit);
				variants.Add(gameObject3.name, gameObject3);
			}
		}
		controller = new GameObject("BackCountry Flap Controls", typeof(BushFlapControls));
		UnityEngine.Object.DontDestroyOnLoad(controller);
		log.LogInfo("Registered Cub utility and 172 utility wings with integrated flap kits.");
	}

	private GameObject MakeWing(BuildingPart stock, Wing stockWing, bool cub, float span, float chord, float leadingEdge)
	{
		string text = (cub ? "BCOCubWing" : "BCO172Wing");
		Transform transform = Child(storage.transform, text, Vector3.zero);
		transform.gameObject.layer = stock.gameObject.layer;
		BuildingPart buildingPart = transform.gameObject.AddComponent<BuildingPart>();
		buildingPart.partName = (cub ? "Cub Utility Wing" : "172 Utility Wing");
		buildingPart.price = (cub ? 110f : 155f);
		buildingPart.radius = stock.radius;
		buildingPart.framing = stock.framing;
		buildingPart.snapPoints = Array.Empty<Transform>();
		buildingPart.tryOrientUpwards = stock.tryOrientUpwards;
		buildingPart.tryMatchParentRotation = stock.tryMatchParentRotation;
		buildingPart.ignoreSnappingOnTangentPlane = stock.ignoreSnappingOnTangentPlane;
		buildingPart.symetrical = stock.symetrical;
		buildingPart.flipSymmetry = stock.flipSymmetry;
		buildingPart.forwardOrientation = stock.forwardOrientation;
		Transform transform2 = Child(transform, "Airfoil frame", Vector3.zero);
		Transform orientation = stockWing.orientation;
		transform2.localRotation = Quaternion.Inverse(stock.transform.rotation) * orientation.rotation;
		Wing wing = transform.gameObject.AddComponent<Wing>();
		wing.area = new Vector2(stockWing.area.x * (cub ? 1.12f : 1.25f), stockWing.area.y);
		wing.angleOfAttackOffset = stockWing.angleOfAttackOffset + (cub ? 1.8f : 1f);
		wing.liftForce = stockWing.liftForce * (cub ? 1.16f : 1.05f);
		wing.dragForce = stockWing.dragForce * (cub ? 1.22f : 1.06f);
		wing.maxSpeed = stockWing.maxSpeed;
		wing.weight = stockWing.weight * (cub ? 1.12f : 0.9f);
		wing.settingsPrefab = settings;
		buildingPart.collisionPoint = Child(transform, "Root attach point", Vector3.zero);
		if ((bool)stock.collisionPoint)
		{
			buildingPart.collisionPoint.localPosition = stock.transform.InverseTransformPoint(stock.collisionPoint.position);
			buildingPart.collisionPoint.localRotation = Quaternion.Inverse(stock.transform.rotation) * stock.collisionPoint.rotation;
		}
		transform2.localPosition = buildingPart.collisionPoint.localPosition;
		wing.orientation = Child(transform2, "Lift center", new Vector3(span * 0.4f, 0f, leadingEdge - chord * 0.35f));
		float[] array = ((!cub) ? new float[7] { 0f, 0.065f, 0.56f, 0.59f, 0.85f, 0.94f, 1f } : new float[8] { 0f, 0.065f, 0.59f, 0.7f, 0.91f, 0.94f, 0.97f, 1f });
		AddPanel(transform2, "Fixed wing panel", cub, span, chord, leadingEdge, array, 0f, 0.74f, Vector3.zero);
		AddPanel(transform2, "Root trailing edge", cub, span, chord, leadingEdge, new float[2] { 0f, 0.065f }, 0.74f, 1f, Vector3.zero);
		AddPanel(transform2, "Tip trailing edge", cub, span, chord, leadingEdge, Array.FindAll(array, (float station) => station >= 0.94f), 0.74f, 1f, Vector3.zero);
		Vector3 vector = new Vector3(span * 0.07f, 0f, leadingEdge - chord * 0.74f);
		Transform transform3 = Child(transform2, "Inboard flap hinge", vector);
		AddPanel(transform3, "Inboard flap panel", cub, span, chord, leadingEdge, Array.FindAll(array, (float station) => station >= 0.065f && station <= 0.59f), 0.74f, 1f, vector);
		Vector3 vector2 = new Vector3(span * 0.59f, 0f, leadingEdge - chord * 0.73f);
		Transform transform4 = Child(transform2, "Aileron hinge", vector2);
		Transform transform5 = Child(transform4, "Aileron actuator", Vector3.zero);
		transform4.localRotation = Quaternion.Euler(0f, 90f, 0f);
		Transform transform6 = Child(transform5, "Aileron panel frame", Vector3.zero);
		transform6.localRotation = Quaternion.Euler(0f, -90f, 0f);
		AddPanel(transform6, "Outboard aileron panel", cub, span, chord, leadingEdge, Array.FindAll(array, (float station) => station >= 0.59f && station <= 0.94f), 0.74f, 1f, vector2);
		WingVisual wingVisual = transform.gameObject.AddComponent<WingVisual>();
		wingVisual.controlSurface = transform5;
		wingVisual.maxAngle = (cub ? 19f : 22f);
		Collider componentInChildren = stock.GetComponentInChildren<Collider>(includeInactive: true);
		Transform transform7 = Child(transform2, "Wing placement collider", new Vector3(span * 0.46f, 0f, leadingEdge - 0.43f * chord));
		if ((bool)componentInChildren)
		{
			transform7.gameObject.layer = componentInChildren.gameObject.layer;
		}
		transform7.gameObject.AddComponent<BoxCollider>().size = new Vector3(span * 0.94f, chord * 0.14f, chord * 0.87f);
		transform.gameObject.AddComponent<BushWingFlaps>().Configure(buildingPart, transform3, text);
		return transform.gameObject;
	}

	private static bool TryGetWoodenDimensions(BuildingPart stock, Wing wing, out float span, out float front, out float back)
	{
		span = 0f;
		front = float.NegativeInfinity;
		back = float.PositiveInfinity;
		Matrix4x4 inverse = Matrix4x4.TRS(stock.collisionPoint ? stock.collisionPoint.position : stock.transform.position, wing.orientation.rotation, stock.transform.lossyScale).inverse;
		MeshFilter[] componentsInChildren = stock.GetComponentsInChildren<MeshFilter>(includeInactive: true);
		foreach (MeshFilter meshFilter in componentsInChildren)
		{
			Mesh sharedMesh = meshFilter.sharedMesh;
			if (!sharedMesh || !sharedMesh.isReadable || !meshFilter.TryGetComponent<MeshRenderer>(out var component) || !component.enabled)
			{
				continue;
			}
			Matrix4x4 matrix4x = inverse * meshFilter.transform.localToWorldMatrix;
			Vector3[] vertices = sharedMesh.vertices;
			foreach (Vector3 point in vertices)
			{
				Vector3 vector = matrix4x.MultiplyPoint3x4(point);
				span = Mathf.Max(span, Mathf.Abs(vector.x));
				if (!(Mathf.Abs(vector.x) > 0.2f))
				{
					front = Mathf.Max(front, vector.z);
					back = Mathf.Min(back, vector.z);
				}
			}
		}
		if (span > 0.1f)
		{
			return front - back > 0.1f;
		}
		return false;
	}

	private static Vector3 Point(bool cub, float span, float chord, float leadingEdge, float station, float chordFraction, bool upper)
	{
		float num = Mathf.InverseLerp(cub ? 0.91f : 0.56f, 1f, station);
		float num2 = (cub ? Mathf.Lerp(1f, 0.48f, num * num) : Mathf.Lerp(1f, 0.64f, num));
		float num3 = leadingEdge - chord * (cub ? 0.19f : 0.072f) * num;
		float num4 = chord * num2;
		float num5 = 5f * (cub ? 0.115f : 0.105f) * (0.2969f * Mathf.Sqrt(chordFraction) - 0.126f * chordFraction + chordFraction * chordFraction * (-0.3516f + chordFraction * (0.2843f - 0.1036f * chordFraction)));
		float num6 = (cub ? 0.023f : 0.018f) * 4f * chordFraction * (1f - chordFraction);
		float num7 = num4 * (num6 + (upper ? num5 : (0f - num5)));
		return new Vector3(span * station, num7 + station * (cub ? 0.048f : 0.085f), num3 - chordFraction * num4);
	}

	private void AddPanel(Transform parent, string name, bool cub, float span, float chord, float leadingEdge, float[] stations, float first, float last, Vector3 pivot)
	{
		int num = 26;
		Vector3[] array = new Vector3[num * stations.Length];
		List<int> list = new List<int>(num * stations.Length * 6);
		for (int i = 0; i < stations.Length; i++)
		{
			float station = stations[i];
			for (int j = 0; j <= 12; j++)
			{
				float t = 0.5f - 0.5f * Mathf.Cos(MathF.PI * (float)j / 12f);
				array[i * num + j] = Point(cub, span, chord, leadingEdge, station, Mathf.Lerp(first, last, t), upper: true) - pivot;
				array[i * num + 12 + 1 + j] = Point(cub, span, chord, leadingEdge, station, Mathf.Lerp(last, first, t), upper: false) - pivot;
			}
		}
		for (int k = 0; k < stations.Length - 1; k++)
		{
			for (int l = 0; l < num; l++)
			{
				int num2 = k * num + l;
				int num3 = k * num + (l + 1) % num;
				list.AddRange(new int[6]
				{
					num2,
					num2 + num,
					num3,
					num3,
					num2 + num,
					num3 + num
				});
			}
		}
		int num4 = array.Length - num;
		for (int m = 1; m < num - 1; m++)
		{
			list.AddRange(new int[6]
			{
				0,
				m,
				m + 1,
				num4,
				num4 + m + 1,
				num4 + m
			});
		}
		Mesh mesh = new Mesh
		{
			name = name,
			vertices = array,
			triangles = list.ToArray()
		};
		mesh.uv = array.Select((Vector3 point) => new Vector2(point.x / span, point.z / chord)).ToArray();
		mesh.colors32 = Enumerable.Repeat(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue), array.Length).ToArray();
		mesh.RecalculateNormals();
		if (first == 0f)
		{
			Vector3[] normals = mesh.normals;
			for (int num5 = 0; num5 < stations.Length; num5++)
			{
				int num6 = num5 * num;
				int num7 = num6 + num - 1;
				Vector3 normalized = (normals[num6] + normals[num7]).normalized;
				normals[num6] = (normals[num7] = normalized);
			}
			mesh.normals = normals;
		}
		mesh.RecalculateTangents();
		assets.Add(mesh);
		Transform transform = Child(parent, name, Vector3.zero);
		transform.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		transform.gameObject.AddComponent<MeshRenderer>().sharedMaterial = wingFinish;
		transform.gameObject.AddComponent<PaintableRenderer>();
	}

	private Material MakeMaterial(Material source, string name, Color color)
	{
		Material material = new Material(source)
		{
			name = name,
			mainTexture = null,
			color = color
		};
		assets.Add(material);
		return material;
	}

	private static Transform Child(Transform parent, string name, Vector3 position)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.layer = parent.gameObject.layer;
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = position;
		return gameObject.transform;
	}

	public void Dispose()
	{
		harmony.UnpatchSelf();
		if ((bool)controller)
		{
			UnityEngine.Object.Destroy(controller);
		}
		if ((bool)storage)
		{
			UnityEngine.Object.Destroy(storage);
		}
		foreach (UnityEngine.Object asset in assets)
		{
			UnityEngine.Object.Destroy(asset);
		}
		current = null;
	}
}
