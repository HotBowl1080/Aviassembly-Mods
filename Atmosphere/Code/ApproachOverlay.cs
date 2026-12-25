using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class ApproachOverlay : MaskableGraphic
{
	private const float PreviewRange = 1560f;

	private const float FogRange = 2400f;

	private const float ClearRange = 3300f;

	private readonly AircraftGateMask aircraftMask = new AircraftGateMask();

	private Transform aircraft;

	private Camera view;

	private List<ArrivalGate> path;

	private int current;

	private float opacity;

	private float density;

	private float availability;

	private float activeRange;

	private bool previewVisible;

	private bool entryOnly;

	private float nextSight;

	private float lastTestedRange;

	private int sightRevision = -1;

	private readonly Vector3[] corners = new Vector3[8];

	public override Texture mainTexture
	{
		get
		{
			if (!aircraftMask.Texture)
			{
				return base.mainTexture;
			}
			return aircraftMask.Texture;
		}
	}

	internal bool ActiveVisible { get; private set; }

	internal static float IfrAmount(float fog)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.3f, fog));
	}

	internal static float Availability(float fog, bool clearWeather, bool instruments)
	{
		if (!instruments)
		{
			if (!clearWeather)
			{
				return IfrAmount(fog);
			}
			return 1f;
		}
		return 0f;
	}

	internal static float SightRange(float fog, bool clearWeather, bool active, float speed)
	{
		if (!active)
		{
			return 1560f;
		}
		return Mathf.Max(clearWeather ? Mathf.Lerp(3300f, 2400f, IfrAmount(fog)) : 2400f, Mathf.Clamp(speed * 20f, 0f, 6000f));
	}

	internal static float GateVisibility(float distance, float fog, float availability, float range)
	{
		float value = distance * Mathf.Clamp01(fog);
		float num = Mathf.Lerp(1f, 0.67f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 460f, value)));
		float num2 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(range * 0.83f, range, distance));
		return availability * num * num2;
	}

	internal void Set(Camera cam, Transform player, List<ArrivalGate> route, int index, float fade, float fog, float amount, bool clearWeather, bool showEntryOnly, float speed)
	{
		aircraft = player;
		activeRange = SightRange(fog, clearWeather, active: true, speed);
		int num;
		if ((bool)cam && (bool)player && route != null && index >= 0 && index < route.Count && fade > 0.001f)
		{
			num = ((amount > 0f) ? 1 : 0);
			if (num != 0 && (view != cam || path != route || index != current || entryOnly != showEntryOnly || Mathf.Abs(activeRange - lastTestedRange) > 10f || sightRevision != NavigationSurface.CoverageRevision || Time.unscaledTime >= nextSight))
			{
				Vector3 position = cam.transform.position;
				ActiveVisible = BoxVisible(position, route[index], activeRange);
				previewVisible = ActiveVisible && !showEntryOnly && index + 1 < route.Count && BoxVisible(position, route[index + 1], 1560f);
				lastTestedRange = activeRange;
				nextSight = Time.unscaledTime + 0.15f;
				sightRevision = NavigationSurface.CoverageRevision;
			}
		}
		else
		{
			num = 0;
		}
		if (num == 0)
		{
			ActiveVisible = (previewVisible = false);
			nextSight = 0f;
		}
		view = cam;
		path = route;
		current = index;
		opacity = fade;
		density = fog;
		availability = amount;
		entryOnly = showEntryOnly;
		bool flag = num != 0 && (ActiveVisible || previewVisible);
		if (enabled != flag)
		{
			enabled = flag;
		}
		if (flag)
		{
			SetVerticesDirty();
		}
	}

	private static bool BoxVisible(Vector3 eye, ArrivalGate gate, float range)
	{
		if ((gate.Point - eye).sqrMagnitude >= range * range || !NavigationSurface.ClearSight(eye, gate.Point))
		{
			return false;
		}
		Vector3 vector = Vector3.Cross(Vector3.up, gate.Normal) * gate.Width * 0.5f;
		Vector3 vector2 = gate.Point - Vector3.up * gate.Height * 0.5f;
		Vector3 vector3 = gate.Normal * Mathf.Clamp(gate.Height * 0.18f, 2f, 8f);
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j++)
			{
				if (!NavigationSurface.ClearSight(eye, vector2 + vector * j + vector3 * i))
				{
					return false;
				}
			}
		}
		return true;
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		if (!view)
		{
			return;
		}
		if (previewVisible && current + 1 < path.Count)
		{
			Box(mesh, path[current + 1], active: false);
		}
		if (ActiveVisible)
		{
			Box(mesh, path[current], active: true);
		}
		if (mesh.currentVertCount == 0)
		{
			return;
		}
		RenderTexture texture = aircraftMask.Texture;
		if (!aircraftMask.Draw(view, aircraft))
		{
			mesh.Clear();
			return;
		}
		if (texture != aircraftMask.Texture)
		{
			canvasRenderer.SetTexture(aircraftMask.Texture);
		}
		Rect pixelRect = view.pixelRect;
		UIVertex vertex = UIVertex.simpleVert;
		Camera cam = ((canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera);
		for (int i = 0; i < mesh.currentVertCount; i++)
		{
			mesh.PopulateUIVertex(ref vertex, i);
			Vector2 vector = RectTransformUtility.WorldToScreenPoint(cam, rectTransform.TransformPoint(vertex.position));
			vertex.uv0 = new Vector2((vector.x - pixelRect.x) / pixelRect.width, (vector.y - pixelRect.y) / pixelRect.height);
			mesh.SetUIVertex(vertex, i);
		}
	}

	protected override void OnDestroy()
	{
		aircraftMask.Dispose();
		base.OnDestroy();
	}

	private void Box(VertexHelper mesh, ArrivalGate g, bool active)
	{
		float num = Vector3.Distance(view.transform.position, g.Point);
		float num2 = (active ? activeRange : 1560f);
		if (num >= num2)
		{
			return;
		}
		float num3 = opacity * GateVisibility(num, density, availability, num2);
		Vector3 vector = Vector3.Cross(Vector3.up, g.Normal) * g.Width * 0.5f;
		Vector3 vector2 = Vector3.up * g.Height * 0.5f;
		if (!active)
		{
			corners[0] = g.Point - vector - vector2;
			corners[1] = g.Point + vector - vector2;
			corners[2] = g.Point + vector + vector2;
			corners[3] = g.Point - vector + vector2;
			Color tint = new Color(0.72f, 0.85f, 0.91f, 0.28f * num3);
			for (int i = 0; i < 4; i++)
			{
				Vector3 a = corners[i];
				Vector3 b = corners[(i + 1) % 4];
				Line(mesh, a, Vector3.Lerp(a, b, 0.22f), 1.4f, tint);
				Line(mesh, Vector3.Lerp(a, b, 0.78f), b, 1.4f, tint);
			}
			return;
		}
		Vector3 vector3 = g.Normal * Mathf.Clamp(g.Height * 0.18f, 2f, 8f);
		for (int j = 0; j < 2; j++)
		{
			Vector3 vector4 = g.Point + ((j == 0) ? (-vector3) : vector3);
			corners[4 * j] = vector4 - vector - vector2;
			corners[4 * j + 1] = vector4 + vector - vector2;
			corners[4 * j + 2] = vector4 + vector + vector2;
			corners[4 * j + 3] = vector4 - vector + vector2;
		}
		Color color = new Color(0.25f, 0.91f, 1f, 0.93f * num3);
		Color tint2 = new Color(0.08f, 0.16f, 0.2f, 0.67f * num3);
		for (int k = 0; k < 4; k++)
		{
			int num4 = (k + 1) % 4;
			Line(mesh, corners[k], corners[num4], 4.8f, tint2);
			Line(mesh, corners[k], corners[num4], 2.75f, color);
			Color tint3 = color;
			tint3.a *= 0.65f;
			Line(mesh, corners[k + 4], corners[num4 + 4], 1.3f, tint3);
			Line(mesh, corners[k], corners[k + 4], 1.3f, tint3);
		}
	}

	private void Line(VertexHelper mesh, Vector3 a, Vector3 b, float width, Color tint)
	{
		Vector3 position = view.transform.position;
		Vector3 forward = view.transform.forward;
		float num = Mathf.Max(0.25f, view.nearClipPlane);
		float num2 = Vector3.Dot(a - position, forward) - num;
		float num3 = Vector3.Dot(b - position, forward) - num;
		if (!(num2 < 0f) || !(num3 < 0f))
		{
			if (num2 < 0f)
			{
				a = Vector3.LerpUnclamped(a, b, num2 / (num2 - num3));
			}
			else if (num3 < 0f)
			{
				b = Vector3.LerpUnclamped(b, a, num3 / (num3 - num2));
			}
			RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, view.WorldToScreenPoint(a), null, out var localPoint);
			RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, view.WorldToScreenPoint(b), null, out var localPoint2);
			WeatherSymbol.Stroke(mesh, localPoint, localPoint2, width, tint);
		}
	}
}
