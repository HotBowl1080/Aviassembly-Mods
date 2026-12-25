using UnityEngine;
using UnityEngine.EventSystems;

namespace MachWorks.BackCountryOperations;

internal sealed class BushGearLengthHandle : MonoBehaviour
{
	private const float HandlePixels = 34f;

	private const float GrabRadius = 23f;

	private PartPlacer placer;

	private BushWheelPart wheel;

	private BushWheelPart mirror;

	private Transform handle;

	private MeshRenderer handleRenderer;

	private MaterialPropertyBlock handleStyle;

	private ProceduralGizmoManager visualSource;

	private float meshSize;

	private Vector2 startMouse;

	private Vector2 screenTravel;

	private int initialLength;

	private int mirrorLength;

	private bool dragging;

	internal static void UpdateFor(PartPlacer placer)
	{
		BuildingPart currentSelectedPart = placer.currentSelectedPart;
		BushWheelPart bushWheelPart = (((bool)currentSelectedPart && !placer.currentMovingPart && currentSelectedPart.hasBeenPlaced) ? currentSelectedPart.GetComponentInChildren<BushWheelPart>() : null);
		if (!placer.TryGetComponent<BushGearLengthHandle>(out var component))
		{
			if (!bushWheelPart || !bushWheelPart.SupportsLength)
			{
				return;
			}
			component = placer.gameObject.AddComponent<BushGearLengthHandle>();
			component.placer = placer;
		}
		if (component.wheel != bushWheelPart && component.dragging)
		{
			component.Finish();
		}
		component.wheel = bushWheelPart;
		component.PositionHandle();
	}

	private void PositionHandle()
	{
		bool flag = (bool)wheel && wheel.SupportsLength && !wheel.LegacyFitted && (bool)BuildingCamera.cam;
		if (flag && !handle)
		{
			ProceduralGizmoManager proceduralGizmoManager = (placer.procduralPartController ? placer.procduralPartController.gizmoManager : null);
			ProceduralSizeGizmo proceduralSizeGizmo = (((bool)proceduralGizmoManager && (bool)proceduralGizmoManager.gizmo1) ? proceduralGizmoManager.gizmo1.sizeGizmo : null);
			MeshFilter meshFilter = (proceduralSizeGizmo ? proceduralSizeGizmo.GetComponentInChildren<MeshFilter>(includeInactive: true) : null);
			if (!meshFilter || !meshFilter.sharedMesh || !meshFilter.TryGetComponent<MeshRenderer>(out var component))
			{
				return;
			}
			GameObject gameObject = new GameObject("Strut length handle", typeof(MeshFilter), typeof(MeshRenderer));
			handle = gameObject.transform;
			handle.SetParent(placer.transform, worldPositionStays: false);
			gameObject.layer = meshFilter.gameObject.layer;
			gameObject.GetComponent<MeshFilter>().sharedMesh = meshFilter.sharedMesh;
			handleRenderer = gameObject.GetComponent<MeshRenderer>();
			handleRenderer.sharedMaterials = component.sharedMaterials;
			handleStyle = new MaterialPropertyBlock();
			meshSize = Mathf.Max(0.01f, meshFilter.sharedMesh.bounds.size.magnitude);
			visualSource = proceduralGizmoManager;
		}
		if (!handle)
		{
			return;
		}
		handle.gameObject.SetActive(flag);
		if (flag)
		{
			Camera cam = BuildingCamera.cam;
			Vector3 lengthHandlePosition = wheel.LengthHandlePosition;
			Vector3 vector = cam.WorldToScreenPoint(lengthHandlePosition);
			handle.gameObject.SetActive(vector.z > 0f);
			handle.SetPositionAndRotation(lengthHandlePosition, Quaternion.LookRotation(wheel.LengthTravel.normalized, wheel.Part.transform.forward));
			float magnitude = (cam.WorldToScreenPoint(lengthHandlePosition + cam.transform.up) - vector).magnitude;
			handle.localScale = Vector3.one * (Mathf.Clamp(34f / Mathf.Max(1f, magnitude), 0.12f, 0.68f) / meshSize);
			if ((bool)visualSource)
			{
				bool flag2 = (MouseInput.GetMousePosition() - new Vector3(vector.x, vector.y)).sqrMagnitude <= 529f;
				handleStyle.SetColor("_Color", (dragging | flag2) ? visualSource.white : visualSource.black);
				handleRenderer.SetPropertyBlock(handleStyle);
			}
		}
	}

	internal static bool BeforeSelection(PartPlacer __instance)
	{
		if (__instance.TryGetComponent<BushGearLengthHandle>(out var component))
		{
			return !component.ReadDrag();
		}
		return true;
	}

	private bool ReadDrag()
	{
		if (!wheel || !handle || !handle.gameObject.activeInHierarchy || !BuildingCamera.cam)
		{
			Finish();
			return false;
		}
		Vector2 vector = MouseInput.GetMousePosition();
		if (!dragging)
		{
			if (!MouseInput.GetMouseButtonDown(0) || ((bool)EventSystem.current && EventSystem.current.IsPointerOverGameObject()))
			{
				return false;
			}
			Camera cam = BuildingCamera.cam;
			Vector3 vector2 = cam.WorldToScreenPoint(handle.position);
			if (vector2.z <= 0f || (vector - (Vector2)vector2).sqrMagnitude > 529f)
			{
				return false;
			}
			screenTravel = cam.WorldToScreenPoint(handle.position + wheel.LengthTravel) - vector2;
			if (screenTravel.sqrMagnitude < 25f)
			{
				return false;
			}
			mirror = BushTireSettings.FindMatchingWheel(placer, wheel);
			if ((bool)mirror && mirror.LegacyFitted)
			{
				return false;
			}
			startMouse = vector;
			initialLength = wheel.LengthPercent;
			mirrorLength = (mirror ? mirror.LengthPercent : initialLength);
			dragging = true;
		}
		if (!MouseInput.GetMouseButton(0))
		{
			Finish();
			return true;
		}
		float num = Vector2.Dot(vector - startMouse, screenTravel) / screenTravel.sqrMagnitude;
		int num2 = Mathf.Clamp(initialLength + Mathf.RoundToInt(num * 100f), 65, 112);
		if (Mathf.Abs(num2 - 100) <= 1)
		{
			num2 = 100;
		}
		wheel.SetLengthPercent(num2);
		if ((bool)mirror && num2 != initialLength)
		{
			mirror.SetLengthPercent(num2);
		}
		else if ((bool)mirror)
		{
			mirror.SetLengthPercent(mirrorLength);
		}
		return true;
	}

	private void Finish()
	{
		if (dragging && (((bool)wheel && wheel.LengthPercent != initialLength) || ((bool)mirror && mirror.LengthPercent != mirrorLength)) && (bool)Singleton<PlaneStorage>.Instance)
		{
			Singleton<PlaneStorage>.Instance.UpdateHistory();
		}
		dragging = false;
		mirror = null;
	}

	private void OnDisable()
	{
		Finish();
		if ((bool)handle)
		{
			handle.gameObject.SetActive(value: false);
		}
	}
}
