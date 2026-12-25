using System;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class BushWheelPart : MonoBehaviour
{
	[SerializeField]
	private BuildingPart part;

	[SerializeField]
	private Wheel wheel;

	[SerializeField]
	private WheelVisual visual;

	[SerializeField]
	private Vector3 axle;

	[SerializeField]
	private string id;

	[SerializeField]
	private Transform spin;

	[SerializeField]
	private Transform hub;

	[SerializeField]
	private Transform cap;

	[SerializeField]
	private Transform collar;

	[SerializeField]
	private Transform bump;

	[SerializeField]
	private Transform caster;

	[SerializeField]
	private MeshFilter casing;

	[SerializeField]
	private Mesh smallMesh;

	[SerializeField]
	private Mesh largeMesh;

	[SerializeField]
	private MeshCollider stopCollider;

	[SerializeField]
	private Mesh smallStop;

	[SerializeField]
	private Mesh largeStop;

	[SerializeField]
	private BoxCollider selection;

	[SerializeField]
	private float springPerUnit;

	[SerializeField]
	private float damping;

	[SerializeField]
	private float traction;

	[SerializeField]
	private float rollingFriction;

	[SerializeField]
	private float wheelWeight;

	[SerializeField]
	private float frameWeight;

	[SerializeField]
	private bool shocks;

	[SerializeField]
	private bool large;

	[SerializeField]
	private bool tailwheel;

	[SerializeField]
	private bool steerable;

	[SerializeField]
	private bool upgradedBrakes;

	[SerializeField]
	private BushGearLength strutLength;

	[SerializeField]
	private int customLength;

	[SerializeField]
	private Transform strutFrame;

	private bool inFlight;

	private bool legacyFitted;

	private Quaternion neutralRotation;

	private float steeringAngle;

	private float lastGroundContact;

	private float tireSquash;

	private float targetSquash;

	private static readonly AccessTools.FieldRef<Wheel, Vector3> WheelHome = AccessTools.FieldRefAccess<Wheel, Vector3>("localPosition");

	private static readonly AccessTools.FieldRef<Wheel, float> PreviousContact = AccessTools.FieldRefAccess<Wheel, float>("prevHitDistance");

	internal const int BrakePrice = 20;

	private static readonly int[] ContactSides = new int[2] { -1, 1 };

	internal BuildingPart Part => part;

	internal string PartId => id;

	internal bool Large => large;

	internal bool Steerable => steerable;

	internal bool UpgradedBrakes => upgradedBrakes;

	internal bool IsTailwheel => tailwheel;

	internal BushGearLength StrutLength => strutLength;

	internal bool SupportsLength => strutFrame;

	internal bool LegacyFitted => HasLegacyTire();

	internal float Travel
	{
		get
		{
			if (!tailwheel)
			{
				if (!shocks)
				{
					return 0.28f;
				}
				return 0.32f;
			}
			return 0.1f;
		}
	}

	private float TireRadius
	{
		get
		{
			if (!tailwheel)
			{
				if (!large)
				{
					return 0.32f;
				}
				return 0.48f;
			}
			return 0.145f;
		}
	}

	private float TireWidth
	{
		get
		{
			if (!tailwheel)
			{
				if (!large)
				{
					return 0.109f;
				}
				return 0.218f;
			}
			return 0.065f;
		}
	}

	internal float LengthScale
	{
		get
		{
			if (customLength <= 0)
			{
				if (strutLength != BushGearLength.Short)
				{
					if (strutLength != BushGearLength.Extended)
					{
						return 1f;
					}
					return 1.12f;
				}
				return 0.65f;
			}
			return (float)customLength / 100f;
		}
	}

	internal int LengthPercent => Mathf.RoundToInt(LengthScale * 100f);

	internal Vector3 LengthHandlePosition => part.transform.TransformPoint(new Vector3(axle.x, axle.y * LengthScale - 0.16f, axle.z));

	internal Vector3 LengthTravel => part.transform.TransformVector(Vector3.up * axle.y);

	internal Vector3 SuspensionOffset => Vector3.up * ((visual.lowerSuspension.localPosition.y + Travel / 2f) / LengthScale);

	internal void Configure(BuildingPart buildingPart, Wheel nativeWheel, WheelVisual wheelVisual, Vector3 axlePosition, string partId, Transform axleSpin, MeshFilter tire, Transform wheelHub, Transform hubCap, Transform innerCollar, BoxCollider workshopCollider, Transform bottomOut, Mesh small, Mesh big, MeshCollider stop, Mesh cylinderStop, Mesh balloonStop, Wheel stock, bool shocks, Transform caster)
	{
		part = buildingPart;
		wheel = nativeWheel;
		visual = wheelVisual;
		axle = axlePosition;
		id = partId;
		spin = axleSpin;
		casing = tire;
		hub = wheelHub;
		cap = hubCap;
		collar = innerCollar;
		selection = workshopCollider;
		bump = bottomOut;
		smallMesh = small;
		largeMesh = big;
		stopCollider = stop;
		smallStop = cylinderStop;
		largeStop = balloonStop;
		this.caster = caster;
		tailwheel = caster;
		this.shocks = shocks;
		steerable = tailwheel;
		wheelWeight = stock.weight;
		ref float reference = ref frameWeight;
		float num;
		if (id == null)
		{
			num = 0f;
		}
		else if (tailwheel)
		{
			num = 0.055f;
		}
		else
		{
			num = (shocks ? 0.2f : 0.16f);
		}
		reference = num;
		float num2 = stock.suspensionStrenth / Mathf.Max(stock.suspentionLength, 0.05f);
		springPerUnit = (tailwheel ? num2 : (Mathf.Max(num2, stock.suspensionStrenth * 0.65f / Travel) * (shocks ? 1.18f : 1f)));
		damping = stock.suspensionDamping * (tailwheel ? 1f : (shocks ? 1.55f : 1.25f));
		traction = stock.traction;
		rollingFriction = stock.maxFriction;
	}

	private void Awake()
	{
		neutralRotation = transform.localRotation;
	}

	internal void ConfigureStrut(Transform frame)
	{
		strutFrame = frame;
	}

	internal static string PrefabId(string id, bool tailwheel, bool large, bool steerable, BushGearLength length)
	{
		string text;
		if (tailwheel)
		{
			text = (steerable ? "" : "_Fixed");
		}
		else
		{
			text = (steerable ? "_Steerable" : "");
		}
		string text2 = ((length == BushGearLength.Standard) ? "" : ("_" + length));
		return id + (large ? "_Balloon" : "") + text + text2;
	}

	internal void SetLarge(bool useLarge)
	{
		large = !tailwheel & useLarge;
		ApplyConfiguration();
	}

	internal void SetSteerable(bool enabled)
	{
		if (!string.IsNullOrEmpty(id) && enabled != steerable)
		{
			steerable = enabled;
			ApplyConfiguration();
		}
	}

	internal void SetUpgradedBrakes(bool fitted)
	{
		if (SupportsLength && upgradedBrakes != fitted)
		{
			upgradedBrakes = fitted;
			part.price += (fitted ? 20 : (-20));
			ApplyConfiguration();
		}
	}

	internal void SetLength(BushGearLength length)
	{
		if (SupportsLength && strutLength != length)
		{
			strutLength = length;
			customLength = 0;
			ApplyConfiguration();
		}
	}

	internal void SetLengthPercent(int percent)
	{
		if (SupportsLength && !LegacyFitted && percent != LengthPercent)
		{
			customLength = Mathf.Clamp(percent, 65, 112);
			strutLength = BushGearLength.Standard;
			ApplyConfiguration();
		}
	}

	private void ApplyConfiguration()
	{
		float tireRadius = TireRadius;
		float tireWidth = TireWidth;
		float num = tireRadius * (large ? 0.35f : 0.44f);
		float num2 = ((steerable && !tailwheel) ? 0.05f : 0f);
		float num3 = (tailwheel ? 0f : (tireWidth + 0.045f + num2));
		casing.sharedMesh = (large ? largeMesh : smallMesh);
		casing.transform.SetParent(large ? spin.parent : spin, worldPositionStays: false);
		casing.transform.localRotation = (large ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity);
		SetTireSquash(0f);
		hub.localScale = new Vector3(num * 2.04f, num * 2.04f, tireWidth * 1.61f);
		cap.localPosition = Vector3.forward * tireWidth * 0.83f;
		cap.localScale = new Vector3(num * 1.06f, num * 1.06f, tireWidth * 0.16f);
		collar.localPosition = Vector3.back * (tailwheel ? (tireWidth * 0.83f) : ((tireWidth + 0.035f + num2) / 2f));
		collar.localScale = (tailwheel ? cap.localScale : new Vector3(num, num, tireWidth + 0.1f + num2));
		if ((bool)strutFrame)
		{
			strutFrame.localScale = new Vector3(1f, LengthScale, 1f);
		}
		transform.localPosition = new Vector3(axle.x + num3, axle.y * LengthScale + Travel / 2f, axle.z);
		WheelHome(wheel) = transform.localPosition;
		visual.lowerSuspensionLength = tireRadius;
		visual.upperSuspensionLength = Travel;
		visual.ResetSuspension();
		selection.transform.localPosition = Vector3.down * Travel / 2f;
		selection.size = new Vector3(tireWidth * 1.82f, tireRadius * 1.65f, tireRadius * 1.65f);
		stopCollider.sharedMesh = (large ? largeStop : smallStop);
		bump.localScale = new Vector3(tireRadius * 1.98f, tireRadius * 1.98f, tireWidth * (large ? 1.92f : 1.75f));
		bump.localPosition = Vector3.zero;
		wheel.suspentionLength = tireRadius + Travel;
		wheel.suspensionStrenth = springPerUnit * wheel.suspentionLength;
		wheel.suspensionDamping = damping;
		wheel.weight = frameWeight + wheelWeight * (large ? 1.15f : 0.65f);
		if (!string.IsNullOrEmpty(id))
		{
			part.gameObject.name = PrefabId(id, tailwheel, large, steerable, strutLength) + ((customLength > 0 && customLength != 100) ? ("_Length" + customLength) : "") + (upgradedBrakes ? "_Brakes" : "");
		}
	}

	internal void PrepareForFlight()
	{
		inFlight = true;
		lastGroundContact = float.NegativeInfinity;
		PreviousContact(wheel) = wheel.suspentionLength;
		bump.localPosition = Vector3.zero;
		RefreshLegacy(HasLegacyTire(), force: true);
	}

	internal void ResetForEditor()
	{
		inFlight = false;
		ResetSteering();
		targetSquash = 0f;
		SetTireSquash(0f);
		RefreshLegacy(HasLegacyTire(), force: true);
	}

	private void ResetSteering()
	{
		if (steeringAngle != 0f)
		{
			if (tailwheel)
			{
				caster.localRotation = Quaternion.identity;
			}
			else
			{
				transform.localRotation = neutralRotation;
			}
			steeringAngle = 0f;
		}
	}

	internal void UpdateGroundHandling()
	{
		if (!inFlight || legacyFitted || !wheel.rb)
		{
			return;
		}
		Vector3 normalized = transform.TransformVector(Vector3.up).normalized;
		bool flag = CastContact(transform.position + normalized * wheel.rayUpOffset, -normalized, out var hit, wheel.suspentionLength + wheel.rayUpOffset, wheel.layerMask) && hit.rigidbody != wheel.rb;
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		wheel.suspensionStrenth = springPerUnit * wheel.suspentionLength;
		wheel.suspensionDamping = damping;
		wheel.traction = traction;
		wheel.maxFriction = rollingFriction;
		targetSquash = 0f;
		float num = 0f;
		if (flag && (bool)instance)
		{
			float num2 = Mathf.Clamp(hit.distance - wheel.rayUpOffset, 0f, wheel.suspentionLength);
			float num3 = wheel.suspentionLength - num2;
			float num4 = Mathf.InverseLerp(Travel * 0.58f, Travel, num3);
			wheel.suspensionStrenth *= 1f + (tailwheel ? 0.35f : 0.65f) * num4 * num4;
			num = wheel.suspensionStrenth * instance.GravityMultiplier * num3 / wheel.suspentionLength;
			float num5 = Mathf.Clamp(Vector3.Dot(wheel.rb.GetPointVelocity(transform.position), hit.normal) / Mathf.Max(0.4f, Vector3.Dot(normalized, hit.normal)), tailwheel ? (-3f) : (-7f), 7f);
			PreviousContact(wheel) = num2 - num5 * Time.fixedDeltaTime;
			if (num5 > 0f)
			{
				wheel.suspensionDamping = Mathf.Min(damping, num * 0.88f / num5);
			}
			if (large)
			{
				targetSquash = 0.065f * Mathf.InverseLerp(0.38f, 0.98f, num3 / Travel);
			}
		}
		if (!steerable)
		{
			return;
		}
		InputManager instance2 = Singleton<InputManager>.Instance;
		float num6 = (((bool)instance2 && !instance2.currentInputBlocker) ? Mathf.Clamp(instance2.yawInput, -1f, 1f) : 0f);
		if (tailwheel)
		{
			SteerTailwheel(instance, flag, hit, num, num6);
			return;
		}
		float target = 0f;
		if (flag && (bool)instance)
		{
			float magnitude = Vector3.ProjectOnPlane(wheel.rb.linearVelocity, hit.normal).magnitude;
			float num7 = Mathf.Lerp(1f, 0.17f, Mathf.InverseLerp(7f, 28f, magnitude));
			float num8 = ((Vector3.Dot(transform.position - wheel.rb.worldCenterOfMass, instance.Forward) < -0.025f) ? (-1f) : 1f);
			target = num6 * (large ? 13f : 16f) * num7 * num8;
		}
		float num9 = Mathf.MoveTowards(steeringAngle, target, 150f * Time.fixedDeltaTime);
		if (num9 != steeringAngle)
		{
			steeringAngle = num9;
			Quaternion quaternion = transform.parent.rotation * neutralRotation;
			transform.rotation = Quaternion.AngleAxis(steeringAngle, normalized) * quaternion;
		}
	}

	private void SteerTailwheel(PlaneContainer plane, bool grounded, RaycastHit hit, float support, float yaw)
	{
		float target = steeringAngle;
		if (grounded && (bool)plane)
		{
			lastGroundContact = Time.fixedTime;
			Vector3 normal = hit.normal;
			Vector3 normalized = Vector3.ProjectOnPlane(plane.Forward, normal).normalized;
			Vector3 vector = Vector3.Cross(normal, normalized);
			Vector3 pointVelocity = wheel.rb.GetPointVelocity(transform.position);
			Vector3 vector2 = SurfaceHandling.MovingContact(hit, pointVelocity);
			float num = Vector3.Dot(pointVelocity, normalized);
			float num2 = Mathf.Abs(Vector3.Dot(wheel.rb.linearVelocity, normalized));
			float num3 = ((Vector3.Dot(transform.position - wheel.rb.worldCenterOfMass, normalized) < 0f) ? (-1f) : 1f);
			float num4 = Mathf.Lerp(Mathf.Lerp(85f, 90f, Mathf.InverseLerp(0.05f, 0.45f, num2)), 32f, Mathf.InverseLerp(2f, 7f, num2));
			target = yaw * num3 * num4 * Mathf.Lerp(1f, 0.17f, Mathf.InverseLerp(7f, 28f, num2));
			wheel.traction = 0f;
			wheel.maxFriction = 0f;
			float num5 = Mathf.Max(0f, Vector3.Dot(plane.GetTotalThrust(), normalized));
			float num6 = Mathf.Clamp01(num2 * 1.5f + num5 / Mathf.Max(0.08f, support));
			float num7 = Mathf.Clamp((Mathf.Sin(steeringAngle * (MathF.PI / 180f)) * (1.7f + 0.45f * Mathf.Min(num2, 6f)) * num6 - Vector3.Dot(pointVelocity, vector)) * 1.25f, -0.7f, 0.7f);
			float num8 = Mathf.Clamp(num * 0.05f, -0.14f, 0.14f);
			wheel.rb.AddForceAtPosition((vector * (num7 * vector2.y) - normalized * (num8 * vector2.x)) * support, transform.position);
		}
		else if (Time.fixedTime - lastGroundContact > 0.15f)
		{
			target = 0f;
		}
		steeringAngle = Mathf.MoveTowards(steeringAngle, target, 170f * Time.fixedDeltaTime);
		caster.localRotation = Quaternion.AngleAxis(steeringAngle, Vector3.up);
	}

	internal bool CastContact(Vector3 origin, Vector3 direction, out RaycastHit hit, float range, int layers)
	{
		bool flag = Physics.Raycast(origin, direction, out hit, range, layers);
		if (!large)
		{
			return flag;
		}
		Vector3 vector = transform.right * (TireWidth * 0.64f);
		int[] contactSides = ContactSides;
		foreach (int num in contactSides)
		{
			if (Physics.Raycast(origin + vector * num, direction, out var hitInfo, range - 0.012f, layers) && !(hitInfo.rigidbody == wheel.rb))
			{
				float num2 = hitInfo.distance + 0.012f;
				if (!flag || !(num2 >= hit.distance))
				{
					hitInfo.distance = num2;
					hitInfo.point = origin + direction * num2;
					hit = hitInfo;
					flag = true;
				}
			}
		}
		return flag;
	}

	private void SetTireSquash(float amount)
	{
		tireSquash = amount;
		float tireRadius = TireRadius;
		casing.transform.localScale = new Vector3(tireRadius, tireRadius * (1f - amount), TireWidth * (1f + amount * 0.75f));
		casing.transform.localPosition = Vector3.down * (tireRadius * amount);
	}

	internal void Roll(float forwardSpeed)
	{
		if ((bool)wheel.rb)
		{
			forwardSpeed = Vector3.Dot(wheel.rb.GetPointVelocity(transform.position), tailwheel ? caster.forward : transform.forward);
		}
		float angle = 57.29578f * forwardSpeed * Time.fixedDeltaTime / TireRadius;
		spin.Rotate(Vector3.forward, angle, Space.Self);
	}

	private bool HasLegacyTire()
	{
		if (string.IsNullOrEmpty(id))
		{
			return false;
		}
		foreach (BuildingPart child in part.children)
		{
			if ((bool)child && (child.name.StartsWith("BCOSmallBushTire", StringComparison.Ordinal) || child.name.StartsWith("BCOLargeBushTire", StringComparison.Ordinal)))
			{
				return true;
			}
		}
		return false;
	}

	private void LateUpdate()
	{
		RefreshLegacy(HasLegacyTire(), force: false);
		if (large && !Mathf.Approximately(tireSquash, targetSquash))
		{
			SetTireSquash(Mathf.MoveTowards(tireSquash, targetSquash, 0.4f * Time.deltaTime));
		}
	}

	private void RefreshLegacy(bool fitted, bool force)
	{
		if (force || fitted != legacyFitted)
		{
			legacyFitted = fitted;
			visual.lowerSuspension.gameObject.SetActive(!fitted);
			selection.gameObject.SetActive(!inFlight && !fitted);
			bump.gameObject.SetActive(inFlight && !fitted);
			wheel.enabled = inFlight && !fitted;
			wheel.weight = (fitted ? frameWeight : (frameWeight + wheelWeight * (large ? 1.15f : 0.65f)));
		}
	}
}
