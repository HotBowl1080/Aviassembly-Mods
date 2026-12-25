using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Atmosphere;

internal sealed class AirportLighting
{
	private sealed class Fixture
	{
		internal Transform Owner;

		internal Vector3 Position;

		internal Vector3 Ground;

		internal MeshFilter Glass;

		internal int Pane = -1;

		internal bool Tower;

		internal float Distance;
	}

	private sealed class Pane
	{
		public MeshRenderer Renderer;

		public Material Original;

		public Material NightMaterial;

		public Color Interior;

		private float lastNight = -1f;

		public void SetNight(float night)
		{
			if (((bool)NightMaterial && night == lastNight) || !Renderer || !Renderer.enabled || !Renderer.gameObject.activeInHierarchy)
			{
				return;
			}
			if (!NightMaterial)
			{
				if (Renderer.sharedMaterial != Original || !Original)
				{
					return;
				}
				NightMaterial = new Material(Original)
				{
					name = "Atmosphere hangar glazing"
				};
				Renderer.sharedMaterial = NightMaterial;
			}
			Color color = Original.color;
			Color color2 = Color.Lerp(color, Interior, night);
			color2.a = color.a;
			NightMaterial.color = color2;
			lastNight = night;
		}

		public void Restore()
		{
			if ((bool)NightMaterial)
			{
				if ((bool)Renderer && Renderer.sharedMaterial == NightMaterial)
				{
					Renderer.sharedMaterial = Original;
				}
				UnityEngine.Object.Destroy(NightMaterial);
				NightMaterial = null;
				lastNight = -1f;
			}
		}
	}

	private sealed class Airport
	{
		public readonly List<Fixture> Fixtures = new List<Fixture>();

		public readonly List<Pane> Panes = new List<Pane>();

		public void RestorePanes()
		{
			foreach (Pane pane in Panes)
			{
				pane.Restore();
			}
		}
	}

	private readonly List<Bounds> hangars = new List<Bounds>();

	private readonly List<MeshRenderer> buildingParts = new List<MeshRenderer>();

	private readonly List<Fixture> visible = new List<Fixture>();

	private readonly List<Transform> nodes = new List<Transform>();

	private readonly HashSet<Transform> roots = new HashSet<Transform>();

	private readonly Dictionary<Transform, Airport> byRoot = new Dictionary<Transform, Airport>();

	private readonly List<Transform> expired = new List<Transform>();

	private readonly List<Light> lights = new List<Light>();

	private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();

	private float refresh;

	private Mesh lens;

	private Mesh streetLens;

	private Mesh pool;

	private static readonly Vector3 StreetLensCenter = new Vector3(-0.008f, 0.9495f, 3.438f);

	private static readonly Color Warm = new Color(1f, 0.78f, 0.5f);

	private static readonly Color Beacon = new Color(1f, 0.075f, 0.035f);

	internal void Draw(RunwayGenerator[] strips, Camera camera, Material mat, float night)
	{
		if (!mat || night < 0.005f)
		{
			DisableLights();
			return;
		}
		if (Time.unscaledTime >= refresh)
		{
			refresh = Time.unscaledTime + 2f;
			roots.Clear();
			visible.Clear();
			foreach (RunwayGenerator runwayGenerator in strips)
			{
				if (!runwayGenerator || (runwayGenerator.transform.position - camera.transform.position).sqrMagnitude > 20250000f)
				{
					continue;
				}
				Transform transform = runwayGenerator.transform;
				while ((bool)transform.parent && !transform.parent.GetComponent<Chunk>())
				{
					transform = transform.parent;
				}
				if (!roots.Add(transform))
				{
					continue;
				}
				if (byRoot.TryGetValue(transform, out var value))
				{
					visible.AddRange(value.Fixtures);
					continue;
				}
				value = new Airport();
				transform.GetComponentsInChildren(includeInactive: false, nodes);
				FindHangarPanes(value);
				foreach (Transform node in nodes)
				{
					bool flag = node.name == "AirTrafficControlTower";
					if (!flag && !node.name.StartsWith("StreetLamp", StringComparison.Ordinal))
					{
						continue;
					}
					Vector3 vector;
					if (flag)
					{
						vector = node.position;
						MeshRenderer[] componentsInChildren = node.GetComponentsInChildren<MeshRenderer>();
						for (int j = 0; j < componentsInChildren.Length; j++)
						{
							Bounds bounds = componentsInChildren[j].bounds;
							if (bounds.max.y > vector.y)
							{
								vector = new Vector3(bounds.center.x, bounds.max.y + 0.25f, bounds.center.z);
							}
						}
					}
					else
					{
						if (!node.GetComponent<MeshRenderer>())
						{
							continue;
						}
						vector = node.TransformPoint(StreetLensCenter);
					}
					Fixture fixture = new Fixture
					{
						Owner = node,
						Position = vector,
						Tower = flag,
						Ground = new Vector3(vector.x, node.position.y + 0.15f, vector.z)
					};
					RaycastHit hitInfo;
					if (flag)
					{
						MeshRenderer[] componentsInChildren = node.GetComponentsInChildren<MeshRenderer>();
						foreach (MeshRenderer meshRenderer in componentsInChildren)
						{
							Material[] sharedMaterials = meshRenderer.sharedMaterials;
							for (int k = 0; k < sharedMaterials.Length; k++)
							{
								if ((bool)sharedMaterials[k] && sharedMaterials[k].name == "Black" && meshRenderer.name == "Cylinder")
								{
									fixture.Glass = meshRenderer.GetComponent<MeshFilter>();
									fixture.Pane = k;
								}
							}
						}
					}
					else if (Physics.Raycast(vector - Vector3.up * 1.3f, Vector3.down, out hitInfo, 35f, -1, QueryTriggerInteraction.Ignore))
					{
						fixture.Ground = hitInfo.point + Vector3.up * 0.09f;
					}
					value.Fixtures.Add(fixture);
				}
				byRoot.Add(transform, value);
				visible.AddRange(value.Fixtures);
			}
			expired.Clear();
			foreach (KeyValuePair<Transform, Airport> item in byRoot)
			{
				if (!roots.Contains(item.Key))
				{
					expired.Add(item.Key);
				}
			}
			foreach (Transform item2 in expired)
			{
				byRoot[item2].RestorePanes();
				byRoot.Remove(item2);
			}
		}
		foreach (Airport value3 in byRoot.Values)
		{
			foreach (Pane pane in value3.Panes)
			{
				pane.SetNight(night);
			}
		}
		if (visible.Count == 0)
		{
			foreach (Light light3 in lights)
			{
				if ((bool)light3)
				{
					light3.enabled = false;
				}
			}
			return;
		}
		if (!lens)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			lens = gameObject.GetComponent<MeshFilter>().sharedMesh;
			gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(gameObject);
		}
		foreach (Fixture item3 in visible)
		{
			item3.Distance = (item3.Position - camera.transform.position).sqrMagnitude;
		}
		visible.Sort((Fixture a, Fixture b) => a.Distance.CompareTo(b.Distance));
		if (!pool)
		{
			pool = MakePool();
		}
		if (!streetLens)
		{
			streetLens = MakeStreetLens();
		}
		int num = 0;
		int num2 = (Plugin.LowQuality ? 3 : 8);
		foreach (Fixture item4 in visible)
		{
			if (!item4.Owner || !item4.Owner.gameObject.activeInHierarchy)
			{
				continue;
			}
			float num3 = (item4.Tower ? Mathf.Lerp(0.28f, 1f, Mathf.SmoothStep(0f, 1f, (Mathf.Cos(Time.time * 2.8f) + 1f) * 0.5f)) : 1f);
			Color value2 = (item4.Tower ? Beacon : new Color(1f, 0.87f, 0.65f));
			value2.a = night * num3 * Plugin.Instance.Visuals.Transmission(Vector3.Dot(item4.Position - camera.transform.position, camera.transform.forward));
			tint.SetColor("_Color", value2);
			Matrix4x4 matrix = (item4.Tower ? Matrix4x4.TRS(item4.Position, Quaternion.identity, Vector3.one * Mathf.Clamp(Mathf.Sqrt(item4.Distance) * 0.0015f, 0.65f, 2.4f)) : item4.Owner.localToWorldMatrix);
			Graphics.DrawMesh(item4.Tower ? lens : streetLens, matrix, mat, item4.Owner.gameObject.layer, camera, 0, tint, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
			float num4 = Plugin.Instance.Visuals.Transmission(Vector3.Dot(item4.Position - camera.transform.position, camera.transform.forward));
			if (item4.Tower && (bool)item4.Glass && (bool)item4.Glass.sharedMesh)
			{
				tint.SetColor("_Color", new Color(0.77f, 0.62f, 0.37f, 0.68f * night * num4));
				Graphics.DrawMesh(item4.Glass.sharedMesh, item4.Glass.transform.localToWorldMatrix, mat, item4.Owner.gameObject.layer, camera, item4.Pane, tint, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
			}
			else if (!item4.Tower && item4.Distance < 176400f)
			{
				tint.SetColor("_Color", new Color(0.98f, 0.8f, 0.57f, 0.14f * night * num4));
				Graphics.DrawMesh(pool, Matrix4x4.TRS(item4.Ground, Quaternion.identity, new Vector3(14f, 1f, 14f)), mat, item4.Owner.gameObject.layer, camera, 0, tint, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
			}
			if (num < num2 && !(item4.Distance > 78400f))
			{
				if (num == lights.Count)
				{
					Light light = new GameObject("Atmosphere airport illumination").AddComponent<Light>();
					light.transform.SetParent(Plugin.Instance.transform, worldPositionStays: false);
					light.shadows = LightShadows.None;
					lights.Add(light);
				}
				Light light2 = lights[num++];
				light2.enabled = true;
				light2.type = (item4.Tower ? LightType.Point : LightType.Spot);
				light2.transform.position = (item4.Tower ? (item4.Position - Vector3.up * 3f) : (item4.Position - Vector3.up * 0.3f));
				light2.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
				light2.spotAngle = 110f;
				light2.range = (item4.Tower ? 35 : 45);
				light2.color = (item4.Tower ? new Color(1f, 0.6f, 0.34f) : Warm);
				light2.intensity = (item4.Tower ? 2.5f : 5f) * night * Mathf.Clamp01((280f - Mathf.Sqrt(item4.Distance)) / 55f);
			}
		}
		for (int num5 = num; num5 < lights.Count; num5++)
		{
			lights[num5].enabled = false;
		}
	}

	private void FindHangarPanes(Airport airport)
	{
		hangars.Clear();
		foreach (Transform node in nodes)
		{
			if (!node.name.StartsWith("Hangar", StringComparison.Ordinal))
			{
				continue;
			}
			node.GetComponentsInChildren(includeInactive: false, buildingParts);
			if (buildingParts.Count == 0)
			{
				continue;
			}
			Bounds bounds = buildingParts[0].bounds;
			foreach (MeshRenderer buildingPart in buildingParts)
			{
				bounds.Encapsulate(buildingPart.bounds);
			}
			bounds.Expand(6f);
			hangars.Add(bounds);
		}
		if (hangars.Count == 0)
		{
			return;
		}
		foreach (Transform node2 in nodes)
		{
			MeshRenderer component = node2.GetComponent<MeshRenderer>();
			if (!component)
			{
				continue;
			}
			Material sharedMaterial = component.sharedMaterial;
			if (!sharedMaterial || (sharedMaterial.name != "LighhouseGlass" && sharedMaterial.name != "White 1") || sharedMaterial.shader.name != "Custom/Transparent")
			{
				continue;
			}
			Vector3 lossyScale = node2.lossyScale;
			if (Mathf.Min(Mathf.Abs(lossyScale.x), Mathf.Min(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z))) > 0.2f)
			{
				continue;
			}
			foreach (Bounds hangar in hangars)
			{
				if (hangar.Contains(component.bounds.center))
				{
					float t = 0.5f + 0.5f * Mathf.Sin(node2.localPosition.z * 0.19f);
					Color interior = Color.Lerp(new Color(0.34f, 0.31f, 0.26f), new Color(0.64f, 0.52f, 0.39f), t);
					airport.Panes.Add(new Pane
					{
						Renderer = component,
						Original = sharedMaterial,
						Interior = interior
					});
					break;
				}
			}
		}
	}

	private static Mesh MakeStreetLens()
	{
		List<Vector3> points = new List<Vector3>();
		List<Color32> colors = new List<Color32>();
		List<int> indices = new List<int>();
		Band(0.038f, 0.145f, 0.025f, 0.045f, -0.005f, 252);
		Band(0.066f, 0.175f, 0.043f, 0.056f, 0.006f, 248);
		Band(0.075f, 0.194f, 0.049f, 0.061f, 0.016f, 240);
		Band(0.081f, 0.209f, 0.054f, 0.065f, 0.032f, 223);
		Band(0.083f, 0.216f, 0.055f, 0.067f, 0.05f, 199);
		Band(0.083f, 0.216f, 0.055f, 0.067f, 0.07f, 159);
		for (int i = 1; i < 19; i++)
		{
			indices.Add(0);
			indices.Add(i + 1);
			indices.Add(i);
		}
		Mesh mesh = new Mesh();
		mesh.name = "Streetlamp recessed diffuser";
		mesh.SetVertices(points);
		mesh.SetColors(colors);
		mesh.SetTriangles(indices, 0);
		mesh.UploadMeshData(markNoLongerReadable: true);
		return mesh;
		void Band(float halfWidth, float halfLength, float cornerX, float cornerY, float height, byte level)
		{
			int count = points.Count;
			for (int j = 0; j < 4; j++)
			{
				float num = ((j == 0 || j == 3) ? 1 : (-1));
				float num2 = ((j < 2) ? 1 : (-1));
				for (int k = 0; k < 5; k++)
				{
					float f = ((float)j + (float)k / 4f) * MathF.PI * 0.5f;
					points.Add(StreetLensCenter + new Vector3(num * (halfWidth - cornerX) + Mathf.Cos(f) * cornerX, num2 * (halfLength - cornerY) + Mathf.Sin(f) * cornerY, height));
					colors.Add(new Color32(level, level, level, byte.MaxValue));
				}
			}
			if (count != 0)
			{
				for (int l = 0; l < 20; l++)
				{
					int num3 = count + l;
					int num4 = count + (l + 1) % 20;
					indices.Add(num3 - 20);
					indices.Add(num4);
					indices.Add(num3);
					indices.Add(num3 - 20);
					indices.Add(num4 - 20);
					indices.Add(num4);
				}
			}
		}
	}

	private static Mesh MakePool()
	{
		List<Vector3> list = new List<Vector3>();
		List<Color> list2 = new List<Color>();
		List<int> list3 = new List<int>();
		for (int i = 0; i <= 9; i++)
		{
			float num = (float)i / 9f;
			for (int j = 0; j < 32; j++)
			{
				float f = MathF.PI * 2f * (float)j / 32f;
				list.Add(new Vector3(num * Mathf.Cos(f), 0f, num * Mathf.Sin(f)));
				list2.Add(new Color(1f, 1f, 1f, Mathf.Pow(1f - num, 2f) * (1f + num)));
				if (i != 0)
				{
					int num2 = i * 32 + j;
					int num3 = i * 32 + (j + 1) % 32;
					list3.Add(num2 - 32);
					list3.Add(num3);
					list3.Add(num2);
					list3.Add(num2 - 32);
					list3.Add(num3 - 32);
					list3.Add(num3);
				}
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "Streetlamp ground falloff";
		mesh.SetVertices(list);
		mesh.SetColors(list2);
		mesh.SetTriangles(list3, 0);
		mesh.UploadMeshData(markNoLongerReadable: true);
		return mesh;
	}

	internal void DisableLights()
	{
		foreach (Light light in lights)
		{
			if ((bool)light)
			{
				light.enabled = false;
			}
		}
		foreach (Airport value in byRoot.Values)
		{
			value.RestorePanes();
		}
	}

	internal void Dispose()
	{
		DisableLights();
		UnityEngine.Object.Destroy(pool);
		UnityEngine.Object.Destroy(streetLens);
		foreach (Light light in lights)
		{
			if ((bool)light)
			{
				UnityEngine.Object.Destroy(light.gameObject);
			}
		}
		lights.Clear();
		visible.Clear();
		roots.Clear();
		byRoot.Clear();
	}
}
