using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MachWorks.BackCountryOperations;

internal sealed class RunwayPreview : MonoBehaviour
{
	[Serializable]
	private sealed class RunwayRecord
	{
		public string worldAsset;

		public int worldVersionStartingFrom;

		public PointRecord thresholdA;

		public PointRecord thresholdB;

		public float width;
	}

	[Serializable]
	private struct PointRecord
	{
		public float x;

		public float z;
	}

	private static readonly FieldInfo PavementField = AccessTools.DeclaredField(typeof(RunwayGenerator), "runway");

	private ManualLogSource logger;

	private WorldAsset markedWorld;

	private Vector3 first;

	private Vector3 second;

	private Vector3 side;

	private float halfWidth;

	private int pointCount;

	private float nextSurveyTime;

	private bool automaticSurvey = true;

	private bool showOverlay;

	private string status = "Waiting for the starting runway to load.";

	private GameManager game;

	internal void Initialize(ManualLogSource source)
	{
		logger = source;
	}

	private void Update()
	{
		if (IsTitleScreen())
		{
			return;
		}
		if (automaticSurvey && Time.unscaledTime >= nextSurveyTime)
		{
			nextSurveyTime = Time.unscaledTime + 2f;
			TrySurveyStartingRunway();
		}
		Keyboard current = Keyboard.current;
		if (current != null)
		{
			if (current.f9Key.wasPressedThisFrame)
			{
				automaticSurvey = false;
				pointCount = 0;
				markedWorld = null;
				showOverlay = false;
				status = "Preview cleared. Aim at the first runway end and press F6.";
			}
			else if (current.f5Key.wasPressedThisFrame)
			{
				automaticSurvey = true;
				showOverlay = true;
				nextSurveyTime = 0f;
				status = "Looking for the starting runway.";
			}
			else if (current.f6Key.wasPressedThisFrame)
			{
				automaticSurvey = false;
				showOverlay = true;
				Mark(1);
			}
			else if (current.f7Key.wasPressedThisFrame && pointCount >= 1)
			{
				Mark(2);
			}
			else if (current.f8Key.wasPressedThisFrame && pointCount >= 2)
			{
				Mark(3);
			}
		}
	}

	private void TrySurveyStartingRunway()
	{
		ContinentManager continentManager = UnityEngine.Object.FindFirstObjectByType<ContinentManager>();
		WorldAsset worldAsset = ((continentManager != null) ? continentManager.worldAsset : null);
		AirportManager airportManager = UnityEngine.Object.FindFirstObjectByType<AirportManager>();
		if (worldAsset == null || airportManager == null)
		{
			return;
		}
		Airport airport = null;
		foreach (Airport airport2 in airportManager.airports)
		{
			if (airport2?.data != null && airport2.data.initialSpawnAirport)
			{
				airport = airport2;
			}
		}
		if (airport == null)
		{
			return;
		}
		GameObject gameObject = null;
		float num = 250000f;
		RunwayGenerator[] array = UnityEngine.Object.FindObjectsByType<RunwayGenerator>(FindObjectsSortMode.None);
		foreach (RunwayGenerator obj in array)
		{
			GameObject gameObject2 = PavementField?.GetValue(obj) as GameObject;
			if (!(gameObject2 == null))
			{
				float sqrMagnitude = (gameObject2.transform.position - airport.position).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					gameObject = gameObject2;
				}
			}
		}
		MeshFilter meshFilter = ((gameObject != null) ? gameObject.GetComponent<MeshFilter>() : null);
		if (meshFilter == null || meshFilter.sharedMesh == null)
		{
			status = "Waiting for the starting runway mesh. F6 starts a manual survey.";
			return;
		}
		Bounds bounds = meshFilter.sharedMesh.bounds;
		Transform transform = gameObject.transform;
		Vector3 center = bounds.center;
		center.y = bounds.max.y;
		Vector3 vector = transform.TransformPoint(center - Vector3.forward * bounds.extents.z);
		Vector3 vector2 = transform.TransformPoint(center + Vector3.forward * bounds.extents.z);
		Vector3 vector3 = transform.TransformPoint(center + Vector3.right * bounds.extents.x);
		Vector3 vector4 = vector2 - vector;
		vector4.y = 0f;
		Vector3 rhs = Vector3.Cross(Vector3.up, vector4.normalized);
		float num2 = Mathf.Abs(Vector3.Dot(vector3 - vector, rhs));
		if (vector4.sqrMagnitude < 1f || num2 < 0.5f)
		{
			status = "The runway mesh has invalid dimensions. F6 starts a manual survey.";
			return;
		}
		first = vector;
		second = vector2;
		side = rhs;
		halfWidth = num2;
		markedWorld = worldAsset;
		pointCount = 3;
		automaticSurvey = false;
		SaveRunway();
	}

	private void Mark(int point)
	{
		Camera main = Camera.main;
		Mouse current = Mouse.current;
		ContinentManager continentManager = UnityEngine.Object.FindFirstObjectByType<ContinentManager>();
		WorldAsset worldAsset = ((continentManager != null) ? continentManager.worldAsset : null);
		if (main == null || current == null || worldAsset == null)
		{
			status = "Load Base in flight mode before marking a point.";
			return;
		}
		if (point > 1 && markedWorld != worldAsset)
		{
			pointCount = 0;
			status = "The world changed. Mark the first end again with F6.";
			return;
		}
		if (!Physics.Raycast(main.ScreenPointToRay(current.position.ReadValue()), out var hitInfo, 3000f, -5, QueryTriggerInteraction.Ignore))
		{
			status = "No surface under the pointer. Aim at the pavement and try again.";
			return;
		}
		switch (point)
		{
		case 1:
			first = hitInfo.point;
			markedWorld = worldAsset;
			pointCount = 1;
			status = "First end marked. Aim at the opposite end and press F7.";
			break;
		case 2:
		{
			Vector3 vector = hitInfo.point - first;
			vector.y = 0f;
			if (vector.sqrMagnitude < 1f)
			{
				status = "The ends are too close together. Aim at the far end and press F7.";
				break;
			}
			second = hitInfo.point;
			side = Vector3.Cross(Vector3.up, vector.normalized);
			pointCount = 2;
			status = "Centerline marked. Aim at either pavement edge and press F8.";
			break;
		}
		default:
		{
			float num = Mathf.Abs(Vector3.Dot(hitInfo.point - first, side));
			if (num < 0.5f)
			{
				status = "That point is too close to the centerline. Aim at a pavement edge and press F8.";
				break;
			}
			halfWidth = num;
			pointCount = 3;
			SaveRunway();
			break;
		}
		}
	}

	private void SaveRunway()
	{
		try
		{
			string text = Path.Combine(Paths.BepInExRootPath, "BackCountryOperations", "runways");
			Directory.CreateDirectory(text);
			string text2 = Path.Combine(text, $"runway-{Guid.NewGuid():N}.json");
			RunwayRecord runwayRecord = new RunwayRecord
			{
				worldAsset = markedWorld.name,
				worldVersionStartingFrom = markedWorld.versionStartingFrom,
				thresholdA = new PointRecord
				{
					x = first.x,
					z = first.z
				},
				thresholdB = new PointRecord
				{
					x = second.x,
					z = second.z
				},
				width = halfWidth * 2f
			};
			using (FileStream stream = File.Create(text2 + ".tmp"))
			{
				new DataContractJsonSerializer(typeof(RunwayRecord)).WriteObject((Stream)stream, (object)runwayRecord);
			}
			File.Move(text2 + ".tmp", text2);
			status = $"Preview saved. Width {runwayRecord.width:F1} world units. F5 resurvey, F9 clear.";
			logger.LogInfo("Runway preview saved to " + text2);
		}
		catch (Exception arg)
		{
			status = "Preview drawn. Saving failed, see the BepInEx log.";
			logger.LogWarning($"Could not save runway preview: {arg}");
		}
	}

	private void OnGUI()
	{
		Camera main = Camera.main;
		if (!showOverlay || Event.current.type != EventType.Repaint || main == null || IsTitleScreen())
		{
			return;
		}
		GUI.Box(new Rect(12f, (float)Screen.height - 110f, Mathf.Min(620f, (float)Screen.width - 24f), 46f), status);
		if (pointCount >= 2)
		{
			Vector3 vector = Vector3.up * 0.25f;
			Vector3 vector2 = first + vector;
			Vector3 vector3 = second + vector;
			DrawLine(main, vector2, vector3, Color.yellow);
			if (pointCount >= 3)
			{
				Vector3 vector4 = side * halfWidth;
				DrawLine(main, vector2 - vector4, vector3 - vector4, Color.cyan);
				DrawLine(main, vector2 + vector4, vector3 + vector4, Color.cyan);
				DrawLine(main, vector2 - vector4, vector2 + vector4, Color.cyan);
				DrawLine(main, vector3 - vector4, vector3 + vector4, Color.cyan);
			}
		}
	}

	private bool IsTitleScreen()
	{
		if (game == null)
		{
			game = UnityEngine.Object.FindFirstObjectByType<GameManager>();
		}
		if (!(game == null))
		{
			return game.inMenu;
		}
		return true;
	}

	internal static void DrawLine(Camera camera, Vector3 start, Vector3 end, Color color)
	{
		Vector3 vector = camera.WorldToScreenPoint(start);
		Vector3 vector2 = camera.WorldToScreenPoint(end);
		float num = camera.nearClipPlane + 0.01f;
		if (!(vector.z < num) || !(vector2.z < num))
		{
			if (vector.z < num)
			{
				vector = camera.WorldToScreenPoint(Vector3.Lerp(start, end, (num - vector.z) / (vector2.z - vector.z)));
			}
			else if (vector2.z < num)
			{
				vector2 = camera.WorldToScreenPoint(Vector3.Lerp(end, start, (num - vector2.z) / (vector.z - vector2.z)));
			}
			Vector2 pivotPoint = new Vector2(vector.x, (float)Screen.height - vector.y);
			Vector2 vector3 = new Vector2(vector2.x - vector.x, vector.y - vector2.y);
			Matrix4x4 matrix = GUI.matrix;
			Color color2 = GUI.color;
			GUIUtility.RotateAroundPivot(Mathf.Atan2(vector3.y, vector3.x) * 57.29578f, pivotPoint);
			GUI.color = color;
			GUI.DrawTexture(new Rect(pivotPoint.x, pivotPoint.y - 1.5f, vector3.magnitude, 3f), Texture2D.whiteTexture);
			GUI.color = color2;
			GUI.matrix = matrix;
		}
	}
}
