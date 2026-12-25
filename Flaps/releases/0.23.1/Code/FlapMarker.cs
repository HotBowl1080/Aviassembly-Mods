using System;
using UnityEngine;

public class FlapMarker : MonoBehaviour
{
	private MeshFilter filter;

	private Mesh original;

	private Mesh deployed;

	private Wing wing;

	private PlaneContainer owner;

	private BigWingGeometry geometry;

	private StraightWingGeometry straight;

	private WingUpgrades upgrades;

	private float angle;

	private float spoilerFraction;

	internal NativeSurfaceFlaps NativeSurface { get; private set; }

	internal float SpoilerFraction => spoilerFraction;

	public bool IsReady => enabled && (bool)upgrades && upgrades.Options != WingUpgradeOptions.None && (geometry != null || straight != null || NativeSurface != null);

	internal bool HasFlaps => (bool)upgrades && upgrades.HasFlaps;

	internal bool HasSpoilers => (bool)upgrades && upgrades.HasSpoilers;

	internal bool IsStraight => straight != null;

	internal float CurrentAngle => angle;

	internal float FlapAreaFraction => (straight == null) ? 0f : straight.FlapAreaFraction;

	internal bool CanOperate(PlaneContainer plane)
	{
		return IsReady && (bool)plane && plane.FlightModeInitialized && owner == plane && isActiveAndEnabled && (bool)wing && wing.isActiveAndEnabled && (bool)wing.rb;
	}

	private void Start()
	{
		upgrades = GetComponent<WingUpgrades>();
		if (!upgrades || upgrades.Options == WingUpgradeOptions.None)
		{
			enabled = false;
			return;
		}
		InitializeGeometry();
		SynchronizeOwnership();
	}

	internal bool InitializeGeometry()
	{
		if (geometry != null || straight != null || NativeSurface != null)
		{
			return true;
		}
		try
		{
			wing = GetComponent<Wing>();
			upgrades = GetComponent<WingUpgrades>();
			if (!FlapsPlugin.Supports(wing))
			{
				return false;
			}
			owner = GetComponentInParent<PlaneContainer>();
			byte b = WingFlapIds.Of(wing.name);
			if (b != 1 && b != 2)
			{
				NativeSurface = new NativeSurfaceFlaps(wing, wing.GetComponentInChildren<WingVisual>(includeInactive: true));
				return true;
			}
			filter = GetComponent<MeshFilter>();
			if (!filter || !filter.sharedMesh)
			{
				return false;
			}
			original = (((bool)upgrades && (bool)upgrades.StockMesh) ? upgrades.StockMesh : filter.sharedMesh);
			if (!original.isReadable || original.subMeshCount != 2)
			{
				return false;
			}
			if (b == 2)
			{
				StraightWingGeometry straightWingGeometry = new StraightWingGeometry(original.vertices, original.normals, original.uv, original.GetTriangles(0), original.GetTriangles(1));
				straightWingGeometry.Pose(0f, Vector3.down);
				Vector2[] array = new Vector2[straightWingGeometry.vertices.Count];
				for (int i = 0; i < array.Length; i++)
				{
					array[i] = straightWingGeometry.vertices[i].uv;
				}
				deployed = new Mesh();
				deployed.name = "Straight Wing hinged flap";
				deployed.MarkDynamic();
				deployed.vertices = straightWingGeometry.positions;
				deployed.normals = straightWingGeometry.normals;
				deployed.uv = array;
				deployed.subMeshCount = 2;
				for (int j = 0; j < 2; j++)
				{
					deployed.SetTriangles(straightWingGeometry.triangles[j].ToArray(), j, calculateBounds: false);
				}
				Bounds bounds = original.bounds;
				bounds.Expand(0.9f);
				deployed.bounds = bounds;
				straight = straightWingGeometry;
				filter.sharedMesh = deployed;
				return true;
			}
			BigWingGeometry bigWingGeometry = new BigWingGeometry(original.vertices, original.normals, original.uv, original.GetTriangles(0), original.GetTriangles(1));
			bigWingGeometry.Pose(0f, Vector3.down, 0f);
			Vector2[] array2 = new Vector2[bigWingGeometry.vertices.Count];
			for (int k = 0; k < array2.Length; k++)
			{
				array2[k] = bigWingGeometry.vertices[k].uv;
			}
			deployed = new Mesh();
			deployed.name = "Big Wing deployed";
			deployed.MarkDynamic();
			deployed.vertices = bigWingGeometry.positions;
			deployed.normals = bigWingGeometry.normals;
			deployed.uv = array2;
			deployed.subMeshCount = 2;
			for (int l = 0; l < 2; l++)
			{
				deployed.SetTriangles(bigWingGeometry.triangles[l].ToArray(), l, calculateBounds: false);
			}
			Bounds bounds2 = original.bounds;
			bounds2.Expand(0.9f);
			deployed.bounds = bounds2;
			geometry = bigWingGeometry;
			filter.sharedMesh = deployed;
			return true;
		}
		catch (Exception ex)
		{
			FlapsPlugin.LogDetail("Flap geometry setup failed: " + ex);
		}
		return false;
	}

	internal void SynchronizeOwnership()
	{
		upgrades = GetComponent<WingUpgrades>();
		if (!HasFlaps)
		{
			angle = 0f;
		}
		if (!HasSpoilers)
		{
			spoilerFraction = 0f;
		}
		if (!(enabled = (bool)upgrades && upgrades.Options != WingUpgradeOptions.None))
		{
			FlapsPlugin.fittedWings.Remove(this);
			NativeSurface?.Restore();
			if ((bool)filter && (bool)original)
			{
				filter.sharedMesh = original;
			}
			return;
		}
		if (!FlapsPlugin.fittedWings.Contains(this))
		{
			FlapsPlugin.fittedWings.Add(this);
		}
		if (!IsReady)
		{
			return;
		}
		if (NativeSurface != null)
		{
			NativeSurface.Apply(angle, owner);
			return;
		}
		Vector3 down = (((bool)owner && owner.FlightModeInitialized && (bool)wing.rb) ? transform.InverseTransformVector(-wing.rb.transform.up).normalized : Vector3.down);
		if (IsStraight)
		{
			straight.Pose(angle, down);
			deployed.vertices = straight.positions;
			deployed.normals = straight.normals;
		}
		else
		{
			geometry.Pose(angle, down, spoilerFraction);
			deployed.vertices = geometry.positions;
			deployed.normals = geometry.normals;
		}
		filter.sharedMesh = deployed;
	}

	private void LateUpdate()
	{
		Advance(Time.deltaTime);
	}

	internal void Advance(float deltaTime)
	{
		if (!IsReady || !wing)
		{
			return;
		}
		PlaneContainer componentInParent = GetComponentInParent<PlaneContainer>();
		bool flag = componentInParent != owner;
		if (flag)
		{
			owner = componentInParent;
		}
		bool flag2 = CanOperate(FlapsPlugin.activePlane);
		float num = ((flag2 && HasFlaps) ? Mathf.MoveTowards(flag ? 0f : angle, BigWingPreset.Angle(FlapsPlugin.stage), 45f * deltaTime) : 0f);
		float num2 = ((flag2 && HasSpoilers) ? Mathf.MoveTowards(spoilerFraction, FlapsPlugin.spoilersRequested ? 1f : 0f, 3f * deltaTime) : 0f);
		if (NativeSurface != null)
		{
			angle = num;
			NativeSurface.Apply(angle, owner);
		}
		else if (flag || num != angle || num2 != spoilerFraction)
		{
			angle = num;
			spoilerFraction = num2;
			Vector3 down = (flag2 ? transform.InverseTransformVector(-wing.rb.transform.up).normalized : Vector3.down);
			if (IsStraight)
			{
				straight.Pose(angle, down);
				deployed.vertices = straight.positions;
				deployed.normals = straight.normals;
			}
			else
			{
				geometry.Pose(angle, down, spoilerFraction);
				deployed.vertices = geometry.positions;
				deployed.normals = geometry.normals;
			}
			if (filter.sharedMesh != deployed)
			{
				filter.sharedMesh = deployed;
			}
		}
	}

	private void OnDisable()
	{
		NativeSurface?.Restore();
	}

	private void OnDestroy()
	{
		FlapsPlugin.fittedWings.Remove(this);
		NativeSurface?.Restore();
		if ((bool)filter && (bool)deployed && filter.sharedMesh == deployed)
		{
			filter.sharedMesh = original;
		}
		if ((bool)deployed)
		{
			UnityEngine.Object.Destroy(deployed);
		}
	}
}
