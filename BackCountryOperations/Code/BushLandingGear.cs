using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class BushLandingGear : IDisposable
{
	internal const float Travel = 0.28f;

	internal const float TailwheelTravel = 0.1f;

	internal const string LargeSuffix = "_Balloon";

	internal const string SteeringSuffix = "_Steerable";

	internal const string FixedSuffix = "_Fixed";

	internal const string BrakeSuffix = "_Brakes";

	private const string CoveredStrutId = "BCOYellowStrut";

	private const string ShockStrutId = "BCOShockStrut";

	private const string TailwheelId = "BCOTailwheel";

	private const int Segments = 40;

	private static readonly Vector3 Axle = new Vector3(0.82f, -0.82f, 0.05f);

	private readonly Harmony harmony = new Harmony("com.machworks.backcountryoperations.bushgear");

	private readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();

	private readonly Dictionary<string, GameObject> variantTemplates = new Dictionary<string, GameObject>();

	private static BushLandingGear current;

	private Transform storage;

	private GameObject[] gearParts;

	private GameObject[] legacyParts;

	private GameObject settings;

	private Mesh tube;

	private Mesh smallCasing;

	private Mesh largeCasing;

	private Mesh bumpMesh;

	private Mesh balloonBumpMesh;

	private Material painted;

	private Material steel;

	private Material chrome;

	private Material rubber;

	private PhysicsMaterial tailwheelStop;

	private ManualLogSource log;

	public static BushLandingGear Install(ManualLogSource log)
	{
		BushLandingGear bushLandingGear = (current = new BushLandingGear
		{
			log = log
		});
		try
		{
			bushLandingGear.Patch(typeof(PartPrefabs), "Awake", "RegisterParts");
			bushLandingGear.Patch(typeof(PartBar), "Awake", "AddCatalogButtons");
			bushLandingGear.Patch(typeof(PartPrefabs), "GetPartPrefab", "ResolveVariantTemplate");
			bushLandingGear.Patch(typeof(ResearchManager), "FindPart", "ResolveResearchPart", prefix: true);
			bushLandingGear.Patch(typeof(ResearchManager), "Awake", "RegisterResearchManager", prefix: true);
			bushLandingGear.Patch(typeof(ResearchTreeLayoutBuilder), "BuildLayout", "RegisterResearchLayout", prefix: true);
			bushLandingGear.Patch(typeof(Wheel), "Activate", "PrepareWheelForFlight");
			bushLandingGear.Patch(typeof(Wheel), "Deactivate", "ResetWheelForEditor");
			bushLandingGear.harmony.Patch(AccessTools.DeclaredMethod(typeof(Wheel), "FixedUpdate"), new HarmonyMethod(typeof(BushLandingGear), "SteerWheel"), null, new HarmonyMethod(typeof(BushLandingGear), "WheelContact"));
			bushLandingGear.Patch(typeof(WheelVisual), "UpdateWheelVisual", "RollWheel");
			bushLandingGear.harmony.Patch(AccessTools.DeclaredMethod(typeof(PlaneController), "UpdateControlls"), null, new HarmonyMethod(typeof(BushGroundHandling), "AssistTailLift"));
			bushLandingGear.Patch(typeof(PartSettingsPanel), "OpenSettings", "ConnectSettings");
			bushLandingGear.harmony.Patch(AccessTools.DeclaredMethod(typeof(PartPlacer), "UpdateSelection"), new HarmonyMethod(typeof(BushGearLengthHandle), "BeforeSelection"));
			bushLandingGear.Patch(typeof(PartPlacer), "Update", "UpdateLengthHandle");
			bushLandingGear.harmony.Patch(AccessTools.DeclaredMethod(typeof(PartPlacer), "MovePart", new Type[1] { typeof(BuildingPart) }), null, new HarmonyMethod(typeof(BushLandingGear), "AlignPlacedGear"));
			bushLandingGear.Patch(typeof(PartPlacer), "MoveMirrorPart", "AlignMirroredGear");
			bushLandingGear.Patch(typeof(PartPlacer), "CreateMirrorPart", "AllowGearMirror", prefix: true);
			bushLandingGear.Patch(typeof(PartPlacer), "GetMirrorPart", "FindPlacedMirror", prefix: true);
			bushLandingGear.Patch(typeof(PartPlacer), "PlaceSelectedPart", "AlignMirrorBeforePlacement", prefix: true);
			bushLandingGear.harmony.Patch(AccessTools.DeclaredMethod(typeof(PartPlacer), "PlacePart"), new HarmonyMethod(typeof(BushLandingGear), "AlignCommittedGear"));
			bushLandingGear.Patch(typeof(PartExploder), "GetRootObject", "ResolveExplosionRoot");
			return bushLandingGear;
		}
		catch (Exception arg)
		{
			bushLandingGear.Dispose();
			log.LogError($"Could not install bush landing gear: {arg}");
			return null;
		}
	}

	private void Patch(Type type, string target, string method, bool prefix = false)
	{
		HarmonyMethod harmonyMethod = new HarmonyMethod(typeof(BushLandingGear), method);
		harmony.Patch(AccessTools.DeclaredMethod(type, target), prefix ? harmonyMethod : null, prefix ? null : harmonyMethod);
	}

	private static void RegisterParts(PartPrefabs __instance, List<GameObject> ___allPartPrefabs)
	{
		try
		{
			if (current.gearParts == null)
			{
				current.Build(___allPartPrefabs);
			}
			if (current.gearParts == null)
			{
				return;
			}
			foreach (GameObject item in current.gearParts.Concat(current.legacyParts))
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
			current.log.LogError($"Could not build bush landing gear: {arg}");
		}
	}

	private static void RegisterResearchManager(ResearchManager __instance)
	{
		current.AddResearch(__instance.researchTree);
	}

	private static void RegisterResearchLayout(ResearchTreeLayoutBuilder __instance)
	{
		current.AddResearch(__instance.researchTree);
	}

	private void AddResearch(ResearchTree tree)
	{
		if ((bool)tree && gearParts != null && !tree.items.Any((ResearchTreeItem item) => (bool)item && item.Prefab == gearParts[0]))
		{
			ResearchTreeItem researchTreeItem = FindResearchNode(tree, "BikeWheel");
			ResearchTreeItem researchTreeItem2 = FindResearchNode(tree, "OldSteelWheel") ?? researchTreeItem;
			ResearchTreeItem researchTreeItem3 = FindResearchNode(tree, "SmallRearWheel") ?? researchTreeItem;
			int num = ResearchGrid.InsertAfter(tree, researchTreeItem2);
			int num2 = ((!researchTreeItem2) ? 1 : (ResearchGrid.GridIndex(researchTreeItem2.window.x) + 1));
			int tailColumn = (researchTreeItem3 ? ResearchGrid.GridIndex(researchTreeItem3.window.x) : 0);
			int tailRow;
			for (tailRow = (researchTreeItem3 ? (ResearchGrid.GridIndex(researchTreeItem3.window.y) + 1) : num); tree.items.Any((ResearchTreeItem item) => (bool)item && ResearchGrid.GridIndex(item.window.x) == tailColumn && ResearchGrid.GridIndex(item.window.y) == tailRow); tailRow++)
			{
			}
			ResearchTreeItem parent = AddResearchNode(tree, gearParts[0], researchTreeItem2, 5, new Rect((float)num2 * 200f, (float)num * 200f, 200f, 200f));
			AddResearchNode(tree, gearParts[1], parent, 10, new Rect((float)(num2 + 1) * 200f, (float)num * 200f, 200f, 200f));
			AddResearchNode(tree, gearParts[2], researchTreeItem3, 5, new Rect((float)tailColumn * 200f, (float)tailRow * 200f, 200f, 200f));
		}
	}

	private static ResearchTreeItem FindResearchNode(ResearchTree tree, string id)
	{
		return tree.items.FirstOrDefault((ResearchTreeItem item) => (bool)item && (bool)item.Prefab && item.Prefab.name == id);
	}

	private ResearchTreeItem AddResearchNode(ResearchTree tree, GameObject part, ResearchTreeItem parent, int cost, Rect window)
	{
		ResearchTreeItem researchTreeItem = ScriptableObject.CreateInstance<ResearchTreeItem>();
		researchTreeItem.name = part.name;
		researchTreeItem.Prefab = part;
		researchTreeItem.Cost1 = cost;
		researchTreeItem.window = window;
		tree.items.Add(researchTreeItem);
		if ((bool)parent)
		{
			parent.children.Add(researchTreeItem);
		}
		assets.Add(researchTreeItem);
		return researchTreeItem;
	}

	private static void AddCatalogButtons(PartBar __instance, GameObject[] ___prefabs, GameObject[] ___fullVersionPrefabs)
	{
		if (current.gearParts != null && (___prefabs ?? Array.Empty<GameObject>()).Concat(___fullVersionPrefabs ?? Array.Empty<GameObject>()).Any((GameObject part) => (bool)part && part.name == "BikeWheel"))
		{
			AccessTools.DeclaredMethod(typeof(PartBar), "SpawnButtons").Invoke(__instance, new object[1] { current.gearParts });
		}
	}

	private static void ResolveVariantTemplate(string __0, ref GameObject __result)
	{
		if (!__result && !string.IsNullOrEmpty(__0) && current.TryConfiguredTemplate(FixedGearId(__0), out var template))
		{
			__result = template;
		}
	}

	private static void ResolveResearchPart(ref string __0)
	{
		if (!string.IsNullOrEmpty(__0) && current.TryConfiguredTemplate(FixedGearId(__0), out var template))
		{
			__0 = template.GetComponentInChildren<BushWheelPart>(includeInactive: true).PartId;
		}
	}

	private bool TryConfiguredTemplate(string id, out GameObject template)
	{
		if (TryGearTemplate(id, out template))
		{
			return true;
		}
		bool flag = id.EndsWith("_Brakes", StringComparison.Ordinal);
		string id2 = (flag ? id.Substring(0, id.Length - "_Brakes".Length) : id);
		bool flag2 = TryLengthTemplate(id2, out var template2, out var percent);
		if (!flag2 && (!flag || !TryGearTemplate(id2, out template2)))
		{
			return false;
		}
		if (!template2.GetComponentInChildren<BushWheelPart>(includeInactive: true).SupportsLength)
		{
			return false;
		}
		template = UnityEngine.Object.Instantiate(template2, storage, worldPositionStays: false);
		BushWheelPart componentInChildren = template.GetComponentInChildren<BushWheelPart>(includeInactive: true);
		if (flag2)
		{
			componentInChildren.SetLengthPercent(percent);
		}
		if (flag)
		{
			componentInChildren.SetUpgradedBrakes(fitted: true);
		}
		variantTemplates.Add(id, template);
		return true;
	}

	private bool TryLengthTemplate(string id, out GameObject template, out int percent)
	{
		template = null;
		percent = 0;
		int num = id.LastIndexOf("_Length", StringComparison.Ordinal);
		if (num < 0 || !int.TryParse(id.Substring(num + 7), out percent) || percent < 65 || percent > 112)
		{
			return false;
		}
		string id2 = id.Substring(0, num);
		if (TryGearTemplate(id2, out template))
		{
			return template.GetComponentInChildren<BushWheelPart>(includeInactive: true).SupportsLength;
		}
		return false;
	}

	private bool TryGearTemplate(string id, out GameObject template)
	{
		if (variantTemplates.TryGetValue(id, out template))
		{
			return true;
		}
		template = gearParts?.FirstOrDefault((GameObject part) => part.name == id);
		return template;
	}

	private static string FixedGearId(string name)
	{
		string text = WithoutClone(name);
		if (!text.StartsWith("BCOYellowStrut", StringComparison.Ordinal) && !text.StartsWith("BCOShockStrut", StringComparison.Ordinal))
		{
			return text;
		}
		int num = text.LastIndexOf("_Length", StringComparison.Ordinal);
		int num2 = ((num < 0) ? text.Length : num) - "_Retract".Length;
		if (num2 < 0 || string.CompareOrdinal(text, num2, "_Retract", 0, "_Retract".Length) != 0)
		{
			return text;
		}
		return text.Remove(num2, "_Retract".Length);
	}

	private static void UpdateLengthHandle(PartPlacer __instance)
	{
		BushGearLengthHandle.UpdateFor(__instance);
	}

	internal static string WithoutClone(string name)
	{
		return name.Replace("(Clone)", "");
	}

	private static void ConnectSettings(PartSettingsPanel __instance, PlanePart __0, bool __1)
	{
		if (!__1 && __0.TryGetComponent<BushWheelPart>(out var _) && (bool)__instance.content && __instance.content.TryGetComponent<BushTireSettings>(out var component2))
		{
			component2.Placer = __instance.partPlacer;
			component2.RefreshMirrorSettings();
		}
	}

	private static BushWheelPart CustomGear(BuildingPart part)
	{
		BushWheelPart bushWheelPart = (part ? part.GetComponentInChildren<BushWheelPart>(includeInactive: true) : null);
		if (!bushWheelPart || string.IsNullOrEmpty(bushWheelPart.PartId))
		{
			return null;
		}
		return bushWheelPart;
	}

	private static bool AllowGearMirror(BuildingPart __0)
	{
		BushWheelPart bushWheelPart = CustomGear(__0);
		if ((bool)bushWheelPart)
		{
			return !bushWheelPart.IsTailwheel;
		}
		return true;
	}

	private static bool FindPlacedMirror(PartPlacer __instance, BuildingPart __0, ref BuildingPart __result)
	{
		BushWheelPart bushWheelPart = CustomGear(__0);
		if (!bushWheelPart)
		{
			return true;
		}
		BushWheelPart bushWheelPart2 = BushTireSettings.FindMatchingWheel(__instance, bushWheelPart);
		__result = (bushWheelPart2 ? bushWheelPart2.Part : null);
		return false;
	}

	private static void AlignPlacedGear(PartPlacer __instance, BuildingPart __0)
	{
		AlignGearToAirframe(__instance, __0);
		if ((bool)__0 && __0 == __instance.currentMovingPart && (bool)__instance.currentMirrorPart)
		{
			MatchMirrorPose(__instance, __instance.currentMirrorPart, __0);
		}
	}

	private static void AlignCommittedGear(PartPlacer __instance, BuildingPart __0)
	{
		if ((bool)__0 && (bool)__0.parent && !__0.hasBeenPlaced)
		{
			AlignGearToAirframe(__instance, __0);
		}
	}

	private static void AlignMirrorBeforePlacement(PartPlacer __instance)
	{
		MatchMirrorPose(__instance, __instance.currentMirrorPart, __instance.currentMovingPart);
	}

	private static void AlignMirroredGear(PartPlacer __instance, BuildingPart __0, BuildingPart __1, ref GameObject __result)
	{
		if (!MatchMirrorPose(__instance, __0, __1))
		{
			return;
		}
		BuildingPart buildingPart = (__result ? __result.GetComponentInParent<BuildingPart>() : null);
		BuildingPart parent = __1.parent;
		if ((bool)parent)
		{
			BuildingPart mirrorPart = __instance.GetMirrorPart(parent);
			if ((bool)mirrorPart && mirrorPart != parent && !CustomGear(mirrorPart))
			{
				__result = mirrorPart.gameObject;
			}
			else if (parent == __instance.partContainer.GetBasePart() || buildingPart == parent)
			{
				__result = parent.gameObject;
			}
		}
		if ((bool)CustomGear(__result ? __result.GetComponentInParent<BuildingPart>() : null))
		{
			__result = null;
		}
	}

	private static bool MatchMirrorPose(PartPlacer placer, BuildingPart mirror, BuildingPart original)
	{
		BushWheelPart bushWheelPart = CustomGear(original);
		SymmetryPlane symmetryPlane = placer.symmetryPlane;
		if (!bushWheelPart || bushWheelPart.IsTailwheel || !mirror || symmetryPlane == null)
		{
			return false;
		}
		Vector3 mirroredScale = symmetryPlane.GetMirroredScale(original.transform.localScale);
		Quaternion mirroredRotation = symmetryPlane.GetMirroredRotation(original.transform);
		if (mirror.transform.localScale != mirroredScale)
		{
			mirror.SetScale(mirroredScale);
		}
		BuildingPart buildingPart = placer.partContainer?.GetBasePart();
		if ((bool)buildingPart)
		{
			mirror.baseRotation = UprightGearRotation(buildingPart, mirroredScale.y < 0f);
			mirror.rotationOffset = Quaternion.Inverse(mirror.baseRotation) * mirroredRotation;
		}
		mirror.SetPositionAndRotation(symmetryPlane.GetMirroredPosition(original.transform.position), mirroredRotation);
		return true;
	}

	private static void AlignGearToAirframe(PartPlacer placer, BuildingPart part)
	{
		BushWheelPart bushWheelPart = CustomGear(part);
		BuildingPart buildingPart = placer.partContainer?.GetBasePart();
		if ((bool)bushWheelPart && (bool)buildingPart)
		{
			Vector3 position = part.transform.position;
			SymmetryPlane symmetryPlane = placer.symmetryPlane;
			float num = Vector3.Dot((symmetryPlane != null) ? ((position - symmetryPlane.GetMirroredPosition(position)) * 0.5f) : (position - buildingPart.transform.position), buildingPart.transform.right);
			Vector3 localScale = part.transform.localScale;
			bool flag = !bushWheelPart.IsTailwheel && (num < -0.025f || (Mathf.Abs(num) <= 0.025f && localScale.y < 0f));
			localScale.y = Mathf.Abs(localScale.y) * (flag ? (-1f) : 1f);
			if (part.transform.localScale != localScale)
			{
				part.SetScale(localScale);
			}
			part.baseRotation = UprightGearRotation(buildingPart, flag);
			part.SetRotation(part.baseRotation * part.rotationOffset.normalized);
		}
	}

	private static Quaternion UprightGearRotation(BuildingPart airframe, bool left)
	{
		return Quaternion.LookRotation(airframe.transform.forward, left ? (-airframe.transform.up) : airframe.transform.up);
	}

	private static void PrepareWheelForFlight(Wheel __instance)
	{
		if (__instance.TryGetComponent<BushWheelPart>(out var component))
		{
			component.PrepareForFlight();
		}
	}

	private static void ResetWheelForEditor(Wheel __instance)
	{
		if (__instance.TryGetComponent<BushWheelPart>(out var component))
		{
			component.ResetForEditor();
		}
	}

	private static void SteerWheel(Wheel __instance)
	{
		__instance.TryGetComponent<BushWheelPart>(out var component);
		if ((bool)component)
		{
			component.UpdateGroundHandling();
		}
		if (BushGroundHandling.Braking && !BushGroundHandling.IsTailwheel(__instance, component))
		{
			BushGroundHandling.BrakeWheel(__instance, component);
		}
	}

	private static IEnumerable<CodeInstruction> WheelContact(IEnumerable<CodeInstruction> method)
	{
		MethodInfo raycast = AccessTools.Method(typeof(Physics), "Raycast", new Type[5]
		{
			typeof(Vector3),
			typeof(Vector3),
			typeof(RaycastHit).MakeByRefType(),
			typeof(float),
			typeof(int)
		});
		MethodInfo contact = AccessTools.Method(typeof(BushLandingGear), "CastWheelContact");
		foreach (CodeInstruction instruction in method)
		{
			if (instruction.Calls(raycast))
			{
				yield return new CodeInstruction(OpCodes.Ldarg_0);
				instruction.operand = contact;
			}
			yield return instruction;
		}
	}

	private static bool CastWheelContact(Vector3 origin, Vector3 direction, out RaycastHit hit, float range, int layers, Wheel wheel)
	{
		if (!wheel.TryGetComponent<BushWheelPart>(out var component) || !component.Large)
		{
			return Physics.Raycast(origin, direction, out hit, range, layers);
		}
		return component.CastContact(origin, direction, out hit, range, layers);
	}

	private static void ResolveExplosionRoot(PlanePart __0, ref GameObject __result)
	{
		if (__0.TryGetComponent<BushWheelPart>(out var component))
		{
			__result = component.Part.gameObject;
		}
	}

	private static void RollWheel(WheelVisual __instance, Vector3 __1, Vector3 __2)
	{
		if (__instance.TryGetComponent<BushWheelPart>(out var component))
		{
			component.Roll(Vector3.Dot(__1, __2));
		}
	}

	private void Build(List<GameObject> catalog)
	{
		GameObject gameObject = catalog.FirstOrDefault((GameObject gameObject4) => (bool)gameObject4 && gameObject4.name == "OldSteelWheel") ?? catalog.FirstOrDefault((GameObject gameObject4) => (bool)gameObject4 && gameObject4.name == "BikeWheel");
		Wheel wheel = (gameObject ? gameObject.GetComponentInChildren<Wheel>(includeInactive: true) : null);
		if (!wheel || !wheel.partCollider)
		{
			throw new InvalidOperationException("Could not find the stock fixed-wheel physics template.");
		}
		GameObject gameObject2 = catalog.FirstOrDefault((GameObject gameObject4) => (bool)gameObject4 && gameObject4.name == "SmallRearWheel");
		Wheel wheel2 = (gameObject2 ? gameObject2.GetComponentInChildren<Wheel>(includeInactive: true) : null);
		BuildingPart buildingPart = (gameObject2 ? gameObject2.GetComponent<BuildingPart>() : null);
		GameObject gameObject3 = new GameObject("BackCountry Landing Gear Templates");
		gameObject3.SetActive(value: false);
		UnityEngine.Object.DontDestroyOnLoad(gameObject3);
		storage = gameObject3.transform;
		painted = (from gameObject4 in new GameObject[2] { gameObject2, gameObject }.Concat(catalog)
			where gameObject4
			select gameObject4).SelectMany((GameObject gameObject4) => gameObject4.GetComponentsInChildren<MeshRenderer>(includeInactive: true)).SelectMany((MeshRenderer renderer) => renderer.sharedMaterials).First((Material material) => (bool)material && material.name == "PartWhite");
		steel = MakeMaterial(painted, "Graphite steel", new Color(0.28f, 0.3f, 0.32f), 0.23f);
		chrome = MakeMaterial(painted, "Piston and rim alloy", new Color(0.73f, 0.76f, 0.79f), 0.38f);
		rubber = MakeMaterial(painted, "Tire rubber", new Color(0.2f, 0.21f, 0.22f), 0.08f);
		tailwheelStop = new PhysicsMaterial("Tailwheel bump stop")
		{
			bounciness = 0f,
			bounceCombine = PhysicsMaterialCombine.Minimum,
			staticFriction = 0.12f,
			dynamicFriction = 0.09f,
			frictionCombine = PhysicsMaterialCombine.Minimum
		};
		assets.Add(tailwheelStop);
		tube = Cylinder("Gear tube", 40);
		bumpMesh = Cylinder("Wheel bottom-out collision", 16);
		balloonBumpMesh = Lathe("Balloon tire bottom-out collision", 20, new Vector2(-0.5f, 0f), new Vector2(-0.5f, 0.38f), new Vector2(-0.38f, 0.48f), new Vector2(-0.25f, 0.5f), new Vector2(0.25f, 0.5f), new Vector2(0.38f, 0.48f), new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0f));
		smallCasing = TireMesh(large: false);
		largeCasing = TireMesh(large: true);
		settings = BushTireSettings.CreateTemplate(storage);
		ItemFraming framing = gameObject.GetComponent<BuildingPart>().framing;
		ItemFraming framing2 = (buildingPart ? buildingPart.framing : framing);
		if (!wheel2 || !wheel2.partCollider)
		{
			wheel2 = wheel;
		}
		legacyParts = new GameObject[2]
		{
			MakeLegacyTire(large: false, wheel, framing),
			MakeLegacyTire(large: true, wheel, framing)
		};
		gearParts = new GameObject[3]
		{
			MakeStrut(shocks: false, large: false, wheel, framing),
			MakeStrut(shocks: true, large: false, wheel, framing),
			MakeTailwheel(wheel2, framing2, steerable: true)
		};
		foreach (GameObject item in gearParts.Take(2))
		{
			foreach (BushGearLength value in Enum.GetValues(typeof(BushGearLength)))
			{
				bool[] array = new bool[2] { false, true };
				foreach (bool flag in array)
				{
					if ((value != BushGearLength.Standard) | flag)
					{
						RegisterVariant(item, value, large: false, flag);
					}
					RegisterVariant(item, value, large: true, flag);
				}
			}
		}
		RegisterVariant(gearParts[2], BushGearLength.Standard, large: false, steerable: false);
		log.LogInfo("Registered covered gear, exposed-shock gear, and a tailwheel with steering settings.");
	}

	private void RegisterVariant(GameObject part, BushGearLength length, bool large, bool steerable)
	{
		GameObject gameObject = UnityEngine.Object.Instantiate(part, storage, worldPositionStays: false);
		BushWheelPart componentInChildren = gameObject.GetComponentInChildren<BushWheelPart>(includeInactive: true);
		componentInChildren.SetLength(length);
		componentInChildren.SetLarge(large);
		componentInChildren.SetSteerable(steerable);
		variantTemplates.Add(gameObject.name, gameObject);
	}

	private BuildingPart NewPart(string id, string label, int layer, float price, float radius, ItemFraming framing)
	{
		Transform transform = Child(storage, id, Vector3.zero);
		transform.gameObject.layer = layer;
		BuildingPart buildingPart = transform.gameObject.AddComponent<BuildingPart>();
		buildingPart.partName = label;
		buildingPart.price = price;
		buildingPart.radius = radius;
		buildingPart.framing = framing;
		buildingPart.forwardOrientation = Vector3.forward;
		buildingPart.symetrical = true;
		buildingPart.snapPoints = new Transform[1] { Child(transform, "Airframe mount", Vector3.zero) };
		buildingPart.collisionPoint = buildingPart.snapPoints[0];
		buildingPart.collisionPoint.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
		return buildingPart;
	}

	private GameObject MakeStrut(bool shocks, bool large, Wheel stock, ItemFraming framing, bool steerable = false)
	{
		string text = (shocks ? "BCOShockStrut" : "BCOYellowStrut");
		BuildingPart buildingPart = NewPart(text + (large ? "_Balloon" : ""), shocks ? "Bush Gear Strut with Shocks" : "Covered Bush Gear Strut", stock.partCollider.layer, shocks ? 90f : 65f, 1.65f, framing);
		Child(buildingPart.transform, "Airframe mounting collider", new Vector3(0f, -0.018f, 0f)).gameObject.AddComponent<BoxCollider>().size = new Vector3(0.16f, 0.11f, 0.36f);
		Transform transform = Child(buildingPart.transform, "Adjustable strut", Vector3.zero);
		Vector3 axle = Axle;
		Vector3 vector = axle - Vector3.right * 0.065f;
		Vector3 vector2 = new Vector3(0.045f, -0.035f, 0.47f);
		Vector3 vector3 = new Vector3(-0.035f, -0.045f, -0.39f);
		Vector3 vector4 = (shocks ? new Vector3(-0.42f, -0.31f, 0.27f) : new Vector3(-0.31f, -0.29f, 0.05f));
		if (!shocks)
		{
			Render(transform, "Triangular fairing", Fairing(vector2, vector3, vector), painted);
		}
		Transform leading = Rod(transform, "Forward gear leg", vector2, vector, shocks ? 0.071f : 0.095f, painted, selectable: true);
		Transform trailing = Rod(transform, "Trailing gear leg", vector3, vector, shocks ? 0.054f : 0.08f, painted, selectable: true);
		if (shocks)
		{
			Rod(transform, "Inboard forward brace", vector2, vector4, 0.042f, painted, selectable: true);
			Rod(transform, "Inboard rear brace", vector3, vector4, 0.034f, painted);
			Rod(transform, "Inboard shock clevis", vector4 - Vector3.forward * 0.05f, vector4 + Vector3.forward * 0.05f, 0.088f, steel);
		}
		else
		{
			Rod(transform, "Upper mounting rail", vector2, vector3, 0.105f, painted, selectable: true);
			Rod(transform, "Inboard brace", Vector3.down * 0.05f, vector4, 0.075f, painted);
		}
		Rod(transform, "Forward airframe lug", vector2 + Vector3.up * 0.055f, vector2, 0.12f, painted);
		Rod(transform, "Rear airframe lug", vector3 + Vector3.up * 0.06f, vector3, 0.1f, painted);
		Transform spindle = Rod(transform, "Axle spindle", vector - Vector3.right * 0.04f, axle + Vector3.right * 0.08f, 0.09f, chrome, selectable: true);
		Vector3 vector5 = Vector3.Lerp(vector4, vector, 0.5f);
		Transform shockBody = Rod(transform, shocks ? "Inboard damper cylinder" : "Covered bungee housing", vector4, vector5, shocks ? 0.121f : 0.22f, shocks ? steel : painted);
		Transform shockRod = Rod(transform, "Exposed piston rod", vector5, vector, shocks ? 0.042f : 0.08f, chrome);
		BushWheelPart bushWheelPart = AddWheel(buildingPart, stock, axle, shocks, large, text, tailwheel: false, steerable);
		bushWheelPart.ConfigureStrut(transform);
		transform.gameObject.AddComponent<BushShockStrut>().Configure(bushWheelPart, vector4, vector, vector2, vector3, shockBody, shockRod, leading, trailing, spindle);
		return buildingPart.gameObject;
	}

	private GameObject MakeTailwheel(Wheel stock, ItemFraming framing, bool steerable)
	{
		BuildingPart buildingPart = NewPart("BCOTailwheel", "Bush Tailwheel", stock.partCollider.layer, 30f, 0.68f, framing);
		Transform transform = buildingPart.transform;
		Child(transform, "Tailwheel mounting collider", new Vector3(0f, -0.016f, 0f)).gameObject.AddComponent<BoxCollider>().size = new Vector3(0.12f, 0.075f, 0.16f);
		Vector3 vector = new Vector3(0f, -0.32f, -0.31f);
		Vector3 vector2 = vector + Vector3.up * 0.185f;
		Rod(transform, "Airframe attachment plate", Vector3.up * 0.01f, Vector3.down * 0.044f, 0.12f, painted);
		Rod(transform, "Spring leaf trailing arm", new Vector3(0f, -0.04f, 0.022f), vector2, 0.064f, steel, selectable: true);
		Rod(transform, "Caster pivot", vector2 + Vector3.up * 0.035f, vector2 - Vector3.up * 0.026f, 0.087f, chrome);
		AddWheel(buildingPart, stock, vector, shocks: false, large: false, "BCOTailwheel", tailwheel: true, steerable);
		return transform.gameObject;
	}

	private GameObject MakeLegacyTire(bool large, Wheel stock, ItemFraming framing)
	{
		BuildingPart buildingPart = NewPart(large ? "BCOLargeBushTire" : "BCOSmallBushTire", large ? "Large Bush Tire" : "Small Ribbed Tire", stock.partCollider.layer, large ? 40f : 25f, 1f, framing);
		AddWheel(buildingPart, stock, Vector3.zero, shocks: false, large, null);
		return buildingPart.gameObject;
	}

	private BushWheelPart AddWheel(BuildingPart part, Wheel stock, Vector3 axle, bool shocks, bool large, string id, bool tailwheel = false, bool steerable = false)
	{
		Transform transform = part.transform;
		float num = (tailwheel ? 0.1f : 0.28f);
		Transform transform2 = Child(transform, "Suspension anchor", axle);
		Transform transform3 = Child(transform2, "Sliding axle", Vector3.down * num / 2f);
		Transform transform4 = (tailwheel ? Child(transform3, "Caster swivel", Vector3.zero) : null);
		Transform transform5 = Child(transform4 ? transform4 : transform3, "Wheel axle rotation", Vector3.zero);
		transform5.localRotation = Quaternion.Euler(0f, 90f, 0f);
		MeshFilter component = Render(transform5, "Tire casing", smallCasing, rubber).GetComponent<MeshFilter>();
		Transform wheelHub = Render(transform5, "Alloy rim", tube, chrome);
		Transform hubCap = Render(transform5, "Outboard hub cap", tube, steel);
		Transform innerCollar = Render(transform5, "Inboard hub", tube, steel);
		if (tailwheel)
		{
			Vector3 vector = new Vector3(0f, 0.174f, 0.015f);
			Vector3 vector2 = vector + Vector3.left * 0.09f;
			Vector3 vector3 = vector + Vector3.right * 0.09f;
			Rod(transform4, "Caster spindle", vector, vector + Vector3.up * 0.075f, 0.044f, chrome);
			Rod(transform4, "Fork crown", vector2, vector3, 0.036f, painted);
			Rod(transform4, "Left fork", vector2, Vector3.left * 0.087f, 0.025f, painted);
			Rod(transform4, "Right fork", vector3, Vector3.right * 0.087f, 0.025f, painted);
			Rod(transform4, "Fork axle pin", Vector3.left * 0.107f, Vector3.right * 0.107f, 0.03f, chrome);
		}
		WheelVisual wheelVisual = transform2.gameObject.AddComponent<WheelVisual>();
		wheelVisual.lowerSuspension = transform3;
		wheelVisual.upperSuspensionLength = num;
		wheelVisual.wheel = null;
		GameObject gameObject = Child(transform2, "Workshop tire collision", Vector3.zero).gameObject;
		BoxCollider workshopCollider = gameObject.AddComponent<BoxCollider>();
		Transform transform6 = Child(transform2, "Full-compression tire collision", Vector3.zero);
		transform6.localRotation = Quaternion.Euler(0f, 90f, 0f);
		int num2 = (stock.stopCollider ? stock.stopCollider.layer : 2);
		if ((stock.layerMask.value & (1 << num2)) != 0)
		{
			num2 = 2;
		}
		transform6.gameObject.layer = num2;
		MeshCollider meshCollider = transform6.gameObject.AddComponent<MeshCollider>();
		meshCollider.sharedMesh = bumpMesh;
		meshCollider.convex = true;
		Collider component2;
		if (tailwheel)
		{
			meshCollider.sharedMaterial = tailwheelStop;
		}
		else if ((bool)stock.stopCollider && stock.stopCollider.TryGetComponent<Collider>(out component2))
		{
			meshCollider.sharedMaterial = component2.sharedMaterial;
		}
		transform6.gameObject.SetActive(value: false);
		Wheel wheel = transform2.gameObject.AddComponent<Wheel>();
		wheel.enabled = false;
		wheel.layerMask = stock.layerMask.value & ~(1 << num2);
		wheel.rayUpOffset = Mathf.Max(stock.rayUpOffset, 0.08f);
		wheel.suspensionDamping = stock.suspensionDamping * (shocks ? 1.25f : 1f);
		wheel.traction = stock.traction;
		wheel.maxFriction = stock.maxFriction;
		wheel.maxWeightCapacity = stock.maxWeightCapacity * (shocks ? 1.25f : 1f);
		wheel.maxImpactVelocity = stock.maxImpactVelocity * (shocks ? 1.18f : 1f);
		wheel.partCollider = gameObject;
		wheel.stopCollider = transform6.gameObject;
		wheel.settingsPrefab = ((id == null) ? null : settings);
		BushWheelPart bushWheelPart = transform2.gameObject.AddComponent<BushWheelPart>();
		bushWheelPart.Configure(part, wheel, wheelVisual, axle, id, transform5, component, wheelHub, hubCap, innerCollar, workshopCollider, transform6, smallCasing, largeCasing, meshCollider, bumpMesh, balloonBumpMesh, stock, shocks, transform4);
		bushWheelPart.SetLarge(large);
		bushWheelPart.SetSteerable(steerable);
		return bushWheelPart;
	}

	private Mesh TireMesh(bool large)
	{
		List<Vector2> list = new List<Vector2>
		{
			new Vector2(-0.79f, large ? 0.35f : 0.44f),
			new Vector2(-0.97f, 0.64f),
			new Vector2(-1f, 0.78f),
			new Vector2(-0.88f, 0.91f),
			new Vector2(-0.62f, 0.98f)
		};
		if (large)
		{
			list.Add(new Vector2(0f, 1f));
		}
		else
		{
			float[] array = new float[3] { -0.34f, 0f, 0.34f };
			foreach (float num in array)
			{
				list.Add(new Vector2(num - 0.08f, 1f));
				list.Add(new Vector2(num - 0.034f, 0.97f));
				list.Add(new Vector2(num + 0.034f, 0.97f));
				list.Add(new Vector2(num + 0.08f, 1f));
			}
		}
		list.AddRange((from point in list.Take(5).Reverse()
			select new Vector2(0f - point.x, point.y)).ToArray());
		return Lathe(large ? "Balloon tire casing" : "Ribbed tire casing", 40, list.ToArray());
	}

	private Mesh Cylinder(string name, int sides)
	{
		return Lathe(name, sides, new Vector2(-0.5f, 0f), new Vector2(-0.5f, 0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f));
	}

	private Mesh Lathe(string name, int sides, params Vector2[] profile)
	{
		Vector3[] array = new Vector3[sides * profile.Length];
		List<int> list = new List<int>();
		for (int i = 0; i < profile.Length; i++)
		{
			for (int j = 0; j < sides; j++)
			{
				float f = (float)j * 2f * MathF.PI / (float)sides;
				int num = i * sides + j;
				array[num] = new Vector3(Mathf.Cos(f) * profile[i].y, Mathf.Sin(f) * profile[i].y, profile[i].x);
				if (i != profile.Length - 1 && !(profile[i] == profile[i + 1]))
				{
					int num2 = i * sides + (j + 1) % sides;
					if (profile[i].y > 0f)
					{
						list.AddRange(new int[3]
						{
							num,
							num2,
							num + sides
						});
					}
					if (profile[i + 1].y > 0f)
					{
						list.AddRange(new int[3]
						{
							num2,
							num2 + sides,
							num + sides
						});
					}
				}
			}
		}
		return MakeMesh(name, array, list.ToArray());
	}

	private Mesh Fairing(Vector3 front, Vector3 rear, Vector3 end)
	{
		Vector3 vector = Vector3.Cross(end - front, rear - front).normalized * 0.023f;
		Vector3[] corners = new Vector3[6]
		{
			front + vector,
			rear + vector,
			end + vector,
			front - vector,
			rear - vector,
			end - vector
		};
		int[] array = new int[24]
		{
			0, 2, 1, 3, 4, 5, 0, 4, 3, 0,
			1, 4, 1, 5, 4, 1, 2, 5, 2, 3,
			5, 2, 0, 3
		};
		return MakeMesh("Triangular gear fairing", array.Select((int i) => corners[i]).ToArray(), Enumerable.Range(0, array.Length).ToArray());
	}

	private Mesh MakeMesh(string name, Vector3[] vertices, int[] triangles)
	{
		Mesh mesh = new Mesh
		{
			name = name,
			vertices = vertices,
			triangles = triangles
		};
		mesh.uv = vertices.Select((Vector3 vertex) => new Vector2(vertex.x + 0.5f, vertex.z + 0.5f)).ToArray();
		mesh.colors32 = Enumerable.Repeat(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue), vertices.Length).ToArray();
		mesh.RecalculateNormals();
		mesh.RecalculateTangents();
		mesh.RecalculateBounds();
		assets.Add(mesh);
		return mesh;
	}

	private Material MakeMaterial(Material stock, string name, Color color, float gloss)
	{
		Material material = new Material(stock)
		{
			name = name,
			mainTexture = null
		};
		if (material.HasProperty("_BaseColor"))
		{
			material.SetColor("_BaseColor", color);
		}
		if (material.HasProperty("_Color"))
		{
			material.SetColor("_Color", color);
		}
		if (material.HasProperty("_Glossiness"))
		{
			material.SetFloat("_Glossiness", gloss);
		}
		if (material.HasProperty("_Smoothness"))
		{
			material.SetFloat("_Smoothness", gloss);
		}
		if (material.HasProperty("_Metallic"))
		{
			material.SetFloat("_Metallic", 0f);
		}
		assets.Add(material);
		return material;
	}

	private Transform Rod(Transform parent, string name, Vector3 from, Vector3 to, float diameter, Material material, bool selectable = false)
	{
		Transform transform = Render(parent, name, tube, material);
		transform.localScale = Vector3.one * diameter;
		PositionRod(transform, from, to);
		if (selectable)
		{
			transform.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.82f, 0.82f, 0.89f);
		}
		return transform;
	}

	internal static void PositionRod(Transform rod, Vector3 from, Vector3 to)
	{
		rod.localPosition = (from + to) / 2f;
		rod.localRotation = Quaternion.LookRotation(to - from);
		Vector3 localScale = rod.localScale;
		localScale.z = Vector3.Distance(from, to);
		rod.localScale = localScale;
	}

	private Transform Render(Transform parent, string name, Mesh mesh, Material material)
	{
		Transform transform = Child(parent, name, Vector3.zero);
		transform.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		transform.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
		if (material == painted && painted.HasProperty("_Color"))
		{
			transform.gameObject.AddComponent<PaintableRenderer>().paintableMaterialIndex = 0;
		}
		return transform;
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
		if ((bool)storage)
		{
			UnityEngine.Object.Destroy(storage.gameObject);
		}
		foreach (UnityEngine.Object asset in assets)
		{
			UnityEngine.Object.Destroy(asset);
		}
		current = null;
	}
}
