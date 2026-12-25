using System;
using System.Collections.Generic;
using System.Diagnostics;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

internal sealed class ArrivalGuidance : IDisposable
{
	private readonly ApproachLights lights;

	private readonly ApproachPlannerV2 plannerV2 = new ApproachPlannerV2();

	private ApproachPlannerV2.Request climbV2;

	private int worldRevision = -1;

	private int coveredRevision = -1;

	private bool terrainIncomplete;

	private bool v2Climb;

	private bool v2NoClimb;

	private bool rejoining;

	private bool finalCaptured;

	private bool lastPlannerWasV2;

	private PlaneContainer aircraftOwner;

	private Button goAroundCue;

	private TMP_Text glideLabel;

	private TMP_Text runwayData;

	private readonly List<Rect> occupiedCueSpace = new List<Rect>(18);

	private float nextCuePosition;

	private Vector2 previousCueSize;

	private Vector2 previousViewport;

	private bool previousOpen;

	private bool previousConfirmation;

	private float outsideSince = -1f;

	private const float V2Slice = 0.00055f;

	private readonly List<Airport> airports = new List<Airport>();

	private readonly Dictionary<Airport, string> region = new Dictionary<Airport, string>();

	private readonly List<string> islands = new List<string>();

	private string island;

	private float airportScroll;

	private readonly List<GameObject> rows = new List<GameObject>();

	private IReadOnlyList<ArrivalEnd> catalogue;

	private List<ArrivalGate> arrival;

	private IEnumerator<List<ArrivalGate>> search;

	private ArrivalPlanning armedPlan;

	private ArrivalPlanning selectedPlan;

	private float nextIntercept;

	private List<ArrivalGate> returnArrival;

	private bool wrongWay;

	private bool terrainBlocked;

	private float nextTerrainCheck;

	private IEnumerator<MissionApproach.Entry> missionSearch;

	private Quest mission;

	private Airport missionAirport;

	private bool missionOwnsRoute;

	private bool missionHandled;

	private float missionPoll;

	private float retryMission;

	private ArrivalEnd searchingEnd;

	private int returnRetries;

	private bool manage;

	private int returnCount;

	private int page;

	private LandingEntry? activeEntry;

	private Airport airport;

	private ArrivalEnd selected;

	private string routeNotice = "";

	private string touchdownIssue = "";

	private readonly Dictionary<ArrivalEnd, RunwayTerrain> runwayTerrain = new Dictionary<ArrivalEnd, RunwayTerrain>();

	private HudWarningBadge notice;

	private Vector3 previous;

	private Vector3 previousArmed;

	private bool trackingArmed;

	private bool tracking;

	private bool open;

	private bool advanced;

	private bool approachOptions;

	private bool missed;

	private bool browsed;

	private Vector3 routeOrigin;

	private float nextReadout;

	private TMP_Text pathText;

	private static readonly Color CueColor = new Color(0.65f, 0.94f, 1f);

	private TMP_Text cueDetail;

	private float nextRefresh;

	private float landingSince = -1f;

	private float completedAt;

	private string message = "";

	private RectTransform root;

	private RectTransform anchor;

	private RectTransform panel;

	private RectTransform cue;

	private RectTransform confirmation;

	private TMP_Text title;

	private TMP_Text cueText;

	private TMP_Text status;

	private TMP_Text confirmationTitle;

	private TMP_Text confirmationDetail;

	private TMP_Text landingLabel;

	private TMP_Text armedNote;

	private float confirmationUntil;

	private ApproachOverlay overlay;

	private ApproachCaret caret;

	private GateHeadingTape bearingTape;

	private ApproachDeviation deviation;

	private Canvas canvas;

	private TMP_FontAsset font;

	private readonly Queue<ArrivalEnd> alternateEnds = new Queue<ArrivalEnd>();

	private ArrivalPlanning alternatePlan;

	private ArrivalEnd alternateFrom;

	private bool alternateTerrainUnavailable;

	private string alternateNotice = "";

	private static bool UsingV2
	{
		get
		{
			Plugin instance = Plugin.Instance;
			if ((object)instance == null)
			{
				return false;
			}
			return instance.UseApproachV2?.Value == true;
		}
	}

	private bool V2Runway
	{
		get
		{
			if (UsingV2)
			{
				return Active?.IsRunway ?? false;
			}
			return false;
		}
	}

	internal ArrivalEnd Active { get; private set; }

	internal bool HasFlightApproach
	{
		get
		{
			if (Active == null)
			{
				return armedPlan != null;
			}
			return true;
		}
	}

	internal bool LandingMenuOpen => open;

	internal List<ArrivalGate> Route { get; private set; }

	internal int Current { get; private set; }

	private ArrivalEnd armed => armedPlan?.End;

	internal string ActivePlanner { get; private set; }

	internal ArrivalPlanning DiagnosticPlan
	{
		get
		{
			if (Active != null)
			{
				return null;
			}
			return armedPlan ?? selectedPlan;
		}
	}

	internal string AlternateDiagnostic => alternateNotice;

	internal string TerrainDiagnostic
	{
		get
		{
			if (!terrainIncomplete)
			{
				if (!terrainBlocked)
				{
					return "";
				}
				return "Active leg obstructed";
			}
			return "Active leg unverified";
		}
	}

	private string TerrainWarning
	{
		get
		{
			if (!terrainIncomplete)
			{
				return "Terrain ahead";
			}
			return "Terrain unverified";
		}
	}

	private List<ArrivalGate> CurrentApproachPath
	{
		get
		{
			if (Active == null)
			{
				return armedPlan?.Join.Path;
			}
			return arrival;
		}
	}

	private int CurrentApproachGate
	{
		get
		{
			if (Active != null)
			{
				if (Route != arrival)
				{
					return 0;
				}
				return Current;
			}
			return armedPlan?.Join.Gate ?? 0;
		}
	}

	internal ArrivalGuidance(ApproachLights lighting)
	{
		lights = lighting;
	}

	internal void Tick(Plugin plugin, Camera camera)
	{
		if (!Plugin.InFlight)
		{
			Reset();
			return;
		}
		PlaneContainer instance = Singleton<PlaneContainer>.Instance;
		if (!instance)
		{
			if ((bool)aircraftOwner)
			{
				Reset();
			}
			return;
		}
		if (aircraftOwner != instance && (object)aircraftOwner != null)
		{
			Reset();
		}
		aircraftOwner = instance;
		IReadOnlyList<ArrivalEnd> runways = ApproachZones.Runways;
		if (runways != catalogue)
		{
			ResetMission();
			Clear();
			island = null;
			airport = null;
			selected = null;
			page = 0;
			browsed = false;
			airportScroll = 0f;
			runwayTerrain.Clear();
			catalogue = runways;
			nextRefresh = 0f;
		}
		if (UsingV2 || lastPlannerWasV2)
		{
			int revision = NavigationSurface.Revision;
			if (revision != worldRevision || UsingV2 != lastPlannerWasV2)
			{
				if (worldRevision != -1 || Active != null || (armed != null && lastPlannerWasV2))
				{
					ResetMission();
					Clear();
					if (open)
					{
						Render();
					}
				}
				worldRevision = revision;
				lastPlannerWasV2 = UsingV2;
			}
		}
		Vector3 position = instance.transform.position;
		bool flag = instance.IsGrounded();
		Vector3 vector = GroundVelocity(instance);
		if (Active != null)
		{
			if (!v2Climb && !v2NoClimb && climbV2 == null && LandingIntercept.Leaving(Active.Threshold, position))
			{
				LeaveApproach(flag);
			}
			else if (Route != null)
			{
				int current = Current;
				Advance(position, flag, vector);
				ArrivalEnd active = Active;
				if (active != null && active.IsRunway && Route == arrival && Current != current)
				{
					routeNotice = ArrivalRouteInfo.Notice(Route, Mathf.Max(0, Current - 1));
				}
			}
		}
		if (climbV2 != null)
		{
			ContinueSearch(position);
		}
		float magnitude = Vector3.ProjectOnPlane(vector, Vector3.up).magnitude;
		if (selectedPlan != null)
		{
			bool changed = selectedPlan.Step(plannerV2, UsingV2, magnitude, canCapture: false, position);
			selectedPlan.UpdatePreview(position, vector, flag, changed);
		}
		bool canCapture = armed != null && LandingIntercept.CanStart(armed.Threshold, position, vector, flag, manual: true);
		if (armedPlan != null)
		{
			bool flag2 = armedPlan.Step(plannerV2, UsingV2, magnitude, canCapture, position);
			armedPlan.UpdatePreview(position, vector, flag, flag2);
			if (flag2)
			{
				nextIntercept = 0f;
				if (open && manage)
				{
					Render();
				}
			}
		}
		Canvas canvas = plugin.Hud.Canvas;
		if (!canvas || !camera)
		{
			return;
		}
		if (!root || this.canvas != canvas)
		{
			RemoveView();
			Create(canvas, plugin.Hud.Font);
		}
		StepApproachChange(position, vector, flag);
		canCapture = armed != null && LandingIntercept.CanStart(armed.Threshold, position, vector, flag, manual: true);
		bool flag3 = Plugin.WeatherMenuContextAllowed && !plugin.Menu.IsOpen && (!plugin.TestView.Active || (UsingV2 && plugin.TestView.PlayerActive));
		if (root.gameObject.activeSelf != flag3)
		{
			root.gameObject.SetActive(flag3);
		}
		if (!flag3)
		{
			trackingArmed = false;
			if (open)
			{
				Toggle();
			}
			return;
		}
		bool flag4 = !open && Time.unscaledTime < confirmationUntil;
		if (confirmation.gameObject.activeSelf != flag4)
		{
			confirmation.gameObject.SetActive(flag4);
		}
		if (Time.unscaledTime >= nextRefresh)
		{
			nextRefresh = Time.unscaledTime + 1f;
			if (open)
			{
				Refresh();
			}
			Position();
		}
		if (open)
		{
			Keyboard current2 = Keyboard.current;
			if (current2 != null && current2.escapeKey.wasPressedThisFrame)
			{
				Toggle();
			}
		}
		if (search != null && climbV2 == null)
		{
			ContinueSearch(position);
		}
		if (armedPlan != null)
		{
			UpdateArmed(position, vector, flag, canCapture);
		}
		UpdateMission(plugin, position, vector, flag);
		int index = Current;
		float fade = 1f;
		if (Route != null && Current == Route.Count)
		{
			index = Current - 1;
			fade = 1f - Mathf.Clamp01((Time.unscaledTime - completedAt) / 1.2f);
		}
		float lowVisibility = plugin.Visuals.LowVisibility;
		bool value = plugin.InstrumentApproaches.Value;
		bool value2 = plugin.ClearWeatherBoxes.Value;
		float num = ApproachOverlay.Availability(lowVisibility, value2, value);
		bool flag5 = terrainBlocked || wrongWay || missed;
		int num2;
		object obj;
		if (!flag && !plugin.TestView.Active && !v2NoClimb && climbV2 == null)
		{
			num2 = ((!flag5) ? 1 : 0);
			if (num2 != 0)
			{
				obj = Route;
				goto IL_056d;
			}
		}
		else
		{
			num2 = 0;
		}
		obj = null;
		goto IL_056d;
		IL_056d:
		List<ArrivalGate> route = (List<ArrivalGate>)obj;
		ArrivalJoin arrivalJoin = armedPlan?.Join ?? default(ArrivalJoin);
		bool flag6 = num2 != 0 && num > 0f && Active == null && arrivalJoin.Path != null;
		if (flag6)
		{
			route = arrivalJoin.Path;
			index = arrivalJoin.Gate;
			fade = 0.68f;
		}
		overlay.Set(camera, instance.transform, route, index, fade, lowVisibility, num, value2, flag6, magnitude);
		string text = Active?.Runway ?? ((armedPlan == null) ? "Landing" : armed.Runway);
		if (landingLabel.text != text)
		{
			landingLabel.text = text;
		}
		PresentNotice(position, vector, flag);
		if (open)
		{
			string text2 = ((Active == null || Route == null) ? "" : ((manage ? "" : (Active.Name + "  /  ")) + ((Current != Route.Count) ? GateLabel() : (Active.IsRunway ? "Land" : "Visual handoff"))));
			if (manage && alternateNotice != "")
			{
				text2 = alternateNotice;
			}
			else if (manage && armedPlan?.Join.Path != null)
			{
				text2 = ArrivalRouteInfo.EntryReadout(armedPlan.Join, position);
			}
			if (status.text != text2)
			{
				status.text = text2;
			}
			if ((bool)armedNote && armedPlan != null)
			{
				string text3 = ArmedNote();
				if (armedNote.text != text3)
				{
					armedNote.text = text3;
				}
			}
		}
		UpdateCue(instance, position, vector, flag);
		if (cue.gameObject.activeSelf)
		{
			PositionCue();
		}
	}

	private void PresentNotice(Vector3 position, Vector3 velocity, bool grounded)
	{
		if (grounded)
		{
			notice.Set(WarningGlyph.Paused, touchdownIssue, "Check the runway before trying the approach again.", urgent: true);
			return;
		}
		if (terrainBlocked)
		{
			notice.Set(WarningGlyph.Terrain, TerrainWarning, terrainIncomplete ? "The terrain along this leg is still unverified." : "Terrain intersects the path to the checkpoint.", urgent: true);
			return;
		}
		if (missed || wrongWay)
		{
			notice.Set(WarningGlyph.Paused, wrongWay ? "Wrong way" : "Checkpoint missed", "Return to the entry side of the same checkpoint, then fly through it inbound.", urgent: false);
			return;
		}
		if (v2NoClimb)
		{
			notice.Set(WarningGlyph.Paused, "Climb guidance unavailable", "Rearm the approach in Landing or select another runway.", urgent: true);
			return;
		}
		ArrivalEnd active = Active;
		if (active != null && active.IsRunway && Route != null && Current == Route.Count && !v2Climb && PastRunway(position, out var problem))
		{
			notice.Set(WarningGlyph.Paused, problem, "Use Go around to plan another approach.", urgent: true);
			return;
		}
		if (Active != null && V2Runway && Route != null && !v2Climb && Current >= Route.Count - 1 && RunwayGlide.ShortLandingRisk(Active, Route[Route.Count - 1], position, velocity, out var targetRate))
		{
			float heightUnitsPerWorldUnit = NativeHudLayout.HeightUnitsPerWorldUnit;
			notice.Set(WarningGlyph.Route, (targetRate > 0f) ? "Climb gently" : "Ease descent", FlightTelemetry.Finite(heightUnitsPerWorldUnit) ? ("Suggested vertical speed " + (targetRate * heightUnitsPerWorldUnit).ToString("+0.0;-0.0;0.0") + " u/s.") : "Adjust to the published glide path.", urgent: true);
			return;
		}
		if (armedPlan != null && !armedPlan.ShowAirportBearing && armedPlan.Join.Path == null && !armedPlan.DepartureJoinAltitude.HasValue)
		{
			notice.Set(WarningGlyph.Route, armedPlan.JoinStatus, "Open Landing to review the selected approach.", urgent: false);
			return;
		}
		string detail;
		if (routeNotice == "Tight turn")
		{
			detail = "Allow room to turn between the next gates.";
		}
		else
		{
			detail = ((routeNotice == "Short final") ? "The last checkpoint is close to the runway." : "The approach requires a steeper descent.");
		}
		notice.Set(WarningGlyph.Route, (Active != null) ? routeNotice : null, detail, urgent: false);
	}

	private bool PastRunway(Vector3 position, out string problem)
	{
		Vector3 lhs = position - Active.Threshold;
		float num = Vector3.Dot(lhs, Active.Forward);
		object obj;
		if (num > Active.Size.y + 15f)
		{
			obj = "Runway passed";
		}
		else
		{
			obj = ((num >= 0f && Mathf.Abs(Vector3.Dot(lhs, Active.Right)) > Active.Size.x * 0.5f + 5f) ? "Alongside runway" : null);
		}
		problem = (string)obj;
		return problem != null;
	}

	private void UpdateArmed(Vector3 position, Vector3 velocity, bool grounded, bool canCapture)
	{
		Vector3 vector = previousArmed;
		bool flag = trackingArmed && !grounded && (position - vector).sqrMagnitude < 1440000f;
		previousArmed = position;
		trackingArmed = !grounded;
		List<ArrivalGate> path = armedPlan.Join.Path;
		flag = flag && path != null && path[0].Crossed(vector, position);
		if (!flag)
		{
			if (!canCapture || Time.unscaledTime < nextIntercept || path == null)
			{
				return;
			}
			nextIntercept = Time.unscaledTime + 0.25f;
			if (!CanJoin(armed, path, position, velocity, armedPlan.Entry == LandingEntry.JoinFinal))
			{
				return;
			}
		}
		ArrivalEnd end = armed;
		LandingEntry entry = armedPlan.Entry;
		string routePlanner = armedPlan.RoutePlanner;
		ClearArmed();
		Activate(end, path, flag ? vector : position);
		activeEntry = entry;
		ActivePlanner = routePlanner;
		if (flag)
		{
			Advance(position, grounded: false, velocity);
		}
		if (open)
		{
			manage = true;
			Render();
		}
	}

	private static bool CanJoin(ArrivalEnd end, List<ArrivalGate> path, Vector3 position, Vector3 velocity, bool finalOnly)
	{
		if (LandingIntercept.Find(end, path, position, velocity, finalOnly, NavigationSurface.Height) == 0)
		{
			if (UsingV2 && end.IsRunway)
			{
				return ApproachPlannerV2.HasLead(path[0], position, velocity);
			}
			return true;
		}
		return false;
	}

	private IEnumerable<MissionApproach.Entry> SearchMission(List<MissionApproach.Entry> entries, float speed, Vector3 aircraft)
	{
		foreach (MissionApproach.Entry entry in entries)
		{
			ApproachPlannerV2.Request request = new ApproachPlannerV2.Request();
			IEnumerable<List<ArrivalGate>> routes = (entry.End.IsRunway ? plannerV2.Search(entry.End, entry.Side, speed, request) : ArrivalPath.Search(entry.End, entry.Side, RunwayGlide.Aim(entry.End.Size.y), NavigationSurface.Height));
			foreach (List<ArrivalGate> item in ArrivalPath.SizeRoutes(entry.End, routes, aircraft, NavigationSurface.Height, entry.Side == 0))
			{
				if (item == null)
				{
					yield return null;
					continue;
				}
				entry.Path = item;
				yield return entry;
			}
		}
	}

	internal ChartApproach MapApproach(bool preferPreview)
	{
		if (selectedPlan != null && (preferPreview || (Active == null && armedPlan == null)))
		{
			return ChartApproach.Planned(selectedPlan);
		}
		if (Active != null)
		{
			string phase;
			if (terrainBlocked)
			{
				phase = TerrainWarning;
			}
			else if (wrongWay)
			{
				phase = "Wrong way";
			}
			else if (missed)
			{
				phase = "Approach suspended";
			}
			else if (v2NoClimb)
			{
				phase = "Climb path unavailable";
			}
			else if (Route == null)
			{
				phase = "Checking climb path";
			}
			else if (v2Climb || Current < returnCount)
			{
				phase = "Go around";
			}
			else
			{
				phase = ((routeNotice != "") ? routeNotice : "Active approach");
			}
			return new ChartApproach(Active, Route, Current, phase, active: true, v2Climb || v2NoClimb);
		}
		if (armedPlan == null)
		{
			return default;
		}
		return ChartApproach.Planned(armedPlan);
	}

	internal ChartApproach FlightGpsApproach(out Vector3 legStart, out bool suspended)
	{
		legStart = default;
		suspended = terrainBlocked || wrongWay || missed || v2NoClimb;
		if (!HasFlightApproach)
		{
			return default;
		}
		ChartApproach result = MapApproach(preferPreview: false);
		if (result.HasPath)
		{
			if (result.First > 0)
			{
				legStart = result.Path[Mathf.Min(result.First - 1, result.Path.Count - 1)].Point;
			}
			else if (result.Active)
			{
				legStart = routeOrigin;
			}
			else
			{
				legStart = result.Path[0].Point - result.Path[0].Normal * 270f;
			}
		}
		return result;
	}

	internal void ReserveGpsSpace(Canvas host, List<Rect> occupied)
	{
		Reserve(anchor);
		Reserve(cue);
		Reserve(confirmation);
		if ((bool)notice)
		{
			Reserve(notice.Rect);
		}
		void Reserve(RectTransform item)
		{
			if (NativeHudLayout.Bounds(host, item, out var bounds))
			{
				occupied.Add(bounds);
			}
		}
	}

	internal bool TryCruiseFix(Vector3 position, out GpsFix fix, out string target)
	{
		fix = default;
		target = null;
		if (armedPlan == null)
		{
			return false;
		}
		ArrivalJoin arrivalJoin = armedPlan.Join;
		bool flag = arrivalJoin.Path != null;
		if (!flag && !armedPlan.ShowAirportBearing)
		{
			return false;
		}
		target = (flag ? ("Checkpoint 1/" + arrivalJoin.Path.Count) : ("To " + armed.Name));
		if (!flag)
		{
			return FlightGps.TryMeasure(position, armed.Threshold, waypoint: false, out fix);
		}
		float num = arrivalJoin.DistanceToEntry(position);
		if (!FlightTelemetry.Finite(num))
		{
			return false;
		}
		fix = new GpsFix(waypoint: false, arrivalJoin.SteeringBearing(position), num);
		return true;
	}

	internal bool TryCompassFix(Vector3 position, out GpsFix fix, out string target)
	{
		if (Active == null)
		{
			return TryCruiseFix(position, out fix, out target);
		}
		fix = default;
		target = null;
		if (Route == null || Current >= Route.Count || terrainBlocked || landingSince >= 0f)
		{
			return false;
		}
		ArrivalGate arrivalGate = Route[Current];
		Vector3 vector = Vector3.ProjectOnPlane(arrivalGate.Point - position, Vector3.up);
		if ((wrongWay || missed) && Vector3.Angle(vector, arrivalGate.Normal) > 32f)
		{
			vector = ((Current > 0) ? Route[Current - 1].Point : (arrivalGate.Point - arrivalGate.Normal * 270f)) - position;
		}
		if (!FlightGps.TryMeasure(position, arrivalGate.Point, waypoint: false, out var fix2))
		{
			return false;
		}
		target = "Checkpoint " + (Current + 1) + "/" + Route.Count;
		fix = new GpsFix(waypoint: false, CheckpointBearing(vector, arrivalGate.Normal), fix2.Distance);
		return true;
	}

	private static float CheckpointBearing(Vector3 course, Vector3 gateNormal)
	{
		float num = HudProjection.Heading(course);
		if (!FlightTelemetry.Finite(num))
		{
			return HudProjection.Heading(gateNormal);
		}
		return num;
	}

	private void ClearArmed()
	{
		armedPlan?.Dispose();
		armedPlan = null;
		nextIntercept = 0f;
		trackingArmed = false;
	}

	private void ClearSelection()
	{
		selectedPlan?.Dispose();
		selectedPlan = null;
		selected = null;
	}

	private void UpdateMission(Plugin plugin, Vector3 position, Vector3 velocity, bool grounded)
	{
		if (Time.unscaledTime >= missionPoll)
		{
			missionPoll = Time.unscaledTime + 0.4f;
			Quest quest = (plugin.MissionApproaches.Value ? MissionApproach.Tracked : null);
			Airport airport = ((quest != null) ? MissionApproach.Destination(catalogue) : null);
			if (quest != mission || airport != missionAirport)
			{
				if (missionOwnsRoute)
				{
					CancelSearch();
					ReleaseActive();
					if (open)
					{
						Render();
					}
				}
				CancelMissionSearch();
				mission = quest;
				missionAirport = airport;
				missionHandled = false;
				retryMission = 0f;
			}
			if (airport != null && Active == null && armed == null && !open && search == null && missionSearch == null && !missionHandled && Time.unscaledTime >= retryMission && LandingIntercept.CanStart(airport.position, position, velocity, grounded, manual: false))
			{
				List<MissionApproach.Entry> entries = MissionApproach.Candidates(catalogue, airport, position, plugin.Model.WindAt(airport.position, 0f));
				float magnitude = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
				missionSearch = (UsingV2 ? SearchMission(entries, magnitude, position) : MissionApproach.Search(entries, position)).GetEnumerator();
			}
		}
		if (missionSearch == null || open || search != null)
		{
			return;
		}
		if (Active != null || armed != null || !plugin.MissionApproaches.Value || MissionApproach.Tracked != mission || missionAirport == null || MissionApproach.Destination(catalogue) != missionAirport || !LandingIntercept.CanStart(missionAirport.position, position, velocity, grounded, manual: false))
		{
			CancelMissionSearch();
			return;
		}
		long timestamp = Stopwatch.GetTimestamp();
		do
		{
			if (!missionSearch.MoveNext())
			{
				CancelMissionSearch();
				retryMission = Time.unscaledTime + 4f;
				break;
			}
			MissionApproach.Entry current = missionSearch.Current;
			if (current != null && CanJoin(current.End, current.Path, position, velocity, finalOnly: false))
			{
				Activate(current.End, current.Path, position);
				missionOwnsRoute = true;
				missionHandled = true;
				break;
			}
		}
		while ((double)(Stopwatch.GetTimestamp() - timestamp) < (double)Stopwatch.Frequency * (UsingV2 ? 0.0005499999970197678 : 0.002));
	}

	private void CancelMissionSearch()
	{
		missionSearch?.Dispose();
		missionSearch = null;
	}

	private void ResetMission()
	{
		CancelMissionSearch();
		mission = null;
		missionAirport = null;
		missionHandled = false;
		missionOwnsRoute = false;
		missionPoll = (retryMission = 0f);
	}

	private string GateLabel()
	{
		if (!terrainBlocked && !wrongWay && !missed)
		{
			if (Current >= returnCount)
			{
				if (Current < Route.Count - 1)
				{
					return "Intercept";
				}
				return "Final approach";
			}
			return "Go around";
		}
		return "Approach suspended";
	}

	internal static bool IncomingBackwards(ArrivalGate gate, Vector3 position, Vector3 velocity)
	{
		velocity.y = 0f;
		Vector3 vector = gate.Point - position;
		vector.y = 0f;
		if (velocity.sqrMagnitude > 9f && vector.sqrMagnitude < 1440000f && Vector3.Dot(-vector, gate.Normal) > 1f && Vector3.Dot(velocity.normalized, gate.Normal) < -0.35f)
		{
			return Vector3.Dot(velocity.normalized, vector.normalized) > 0.4f;
		}
		return false;
	}

	private void ResetWarnings()
	{
		wrongWay = (terrainBlocked = (terrainIncomplete = false));
		nextTerrainCheck = 0f;
	}

	private void CheckApproach(Vector3 position, Vector3 velocity, bool grounded, bool reversed)
	{
		if (grounded || search != null || Route == null)
		{
			ResetWarnings();
			return;
		}
		if (Current >= Route.Count && (!V2Runway || v2Climb))
		{
			ResetWarnings();
			return;
		}
		ArrivalGate gate = ((Current < Route.Count) ? Route[Current] : ArrivalLeg.LandingGate(Active, Route[Route.Count - 1]));
		if (Time.unscaledTime >= nextTerrainCheck || (V2Runway && coveredRevision != NavigationSurface.CoverageRevision))
		{
			nextTerrainCheck = Time.unscaledTime + 0.5f;
			bool num = V2Runway && coveredRevision != NavigationSurface.CoverageRevision;
			coveredRevision = NavigationSurface.CoverageRevision;
			float num2 = Vector3.Dot(position - Active.Threshold, Active.Forward);
			bool flag = (!V2Runway || Current < Route.Count || !(num2 >= RunwayGlide.Aim(Active.Size.y))) && !NavigationSurface.SurveySight(position, gate.Point, out terrainIncomplete);
			if (num && !flag && Current > 0 && Current < Route.Count)
			{
				ArrivalGate arrivalGate = Route[Current - 1];
				Vector3 rhs = Vector3.ProjectOnPlane(gate.Point - arrivalGate.Point, Vector3.up);
				Vector3 vector = Vector3.Cross(Vector3.up, rhs.normalized);
				float t = Mathf.Clamp01(Vector3.Dot(position - arrivalGate.Point, rhs) / Mathf.Max(1f, rhs.sqrMagnitude));
				Vector3 vector2 = Vector3.Lerp(arrivalGate.Point, gate.Point, t);
				float num3 = Mathf.Lerp(arrivalGate.Width, gate.Width, t);
				for (int i = -1; i <= 1; i += 2)
				{
					if (flag)
					{
						break;
					}
					flag = !NavigationSurface.SurveySight(vector2 + vector * (num3 * 0.35f * (float)i), gate.Point + vector * (gate.Width * 0.35f * (float)i), out terrainIncomplete);
				}
			}
			if (flag != terrainBlocked)
			{
				terrainBlocked = flag;
				nextReadout = 0f;
			}
		}
		if (V2Runway && finalCaptured)
		{
			if (!(Mathf.Abs(Vector3.Dot(position - Active.Threshold, Active.Right)) > Mathf.Max(Active.Size.x * 0.85f, 26f)) && !(Vector3.Dot(Vector3.ProjectOnPlane(velocity, Vector3.up), Active.Forward) < -2f))
			{
				outsideSince = -1f;
			}
			else if (outsideSince < 0f)
			{
				outsideSince = Time.unscaledTime;
			}
			else if (Time.unscaledTime - outsideSince > 0.8f)
			{
				missed = true;
				nextReadout = 0f;
			}
		}
		if (!wrongWay && (reversed || IncomingBackwards(gate, position, velocity)))
		{
			wrongWay = true;
			nextReadout = 0f;
		}
		if (wrongWay && Vector3.Dot(position - gate.Point, gate.Normal) < -10f && Vector3.Dot(velocity.normalized, gate.Normal) > 0.65f)
		{
			wrongWay = false;
			nextReadout = 0f;
		}
	}

	private void CueLayout(float height, bool showBearing, bool showDeviation, bool showVerticalData = false)
	{
		bool flag = (bool)goAroundCue && goAroundCue.gameObject.activeSelf;
		float num = ((!showDeviation) ? ((!showBearing) ? (showVerticalData ? 94 : ((height <= 48f) ? 54 : 75)) : (showVerticalData ? 106 : 86)) : (showVerticalData ? 125 : 109));
		float num2 = num + (float)(flag ? 34 : 0);
		if (cue.rect.height != num2)
		{
			cue.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, num2);
		}
		if (bearingTape.gameObject.activeSelf != showBearing)
		{
			bearingTape.gameObject.SetActive(showBearing);
		}
		if (deviation.gameObject.activeSelf != showDeviation)
		{
			deviation.gameObject.SetActive(showDeviation);
		}
		if (runwayData.gameObject.activeSelf != showVerticalData)
		{
			runwayData.gameObject.SetActive(showVerticalData);
		}
		cueDetail.rectTransform.anchoredPosition = new Vector2(0f, showBearing ? (-49) : (-38));
		runwayData.rectTransform.anchoredPosition = new Vector2(0f, showBearing ? (-69) : (-58));
		deviation.rectTransform.anchoredPosition = new Vector2(0f, showVerticalData ? (-83) : (-67));
		pathText.rectTransform.anchoredPosition = new Vector2(0f, (!showDeviation) ? ((!showBearing) ? (showVerticalData ? (-79) : (-61)) : (showVerticalData ? (-90) : (-72))) : (showVerticalData ? (-108) : (-92)));
		if (flag)
		{
			((RectTransform)goAroundCue.transform).anchoredPosition = new Vector2(0f, 0f - num - 5f);
		}
	}

	private void UpdateCue(PlaneContainer plane, Vector3 position, Vector3 motion, bool grounded)
	{
		bool flag = V2Runway && !grounded && !v2Climb && climbV2 == null && !v2NoClimb && Route != null;
		if (goAroundCue.gameObject.activeSelf != flag)
		{
			goAroundCue.gameObject.SetActive(flag);
			nextReadout = 0f;
		}
		if (V2Runway && (climbV2 != null || v2NoClimb))
		{
			cue.gameObject.SetActive(value: true);
			CueLayout(65f, showBearing: false, showDeviation: false);
			string detailText = (v2NoClimb ? "Climb path unavailable" : "Checking climb corridor");
			SetCue("Go around / " + Active.Runway, detailText, v2NoClimb ? "Rearm in Landing" : "Final guidance cleared");
			return;
		}
		if (Route == null)
		{
			UpdateEntryCue(plane, position, motion, grounded);
			return;
		}
		if (grounded && touchdownIssue == "" && !V2Runway)
		{
			cue.gameObject.SetActive(value: false);
			return;
		}
		bool flag2 = RunwayInstrumentGuidance.TryRead(Active, position, motion, out var reading);
		if (((V2Runway & grounded) && landingSince >= 0f && touchdownIssue == "") & flag2)
		{
			cue.gameObject.SetActive(value: true);
			if (!(Time.unscaledTime < nextReadout))
			{
				nextReadout = Time.unscaledTime + 0.09f;
				PresentRunway("Rollout", reading.Remaining.ToString("0") + " u remaining", reading, reading.CenterlineInstruction(), showHeight: false);
			}
			return;
		}
		if (grounded)
		{
			cue.gameObject.SetActive(value: true);
			CueLayout(65f, showBearing: false, showDeviation: false);
			SetCue(Active.Name + " / " + Active.Runway, "", "");
			return;
		}
		if (!cue.gameObject.activeSelf)
		{
			cue.gameObject.SetActive(value: true);
			nextReadout = 0f;
		}
		if (Time.unscaledTime < nextReadout)
		{
			return;
		}
		nextReadout = Time.unscaledTime + 0.09f;
		bool flag3 = Current == Route.Count;
		ArrivalGate arrivalGate = (flag3 ? ArrivalLeg.LandingGate(Active, Route[Current - 1]) : Route[Current]);
		Vector3 threshold = Active.Threshold;
		float num = Vector3.Dot(position - threshold, Active.Forward);
		if (terrainBlocked || wrongWay || missed)
		{
			CueLayout(65f, showBearing: false, showDeviation: false);
			SetCue(Active.Name + " / " + Active.Runway, flag3 ? "" : ("Checkpoint " + (Current + 1) + "/" + Route.Count), "");
			return;
		}
		if (flag3 && !Active.IsRunway)
		{
			CueLayout(65f, showBearing: false, showDeviation: false);
			cueText.text = Active.Runway;
			cueDetail.text = Vector3.ProjectOnPlane(arrivalGate.Point - position, Vector3.up).magnitude.ToString("0") + " u to site";
			TMP_Text tMP_Text = pathText;
			string text;
			if (Active.Kind == LandingKind.Helipad)
			{
				text = "Slow and land visually";
			}
			else
			{
				text = ((Active.Size.y > 0f) ? "Find the runway visually" : "Choose a clear landing area");
			}
			tMP_Text.text = text;
			return;
		}
		float num2 = Mathf.Abs(Vector3.Dot(position - threshold, Active.Right));
		bool flag4 = num >= 0f && num2 > Active.Size.x * 0.5f + 5f;
		if (flag3 && (((!V2Runway && num >= RunwayGlide.Aim(Active.Size.y)) | flag4) || (V2Runway && num > Active.Size.y)))
		{
			bool flag5 = !(num > Active.Size.y + 15f) && !flag4;
			CueLayout(flag5 ? 48 : 65, showBearing: false, showDeviation: false);
			cueText.text = Active.Runway + (flag5 ? "  Landing" : "");
			cueDetail.text = (flag5 ? (Mathf.Max(0f, Active.Size.y - num).ToString("0") + " u remaining") : "");
			pathText.text = (flag5 ? "" : "Go around in approach menu");
			return;
		}
		ArrivalGate arrivalGate2 = ((Current > 0) ? Route[Current - 1] : new ArrivalGate(routeOrigin, 0f, 0f));
		bool flag6 = ArrivalLeg.Measure(arrivalGate2, arrivalGate, position, out var leg);
		float heightUnitsPerWorldUnit = NativeHudLayout.HeightUnitsPerWorldUnit;
		float target = ((flag6 && leg.BesideLeg) ? (position.y - leg.Vertical) : arrivalGate.Point.y);
		bool flag7 = flag6 && leg.InsideCorridor;
		bool flag8 = SetAltitudeData(position.y, target, heightUnitsPerWorldUnit);
		float deadband = (flag6 ? Mathf.Max(1f, leg.Height * 0.12f) : 2f);
		string altitude = AltitudeCorrection(position.y, target, deadband, heightUnitsPerWorldUnit, flag7);
		string text2 = "";
		if (V2Runway && !v2Climb && Current >= Route.Count - 1 && RunwayGlide.ShortLandingRisk(Active, Route[Route.Count - 1], position, motion, out var targetRate))
		{
			text2 = ((targetRate > 0f) ? "Climb gently" : "Ease descent");
			if (FlightTelemetry.Finite(heightUnitsPerWorldUnit))
			{
				text2 = text2 + "  /  VS " + (targetRate * heightUnitsPerWorldUnit).ToString("+0.0;-0.0;0.0") + "/s";
			}
		}
		int num3;
		int num4;
		if (Active.IsRunway && Current > 0)
		{
			num3 = ((Current >= returnCount) ? 1 : 0);
			if (num3 != 0)
			{
				num4 = (RunwayGlide.Steep(arrivalGate2.Point, arrivalGate.Point) ? 1 : 0);
				goto IL_074a;
			}
		}
		else
		{
			num3 = 0;
		}
		num4 = 0;
		goto IL_074a;
		IL_074a:
		bool flag9 = (byte)num4 != 0;
		bool flag10 = ((num3 != 0 && !flag9) & flag6) && leg.BesideLeg && LandingIntercept.OnCenterline(Active, arrivalGate2) && LandingIntercept.OnCenterline(Active, arrivalGate);
		if (V2Runway & flag2 & flag10)
		{
			finalCaptured |= reading.CanCapture(leg);
		}
		if ((V2Runway & flag2 & flag3) && reading.OnStrip)
		{
			bool flag11 = finalCaptured && reading.Flare;
			string detail = ((reading.DistanceToAim > 0f) ? (reading.DistanceToAim.ToString("0") + " u to aim point") : (reading.Remaining.ToString("0") + " u remaining"));
			PresentRunway(flag11 ? "Flare" : "Landing", detail, reading, flag11 ? "Ease descent, keep centered" : reading.CenterlineInstruction(), showHeight: true);
			return;
		}
		Vector3 vector = Vector3.ProjectOnPlane(motion, Vector3.up);
		float num5 = HudProjection.Heading((vector.sqrMagnitude >= 0.25f) ? vector : plane.Forward);
		if (flag10)
		{
			CueLayout(94f, showBearing: false, showDeviation: true, flag8);
			deviation.Set(leg, showGlide: true);
			if (!glideLabel.gameObject.activeSelf)
			{
				glideLabel.gameObject.SetActive(value: true);
			}
			bool flag12 = !V2Runway || finalCaptured;
			glideLabel.text = (flag7 ? "Descent" : "No glide");
			float x = Mathf.Clamp(vector.magnitude * 3.5f, 125f, 370f);
			float desired = leg.Course - Mathf.Clamp(Mathf.Atan2(leg.Lateral, x) * 57.29578f, -25f, 25f);
			string steering = SteeringCorrection(num5, desired, flag12 ? "Hold track" : "Line up");
			string titleText = (flag12 ? "Final  /  " : "Line up  /  ") + Active.Runway;
			string detailText2;
			if ((V2Runway & flag2) && num < 0f)
			{
				detailText2 = (0f - reading.Along).ToString("0") + " u to threshold";
			}
			else
			{
				detailText2 = ((num < 0f) ? ("CRS " + Degrees(leg.Course) + "   " + (0f - num).ToString("0") + " u") : (Mathf.Max(0f, RunwayGlide.Aim(Active.Size.y) - num).ToString("0") + " u to aim point"));
			}
			SetCue(titleText, detailText2, (text2 != "") ? text2 : CombineCorrections(steering, altitude));
		}
		else
		{
			Vector3 vector2 = Vector3.ProjectOnPlane(arrivalGate.Point - position, Vector3.up);
			float num6 = CheckpointBearing(flag3 ? arrivalGate.Normal : vector2, arrivalGate.Normal);
			bool flag13 = FlightTelemetry.Finite(num5) && FlightTelemetry.Finite(num6);
			CueLayout(flag13 ? 78 : 65, flag13, showDeviation: false, flag8);
			if (flag13)
			{
				bearingTape.Set(Mathf.DeltaAngle(num5, num6));
			}
			string text3 = (FlightTelemetry.Finite(heightUnitsPerWorldUnit) ? ("  GATE ALT " + ((arrivalGate.Point.y - -9f) * heightUnitsPerWorldUnit).ToString("0.0")) : "");
			string text4;
			if (Current < returnCount)
			{
				text4 = "Go around";
			}
			else if (flag3)
			{
				text4 = "Final";
			}
			else
			{
				text4 = (flag9 ? "Steep intercept" : ("Checkpoint " + (Current + 1) + "/" + Route.Count));
			}
			string steering2 = SteeringCorrection(num5, num6, "Hold track");
			if (v2Climb && !flag8)
			{
				altitude = "Climb to target altitude";
			}
			SetCue(text4 + "   " + Degrees(num6), vector2.magnitude.ToString("0") + " u" + text3, (text2 != "") ? text2 : CombineCorrections(steering2, altitude));
		}
	}

	private void PresentRunway(string phase, string detail, RunwayInstrumentGuidance runway, string instruction, bool showHeight)
	{
		CueLayout(94f, showBearing: false, showDeviation: true, showHeight);
		deviation.Set(runway.Centerline(), showGlide: false);
		glideLabel.gameObject.SetActive(value: false);
		if (showHeight)
		{
			string text = "RWY HT " + runway.Height.ToString("0.0") + " u  |  VS " + runway.Rate.ToString("+0.0;-0.0;0.0") + " u/s";
			if (runwayData.text != text)
			{
				runwayData.text = text;
			}
		}
		SetCue(phase + " / " + Active.Runway, detail, instruction);
	}

	private void UpdateEntryCue(PlaneContainer plane, Vector3 position, Vector3 motion, bool grounded)
	{
		bool flag = !grounded && armedPlan != null && !open;
		if (cue.gameObject.activeSelf != flag)
		{
			cue.gameObject.SetActive(flag);
			nextReadout = 0f;
		}
		if (flag && !(Time.unscaledTime < nextReadout))
		{
			nextReadout = Time.unscaledTime + 0.09f;
			ArrivalJoin arrivalJoin = armedPlan.Join;
			string text = (rejoining ? "Rejoin " : "Join ") + armed.Runway;
			float heightUnitsPerWorldUnit = NativeHudLayout.HeightUnitsPerWorldUnit;
			if (armedPlan.DepartureJoinAltitude.HasValue)
			{
				float value = armedPlan.DepartureJoinAltitude.Value;
				bool showVerticalData = SetAltitudeData(position.y, value, heightUnitsPerWorldUnit);
				CueLayout(65f, showBearing: false, showDeviation: false, showVerticalData);
				SetCue(text, armedPlan.JoinStatus, (position.y < value - 2f) ? AltitudeCorrection(position.y, value, 2f, heightUnitsPerWorldUnit, canDescend: false) : "Checking your join");
				return;
			}
			if (arrivalJoin.Path == null || !TryCruiseFix(position, out var fix, out var _))
			{
				CueLayout(65f, showBearing: false, showDeviation: false);
				SetCue(text, armedPlan.JoinStatus, rejoining ? "Climb complete. Open Landing for options." : armed.Name);
				return;
			}
			Vector3 vector = Vector3.ProjectOnPlane(motion, Vector3.up);
			float num = HudProjection.Heading((vector.sqrMagnitude >= 0.25f) ? vector : plane.Forward);
			bool flag2 = FlightTelemetry.Finite(num) && fix.BearingValid;
			float turn = (flag2 ? Mathf.DeltaAngle(num, fix.Bearing) : 0f);
			bearingTape.Set(turn);
			float climbLead = Mathf.Clamp(vector.magnitude * 2f, 35f, 120f);
			bool flag3 = arrivalJoin.TryAltitude(position, climbLead, out var target2, out var withinCorridor);
			CueLayout(showVerticalData: flag3 && SetAltitudeData(position.y, target2, heightUnitsPerWorldUnit), height: flag2 ? 78 : 65, showBearing: flag2, showDeviation: false);
			string steering = (flag2 ? SteeringCorrection(num, fix.Bearing, "Hold track") : "Follow the map");
			string altitude = (flag3 ? AltitudeCorrection(position.y, target2, 2f, heightUnitsPerWorldUnit, withinCorridor) : "");
			SetCue(text + (fix.BearingValid ? ("  " + Degrees(fix.Bearing)) : ""), ArrivalRouteInfo.EntryReadout(arrivalJoin, position), CombineCorrections(steering, altitude));
		}
	}

	private void SetCue(string titleText, string detailText, string instruction)
	{
		if (cueText.text != titleText)
		{
			cueText.text = titleText;
		}
		if (cueDetail.text != detailText)
		{
			cueDetail.text = detailText;
		}
		if (pathText.text != instruction)
		{
			pathText.text = instruction;
		}
	}

	private bool SetAltitudeData(float current, float target, float scale)
	{
		if (!FlightTelemetry.Finite(scale))
		{
			return false;
		}
		string text = "NOW " + ((current - -9f) * scale).ToString("0.0") + "  /  TARGET " + ((target - -9f) * scale).ToString("0.0");
		if (runwayData.text != text)
		{
			runwayData.text = text;
		}
		return true;
	}

	private static string SteeringCorrection(float track, float desired, string aligned)
	{
		if (!FlightTelemetry.Finite(track) || !FlightTelemetry.Finite(desired))
		{
			return "";
		}
		float num = Mathf.DeltaAngle(track, desired);
		if (Mathf.Abs(num) < 5f)
		{
			return aligned;
		}
		return ((num < 0f) ? "Turn left " : "Turn right ") + Mathf.Abs(num).ToString("0") + "°";
	}

	private static string AltitudeCorrection(float current, float target, float deadband, float scale, bool canDescend)
	{
		if (!FlightTelemetry.Finite(scale))
		{
			return "";
		}
		float num = target - current;
		if (Mathf.Abs(num) <= deadband)
		{
			return "On altitude";
		}
		if (num < 0f && !canDescend)
		{
			return "Line up first";
		}
		return ((num > 0f) ? "Climb " : "Descend ") + (Mathf.Abs(num) * scale).ToString("0.0");
	}

	private static string CombineCorrections(string steering, string altitude)
	{
		if (!(steering == ""))
		{
			if (!(altitude == ""))
			{
				return steering + "  /  " + altitude;
			}
			return steering;
		}
		return altitude;
	}

	private static string Degrees(float heading)
	{
		return HudProjection.RoundedHeading(heading).ToString("000") + "°";
	}

	private void Advance(Vector3 p, bool grounded, Vector3 velocity)
	{
		bool reversed = false;
		if (!grounded && tracking && (p - previous).sqrMagnitude < 1440000f && Current < Route.Count)
		{
			Vector3 vector = previous;
			reversed = Route[Current].Crossed(p, vector);
			Vector3 hit;
			while (Current < Route.Count && Route[Current].ForwardIntersection(vector, p, out hit))
			{
				ArrivalGate gate = Route[Current];
				if (!(v2Climb ? ApproachPlannerV2.ClimbGateReached(gate, hit) : gate.Contains(hit)))
				{
					if (v2Climb)
					{
						Route = null;
						v2Climb = false;
						v2NoClimb = true;
						message = "Climb corridor left";
						nextReadout = 0f;
						if (open)
						{
							Render();
						}
						return;
					}
					missed = true;
					nextReadout = 0f;
					break;
				}
				ResetWarnings();
				reversed = false;
				vector = hit;
				Current++;
				missed = false;
				nextReadout = 0f;
				if (Current == Route.Count)
				{
					completedAt = Time.unscaledTime;
				}
			}
			if (missed && Current < Route.Count && Vector3.Dot(p - Route[Current].Point, Route[Current].Normal) < 0f - Mathf.Max(20f, Route[Current].Height * 0.5f))
			{
				missed = false;
				nextReadout = 0f;
			}
		}
		tracking = true;
		previous = p;
		CheckApproach(p, velocity, grounded, reversed);
		if (v2Climb && Current == Route.Count)
		{
			ArrivalEnd active = Active;
			LandingEntry valueOrDefault = activeEntry.GetValueOrDefault();
			bool flag = manage;
			ReleaseActive();
			armedPlan = new ArrivalPlanning(active, valueOrDefault);
			rejoining = true;
			manage = flag;
			nextReadout = 0f;
			if (open)
			{
				Render();
			}
		}
		else if (grounded)
		{
			if (landingSince < 0f)
			{
				landingSince = Time.unscaledTime;
				touchdownIssue = ArrivalLeg.TouchdownIssue(Active, p);
				if (V2Runway && touchdownIssue == "")
				{
					float num = Vector3.Dot(p - Active.Threshold, Active.Forward);
					float num2 = Mathf.Abs(Vector3.Dot(p - Active.Threshold, Active.Right));
					if (num < 0f || num > Active.Size.y || num2 > Active.Size.x * 0.5f)
					{
						touchdownIssue = "Off runway";
					}
				}
				nextReadout = 0f;
			}
			float num3 = Time.unscaledTime - landingSince;
			bool flag2 = V2Runway && touchdownIssue == "";
			if (num3 > (flag2 ? 14f : ((touchdownIssue == "") ? 1.2f : 3.5f)) || (flag2 && num3 > 2f && velocity.sqrMagnitude < 25f))
			{
				missionHandled = true;
				CancelSearch();
				ReleaseActive();
				if (open)
				{
					Render();
				}
			}
		}
		else
		{
			landingSince = -1f;
			touchdownIssue = "";
		}
	}

	internal bool Load(ArrivalEnd end, int side, Vector3 plane)
	{
		IEnumerable<List<ArrivalGate>> routes = ArrivalPath.Search(end, side, lights.AimFor(end), NavigationSurface.Height);
		foreach (List<ArrivalGate> item in ArrivalPath.SizeRoutes(end, routes, plane, NavigationSurface.Height, side == 0))
		{
			if (item != null)
			{
				Activate(end, item, plane);
				return true;
			}
		}
		message = "No clear route found";
		return false;
	}

	private void Activate(ArrivalEnd end, List<ArrivalGate> path, Vector3 plane)
	{
		CancelMissionSearch();
		missionOwnsRoute = false;
		Active = end;
		activeEntry = null;
		rejoining = false;
		ActivePlanner = (V2Runway ? "V2" : "Original");
		routeNotice = (end.IsRunway ? ArrivalRouteInfo.Notice(path, 0) : "");
		arrival = path;
		SetRoute(path, plane, 0);
	}

	internal bool GoAround(Vector3 p, Vector3 heading)
	{
		if (Active == null)
		{
			return false;
		}
		List<ArrivalGate> list = ReturnPath.RecoveryLeg(Active, arrival);
		List<ArrivalGate> list2 = ArrivalPath.GoAround(Active, list, p, heading, NavigationSurface.Height);
		if (list2 == null)
		{
			message = "No clear climb from here";
			return false;
		}
		SetRoute(list2, p, list2.Count - list.Count);
		return true;
	}

	private void SetRoute(List<ArrivalGate> path, Vector3 p, int returning)
	{
		ResetWarnings();
		Route = path;
		Current = 0;
		previous = p;
		tracking = true;
		routeOrigin = p;
		missed = false;
		nextReadout = 0f;
		returnCount = returning;
		landingSince = -1f;
		touchdownIssue = "";
		message = "";
		finalCaptured = false;
		outsideSince = -1f;
	}

	internal void Clear()
	{
		CancelSearch();
		ClearArmed();
		ClearSelection();
		ReleaseActive();
		confirmationUntil = 0f;
	}

	private void LeaveApproach(bool grounded)
	{
		ArrivalEnd active = Active;
		LandingEntry? landingEntry = activeEntry;
		bool flag = manage;
		if (missionOwnsRoute)
		{
			missionHandled = false;
		}
		CancelSearch();
		ReleaseActive();
		if (!grounded && landingEntry.HasValue)
		{
			armedPlan = new ArrivalPlanning(active, landingEntry.Value);
			manage = flag;
		}
		if (open)
		{
			Render();
		}
	}

	private void ReleaseActive()
	{
		CancelApproachChange();
		missionOwnsRoute = false;
		ResetWarnings();
		manage = false;
		Active = null;
		Route = null;
		arrival = null;
		Current = 0;
		tracking = false;
		landingSince = -1f;
		touchdownIssue = "";
		returnCount = 0;
		message = "";
		v2Climb = (v2NoClimb = (rejoining = (finalCaptured = false)));
		outsideSince = -1f;
		ActivePlanner = null;
		activeEntry = null;
	}

	private static string IslandName(Airport field)
	{
		ContinentManager instance = Singleton<ContinentManager>.Instance;
		if (!instance || instance.continents == null)
		{
			return "Other locations";
		}
		return IslandName(instance.continents.Find((ContinentData c) => c != null && c.airports != null && c.airports.Contains(field)) ?? instance.GetClosestContinent(field.position));
	}

	internal static string IslandName(ContinentData land)
	{
		ContinentType continentType = land?.continentType;
		if (!continentType)
		{
			return "Other locations";
		}
		if (continentType.name == "DefaultContinentType")
		{
			return "Forest";
		}
		if (!string.IsNullOrWhiteSpace(continentType.continentName))
		{
			return continentType.continentName;
		}
		return continentType.name;
	}

	private void Refresh()
	{
		AirportManager instance = Singleton<AirportManager>.Instance;
		if (!instance || instance.airports == null)
		{
			return;
		}
		bool flag = region.Count != instance.airports.Count;
		foreach (Airport airport in instance.airports)
		{
			if (airport != null)
			{
				string text = IslandName(airport);
				if (!region.TryGetValue(airport, out var value) || value != text)
				{
					flag = true;
					break;
				}
			}
		}
		if (!flag)
		{
			return;
		}
		airports.Clear();
		region.Clear();
		islands.Clear();
		foreach (Airport airport2 in instance.airports)
		{
			if (airport2 != null && !region.ContainsKey(airport2))
			{
				string text2 = IslandName(airport2);
				airports.Add(airport2);
				region.Add(airport2, text2);
				if (!islands.Contains(text2))
				{
					islands.Add(text2);
				}
			}
		}
		airports.Sort((Airport a, Airport b) =>
		{
			int num = string.Compare(a.airportName, b.airportName, StringComparison.OrdinalIgnoreCase);
			return (num == 0) ? string.CompareOrdinal(a.id, b.id) : num;
		});
		if (island != null && !islands.Contains(island))
		{
			island = null;
		}
		if (this.airport != null && (!region.TryGetValue(this.airport, out var value2) || (island != null && value2 != island)))
		{
			CancelSearch();
			this.airport = null;
			ClearSelection();
			page = 0;
		}
		if (open)
		{
			Render();
		}
	}

	private void Create(Canvas host, TMP_FontAsset type)
	{
		canvas = host;
		font = type;
		root = InstrumentUi.Rect(host.transform, "Approach guidance", Vector2.zero, Vector2.zero);
		root.anchorMin = Vector2.zero;
		root.anchorMax = Vector2.one;
		RectTransform rectTransform = root;
		Vector2 offsetMin = (root.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		RectTransform rectTransform2 = InstrumentUi.Rect(root, "Flight gates", Vector2.zero, Vector2.zero);
		rectTransform2.anchorMin = Vector2.zero;
		rectTransform2.anchorMax = Vector2.one;
		offsetMin = (rectTransform2.offsetMax = Vector2.zero);
		rectTransform2.offsetMin = offsetMin;
		overlay = rectTransform2.gameObject.AddComponent<ApproachOverlay>();
		overlay.raycastTarget = false;
		anchor = InstrumentUi.Rect(root, "Approach selector", Vector2.zero, new Vector2(112f, 29f));
		RectTransform rectTransform3 = anchor;
		offsetMin = (anchor.anchorMax = Vector2.one);
		rectTransform3.anchorMin = offsetMin;
		anchor.pivot = new Vector2(1f, 1f);
		InstrumentButton instrumentButton = InstrumentButton.Create(anchor);
		instrumentButton.onClick.AddListener(Toggle);
		landingLabel = InstrumentUi.Text(instrumentButton.targetGraphic.transform, font, "Landing button label", new Vector2(-10f, -14f), new Vector2(75f, 26f), 16f, "Landing");
		landingLabel.enableAutoSizing = true;
		landingLabel.fontSizeMin = 10f;
		landingLabel.fontSizeMax = 16f;
		RectTransform rectTransform4 = InstrumentUi.Rect(instrumentButton.targetGraphic.transform, "Approach dropdown arrow", new Vector2(37f, -14f), new Vector2(18f, 14f));
		caret = rectTransform4.gameObject.AddComponent<ApproachCaret>();
		caret.color = InstrumentUi.Ink;
		caret.raycastTarget = false;
		notice = HudWarningBadge.Create(anchor, font, "Approach warning");
		notice.Rect.anchoredPosition = new Vector2(-93f, -20f);
		panel = InstrumentUi.Face(anchor, "Approach menu", Vector2.zero, new Vector2(256f, 286f));
		RectTransform rectTransform5 = panel;
		offsetMin = (panel.anchorMax = new Vector2(1f, 0f));
		rectTransform5.anchorMin = offsetMin;
		panel.pivot = new Vector2(1f, 1f);
		panel.anchoredPosition = new Vector2(0f, -4f);
		panel.GetComponent<InstrumentFace>().raycastTarget = true;
		title = InstrumentUi.Text(panel, font, "Approach selection", new Vector2(0f, -20f), new Vector2(236f, 30f), 20f);
		title.enableAutoSizing = true;
		title.fontSizeMin = 13f;
		title.fontSizeMax = 20f;
		status = InstrumentUi.Text(panel, font, "Active approach", new Vector2(0f, -209f), new Vector2(238f, 18f), 13f);
		status.enableAutoSizing = true;
		status.fontSizeMin = 10f;
		status.fontSizeMax = 13f;
		panel.gameObject.SetActive(value: false);
		confirmation = InstrumentUi.Face(anchor, "Landing confirmation", Vector2.zero, new Vector2(284f, 51f), inset: true);
		RectTransform rectTransform6 = confirmation;
		offsetMin = (confirmation.anchorMax = new Vector2(1f, 0f));
		rectTransform6.anchorMin = offsetMin;
		confirmation.pivot = new Vector2(1f, 1f);
		confirmation.anchoredPosition = panel.anchoredPosition;
		confirmationTitle = InstrumentUi.Text(confirmation, font, "Selected landing", new Vector2(0f, -15f), new Vector2(268f, 24f), 16f);
		confirmationTitle.color = CueColor;
		confirmationTitle.enableAutoSizing = true;
		confirmationTitle.fontSizeMin = 12f;
		confirmationTitle.fontSizeMax = 16f;
		confirmationDetail = InstrumentUi.Text(confirmation, font, "When guidance starts", new Vector2(0f, -35f), new Vector2(268f, 20f), 13f, "Follow the compass diamond after takeoff.");
		confirmationDetail.color = Color.white;
		confirmation.gameObject.SetActive(value: false);
		cue = InstrumentUi.Face(root, "Gate bearing cue", Vector2.zero, new Vector2(212f, 78f), inset: true);
		RectTransform rectTransform7 = cue;
		offsetMin = (cue.anchorMax = Vector2.zero);
		rectTransform7.anchorMin = offsetMin;
		cue.pivot = new Vector2(0f, 1f);
		cueText = InstrumentUi.Text(cue, font, "Bearing to next gate", new Vector2(0f, -12f), new Vector2(188f, 23f), 16f);
		cueText.enableAutoSizing = true;
		cueText.fontSizeMin = 12f;
		cueText.fontSizeMax = 16f;
		RectTransform rectTransform8 = InstrumentUi.Rect(cue, "Approach heading tape", new Vector2(0f, -31f), new Vector2(100f, 10f));
		bearingTape = rectTransform8.gameObject.AddComponent<GateHeadingTape>();
		bearingTape.raycastTarget = false;
		RectTransform rectTransform9 = InstrumentUi.Rect(cue, "Final course and glide", new Vector2(0f, -67f), new Vector2(177f, 26f));
		deviation = rectTransform9.gameObject.AddComponent<ApproachDeviation>();
		deviation.raycastTarget = false;
		InstrumentUi.Text(rectTransform9, font, "Line up label", new Vector2(-36f, -4f), new Vector2(72f, 15f), 11f, "Line up").color = Color.white;
		glideLabel = InstrumentUi.Text(rectTransform9, font, "Descent label", new Vector2(42f, -13f), new Vector2(52f, 19f), 11f, "Descent");
		glideLabel.color = Color.white;
		cueDetail = InstrumentUi.Text(cue, font, "Gate distance and altitude", new Vector2(0f, -44f), new Vector2(204f, 21f), 15f);
		runwayData = InstrumentUi.Text(cue, font, "Runway height and vertical speed", new Vector2(0f, -58f), new Vector2(204f, 17f), 13f);
		runwayData.color = Color.white;
		runwayData.gameObject.SetActive(value: false);
		pathText = InstrumentUi.Text(cue, font, "Approach path deviation", new Vector2(0f, -64f), new Vector2(204f, 19f), 14f);
		pathText.enableAutoSizing = true;
		pathText.fontSizeMin = 10f;
		pathText.fontSizeMax = 14f;
		cueDetail.enableAutoSizing = true;
		cueDetail.fontSizeMin = 10f;
		cueDetail.fontSizeMax = 15f;
		goAroundCue = Button("Go around now", 0f, 94f, 142f, StartReturnSearch, "Go around", cue);
		RectTransform rectTransform10 = (RectTransform)goAroundCue.transform;
		rectTransform10.pivot = new Vector2(0.5f, 1f);
		rectTransform10.sizeDelta = new Vector2(142f, 25f);
		TMP_Text componentInChildren = goAroundCue.GetComponentInChildren<TMP_Text>();
		componentInChildren.rectTransform.sizeDelta = new Vector2(132f, 21f);
		componentInChildren.rectTransform.anchoredPosition = new Vector2(0f, -12.5f);
		goAroundCue.gameObject.SetActive(value: false);
		pathText.color = CueColor;
		cueDetail.color = Color.white;
		cueText.color = CueColor;
		cue.gameObject.SetActive(value: false);
		Position();
	}

	private void Position()
	{
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		float num = 54f;
		if ((bool)nativeFlightUi && (bool)nativeFlightUi.Buttons)
		{
			foreach (Transform item in nativeFlightUi.Buttons.transform)
			{
				if (item is RectTransform rectTransform && rectTransform.gameObject.activeInHierarchy && NativeHudLayout.Bounds(canvas, rectTransform, out var bounds) && bounds.center.x > root.rect.width * 0.65f && bounds.yMin > root.rect.height * 0.75f)
				{
					num = Mathf.Max(num, root.rect.height - bounds.yMin + 3f);
				}
			}
		}
		anchor.anchoredPosition = new Vector2(-9f, 0f - num);
		float num2 = root.rect.height - num - anchor.rect.height - 9f;
		panel.localScale = Vector3.one * Mathf.Clamp01(Mathf.Min(num2 / panel.rect.height, (root.rect.width - 18f) / panel.rect.width));
		confirmation.localScale = Vector3.one * Mathf.Clamp01((root.rect.width - 18f) / confirmation.rect.width);
	}

	private void PositionCue()
	{
		Vector2 size = cue.rect.size;
		Vector2 size2 = root.rect.size;
		bool activeSelf = confirmation.gameObject.activeSelf;
		if (Time.unscaledTime < nextCuePosition && size == previousCueSize && size2 == previousViewport && open == previousOpen && activeSelf == previousConfirmation)
		{
			return;
		}
		nextCuePosition = Time.unscaledTime + 0.09f;
		previousCueSize = size;
		previousViewport = size2;
		previousOpen = open;
		previousConfirmation = activeSelf;
		occupiedCueSpace.Clear();
		Reserve(anchor);
		Reserve(notice.Rect);
		Reserve(panel);
		Reserve(confirmation);
		FlyingUIController nativeFlightUi = NativeHudLayout.NativeFlightUi;
		if ((bool)nativeFlightUi && (bool)nativeFlightUi.Buttons)
		{
			foreach (Transform item in nativeFlightUi.Buttons.transform)
			{
				Reserve(item as RectTransform);
			}
		}
		FlightWarningManager instance = Singleton<FlightWarningManager>.Instance;
		FlightWarning flightWarning = (instance ? instance.flightWarning : null);
		if ((bool)flightWarning)
		{
			Reserve(flightWarning.background ? flightWarning.background.rectTransform : (flightWarning.transform as RectTransform));
		}
		foreach (Transform item2 in canvas.transform)
		{
			if (!(item2 == root) && item2 is RectTransform { rect: var rect } rectTransform && (!(rect.width >= size2.x * 0.92f) || !(rectTransform.rect.height >= size2.y * 0.92f)))
			{
				Reserve(rectTransform);
			}
		}
		if (NativeHudLayout.CompassBounds(canvas, out var bounds))
		{
			occupiedCueSpace.Add(bounds);
		}
		bool flag = NativeHudLayout.SpeedBounds(canvas, out var bounds2, out var _);
		if (flag)
		{
			occupiedCueSpace.Add(bounds2);
		}
		if (NativeHudLayout.AltitudeMarker(canvas, out var tape, out var _))
		{
			occupiedCueSpace.Add(tape);
		}
		bool flag2;
		Vector2 position;
		if (flag)
		{
			Plugin instance2 = Plugin.Instance;
			if ((object)instance2 != null && instance2.TestView?.PlayerActive == true)
			{
				flag2 = ApproachHudPlacement.FindAt(size2, size, occupiedCueSpace, bounds2.center.x, bounds2.yMax + size.y + 28f, out position);
				goto IL_0321;
			}
		}
		flag2 = ApproachHudPlacement.Find(size2, size, occupiedCueSpace, out position);
		goto IL_0321;
		IL_0321:
		if (flag2)
		{
			cue.anchoredPosition = position;
		}
		else
		{
			cue.anchoredPosition = new Vector2(0f - size.x - 10f, -10f);
		}
		void Reserve(RectTransform item)
		{
			if (NativeHudLayout.Bounds(canvas, item, out var bounds3))
			{
				occupiedCueSpace.Add(bounds3);
			}
		}
	}

	private void Toggle()
	{
		if (climbV2 == null)
		{
			CancelSearch();
		}
		open = !open;
		panel.gameObject.SetActive(open);
		caret.rectTransform.localRotation = Quaternion.Euler(0f, 0f, open ? 180 : 0);
		if (open)
		{
			runwayTerrain.Clear();
			manage = selectedPlan == null && (Active != null || armed != null);
			advanced = (approachOptions = false);
			airport = selectedPlan?.End.Airport;
			page = 0;
			message = "";
			confirmation.gameObject.SetActive(value: false);
			Refresh();
			if (!browsed && islands.Count > 0)
			{
				island = islands[0];
			}
			browsed = true;
			Render();
		}
	}

	private Button Button(string label, float x, float y, float width, Action action, string caption = null, RectTransform parent = null, bool primary = false, bool? enabled = null)
	{
		RectTransform rectTransform = InstrumentUi.Rect(parent ? parent : panel, label, new Vector2(x, 0f - y), new Vector2(width, 30f));
		if (!parent)
		{
			rows.Add(rectTransform.gameObject);
		}
		InstrumentButton instrumentButton = InstrumentButton.Create(rectTransform);
		TMP_Text tMP_Text = InstrumentUi.Text(instrumentButton.targetGraphic.transform, font, label + " text", new Vector2(0f, -15f), new Vector2(width - 8f, 27f), 16f, caption ?? label);
		tMP_Text.enableAutoSizing = true;
		tMP_Text.fontSizeMin = 11f;
		tMP_Text.fontSizeMax = 16f;
		if (enabled.HasValue)
		{
			((InstrumentFace)instrumentButton.targetGraphic).SetToggle(enabled.Value);
		}
		else if (primary)
		{
			((InstrumentFace)instrumentButton.targetGraphic).Fill = new Color32(53, 77, 92, byte.MaxValue);
			tMP_Text.color = Color.white;
		}
		instrumentButton.onClick.AddListener(() =>
		{
			CancelSearch();
			action();
		});
		return instrumentButton;
	}

	private void DirectoryPage(int count, Action<int, int> row)
	{
		page = Mathf.Clamp(page, 0, Mathf.Max(0, (count - 1) / 4));
		for (int i = page * 4; i < Mathf.Min(page * 4 + 4, count); i++)
		{
			row(i, 53 + i % 4 * 33);
		}
		if (count > 4)
		{
			Button("<", -78f, 186f, 43f, () =>
			{
				page--;
				Render();
			}).interactable = page > 0;
			Button(">", 78f, 186f, 43f, () =>
			{
				page++;
				Render();
			}).interactable = (page + 1) * 4 < count;
		}
	}

	private void CycleIsland(int step)
	{
		int num = ((island != null) ? (islands.IndexOf(island) + 1) : 0);
		int num2 = islands.Count + 1;
		num = (num + step + num2) % num2;
		island = ((num == 0) ? null : islands[num - 1]);
		airportScroll = 0f;
		Render();
	}

	private void AirportDirectory()
	{
		title.rectTransform.sizeDelta = new Vector2(151f, 30f);
		title.text = island ?? "All airports";
		if (islands.Count == 0)
		{
			return;
		}
		Button("Previous island", -96f, 20f, 33f, () =>
		{
			CycleIsland(-1);
		}, "<");
		Button("Next island", 96f, 20f, 33f, () =>
		{
			CycleIsland(1);
		}, ">");
		List<Airport> list = ((island == null) ? airports : airports.FindAll((Airport a) => region[a] == island));
		float num = ((Active == null) ? 192 : 160);
		RectTransform rectTransform = InstrumentUi.Rect(panel, "Airport directory", new Vector2(0f, -39f), new Vector2(236f, num));
		rectTransform.pivot = new Vector2(0.5f, 1f);
		rows.Add(rectTransform.gameObject);
		RectTransform rectTransform2 = InstrumentUi.Rect(rectTransform, "Airport list", new Vector2(-5f, 0f), new Vector2(224f, num));
		rectTransform2.pivot = new Vector2(0.5f, 1f);
		rectTransform2.gameObject.AddComponent<RectMask2D>();
		rectTransform2.gameObject.AddComponent<Image>().color = Color.clear;
		RectTransform rectTransform3 = InstrumentUi.Rect(rectTransform2, "Airports", Vector2.zero, new Vector2(224f, (float)list.Count * 32f));
		rectTransform3.pivot = new Vector2(0.5f, 1f);
		ScrollRect scroll = rectTransform2.gameObject.AddComponent<ScrollRect>();
		scroll.viewport = rectTransform2;
		scroll.content = rectTransform3;
		scroll.horizontal = false;
		scroll.movementType = ScrollRect.MovementType.Clamped;
		scroll.scrollSensitivity = 32f;
		if (rectTransform3.rect.height > num)
		{
			RectTransform rectTransform4 = InstrumentUi.Rect(rectTransform, "Airport scrollbar", new Vector2(112f, 0f), new Vector2(7f, num));
			rectTransform4.pivot = new Vector2(0.5f, 1f);
			rectTransform4.gameObject.AddComponent<Image>().color = new Color32(169, 171, 175, byte.MaxValue);
			RectTransform rectTransform5 = InstrumentUi.Rect(rectTransform4, "Airport scroll handle", Vector2.zero, Vector2.zero);
			rectTransform5.anchorMin = Vector2.zero;
			rectTransform5.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform5.offsetMax = Vector2.zero);
			rectTransform5.offsetMin = offsetMin;
			Image image = rectTransform5.gameObject.AddComponent<Image>();
			image.color = new Color32(82, 85, 90, byte.MaxValue);
			Scrollbar scrollbar = rectTransform4.gameObject.AddComponent<Scrollbar>();
			scrollbar.direction = Scrollbar.Direction.BottomToTop;
			scrollbar.targetGraphic = image;
			scrollbar.handleRect = rectTransform5;
			scrollbar.navigation = new Navigation
			{
				mode = Navigation.Mode.None
			};
			scroll.verticalScrollbar = scrollbar;
		}
		for (int num2 = 0; num2 < list.Count; num2++)
		{
			Airport item = list[num2];
			string text = ApproachZones.ChartLabel(item, catalogue);
			string text2 = ((island == null) ? (item.airportName + " / " + region[item]) : item.airportName);
			string caption = ((text == null) ? text2 : (text2 + "  |  " + text));
			Button(item.airportName, 0f, 16f + (float)num2 * 32f, 222f, () =>
			{
				airportScroll = 1f - scroll.verticalNormalizedPosition;
				runwayTerrain.Clear();
				airport = item;
				page = 0;
				Render();
			}, caption, rectTransform3).gameObject.AddComponent<AirportListFocus>().Scroll = scroll;
		}
		scroll.verticalNormalizedPosition = 1f - airportScroll;
	}

	private void Render()
	{
		foreach (GameObject row in rows)
		{
			if ((bool)row)
			{
				row.SetActive(value: false);
				UnityEngine.Object.Destroy(row);
			}
		}
		rows.Clear();
		armedNote = null;
		bool flag = selected != null && Active == null && !manage && !advanced && search == null;
		string text = ((selected != null && selected.IsRunway) ? TerrainHint(TerrainFor(selected)) : "");
		float num = ((text == "") ? 164 : 185);
		bool flag2 = manage && (Active != null || armed != null) && !advanced && search == null;
		Vector2 vector = new Vector2(256f, flag ? (num + 24f) : ((float)((flag2 || advanced) ? 322 : 286)));
		if (panel.sizeDelta != vector)
		{
			panel.sizeDelta = vector;
			Position();
		}
		status.gameObject.SetActive(!flag);
		title.rectTransform.sizeDelta = new Vector2(236f, 30f);
		TMP_Text tMP_Text = title;
		string text2;
		if (message != "")
		{
			text2 = message;
		}
		else if (selected != null)
		{
			text2 = selected.Runway;
		}
		else
		{
			text2 = ((airport != null) ? airport.airportName : (island ?? "Islands"));
		}
		tMP_Text.text = text2;
		if (search != null)
		{
			title.text = "Checking climb-out";
			bool climbing = climbV2 != null;
			Button("Cancel", 0f, 104f, 150f, () =>
			{
				if (climbing)
				{
					v2NoClimb = true;
					message = "Climb canceled";
					nextReadout = 0f;
				}
				Render();
			});
			return;
		}
		if (advanced)
		{
			title.text = "Advanced guidance";
			bool only = Plugin.Instance.InstrumentApproaches.Value;
			Button(only ? "Instruments only: on" : "Instruments only: off", 0f, 68f, 228f, () =>
			{
				Plugin.Instance.InstrumentApproaches.Value = !only;
				Render();
			}, null, null, primary: false, only);
			ConfigEntry<bool> clearBoxes = Plugin.Instance.ClearWeatherBoxes;
			bool show = clearBoxes.Value && !only;
			Button(show ? "Clear-weather boxes: on" : "Clear-weather boxes: off", 0f, 106f, 228f, () =>
			{
				clearBoxes.Value = !show;
				if (!show)
				{
					Plugin.Instance.InstrumentApproaches.Value = false;
				}
				Render();
			}, null, null, primary: false, show);
			ConfigEntry<bool> automatic = Plugin.Instance.MissionApproaches;
			Button(automatic.Value ? "Mission approaches: on" : "Mission approaches: off", 0f, 144f, 228f, () =>
			{
				automatic.Value = !automatic.Value;
				missionPoll = 0f;
				missionHandled = false;
				Render();
			}, null, null, primary: false, automatic.Value);
			Button(UsingV2 ? "Planner: V2" : "Planner: original", 0f, 182f, 228f, () =>
			{
				ResetMission();
				Clear();
				Plugin.Instance.UseApproachV2.Value = !UsingV2;
				Render();
			}, null, null, primary: false, UsingV2);
			ConfigEntry<bool> scoring = Plugin.Instance.LandingScoring;
			Button(scoring.Value ? "Landing scoring: on" : "Landing scoring: off", 0f, 220f, 228f, () =>
			{
				scoring.Value = !scoring.Value;
				Plugin.Instance.Landings.Reset();
				Render();
			}, null, null, primary: false, scoring.Value);
			Button("Back", 0f, 273f, 99f, () =>
			{
				advanced = false;
				Render();
			});
			return;
		}
		if (!flag)
		{
			Button("Advanced guidance", 0f, flag2 ? 298 : 264, 228f, () =>
			{
				advanced = true;
				Render();
			});
		}
		if (flag2)
		{
			FlightHud hud = Plugin.Instance.Hud;
			Button(hud.ApproachGpsOpen ? "Hide GPS" : "Show GPS", 0f, 250f, 228f, () =>
			{
				hud.ToggleApproachGps();
				Toggle();
			});
		}
		if (manage && Active != null)
		{
			title.text = Active.Name + " / " + Active.Runway;
			if (V2Runway && (v2NoClimb || v2Climb))
			{
				Button("Rearm " + Active.Runway, 0f, 55f, 228f, () =>
				{
					Arm(Active, LandingEntry.Automatic);
				});
			}
			else
			{
				Button("Go around", 0f, 55f, 228f, StartReturnSearch);
			}
			Button("Change approach", 0f, 96f, 228f, RequestApproachChange).interactable = alternatePlan == null;
			Button("Clear", 0f, 137f, 228f, () =>
			{
				missionHandled = true;
				Clear();
				Toggle();
			});
			Button("Choose runway", -58f, 178f, 112f, ChooseRunway);
			Button("View map", 58f, 178f, 112f, ShowApproachOnMap);
			if (message != "")
			{
				title.text = message;
			}
			return;
		}
		if (manage && armed != null)
		{
			title.text = armed.Name + " / " + armed.Runway;
			armedNote = InstrumentUi.Text(panel, font, "Approach armed", new Vector2(0f, -54f), new Vector2(226f, 22f), 15f, ArmedNote());
			rows.Add(armedNote.gameObject);
			Button("Change approach", 0f, 96f, 228f, RequestApproachChange).interactable = alternatePlan == null;
			Button("Cancel approach", 0f, 135f, 228f, () =>
			{
				missionHandled = true;
				Clear();
				Toggle();
			});
			Button("Choose runway", -58f, 174f, 112f, ChooseRunway);
			Button("View map", 58f, 174f, 112f, ShowApproachOnMap);
			return;
		}
		if (selected != null)
		{
			if (selected.IsRunway)
			{
				if (selected.Training && message == "")
				{
					title.text = selected.Runway + "  /  Training";
				}
				if (approachOptions)
				{
					title.text = "Approach options";
					Button("Straight in", 0f, 55f, 228f, () =>
					{
						Arm(selected, LandingEntry.StraightIn);
					});
					Button("Join final", 0f, 90f, 228f, () =>
					{
						Arm(selected, LandingEntry.JoinFinal);
					});
				}
				else
				{
					Button("Prepare landing", 0f, 55f, 228f, () =>
					{
						Arm(selected, LandingEntry.Automatic);
					}, null, null, primary: true);
					Button("Approach options", 0f, 90f, 228f, () =>
					{
						approachOptions = true;
						Render();
					});
				}
				if (text != "")
				{
					TMP_Text tMP_Text2 = InstrumentUi.Text(panel, font, "Runway terrain warning", new Vector2(0f, -151f), new Vector2(230f, 22f), 13f, text);
					tMP_Text2.color = new Color32(98, 56, 16, byte.MaxValue);
					rows.Add(tMP_Text2.gameObject);
				}
			}
			else
			{
				Button("Prepare landing", 0f, 55f, 228f, () =>
				{
					Arm(selected, LandingEntry.Automatic);
				}, null, null, primary: true);
				RectTransform parent = panel;
				TMP_FontAsset tMP_FontAsset = font;
				Vector2 pos = new Vector2(0f, -99f);
				Vector2 size = new Vector2(226f, 22f);
				string text3;
				if (selected.Kind == LandingKind.Helipad)
				{
					text3 = "Helicopter or VTOL";
				}
				else
				{
					text3 = ((selected.Size.y > 0f) ? "High visual handoff" : "Visual landing area");
				}
				TMP_Text tMP_Text3 = InstrumentUi.Text(parent, tMP_FontAsset, "Visual handoff", pos, size, 14f, text3);
				rows.Add(tMP_Text3.gameObject);
			}
			Button("View approach on map", 0f, 123f, 228f, ShowApproachOnMap);
		}
		else if (airport == null)
		{
			AirportDirectory();
		}
		else
		{
			List<ArrivalEnd> ends = new List<ArrivalEnd>();
			foreach (ArrivalEnd item2 in catalogue)
			{
				if (item2.Airport == airport)
				{
					ends.Add(item2);
				}
			}
			PlaneContainer instance = Singleton<PlaneContainer>.Instance;
			ArrivalEnd recommended = (instance ? RunwayAdvice.Recommend(ends, instance.transform.position, Plugin.Instance.Model.WindAt(airport.position, 20f), TerrainFor) : null);
			if (ends.Count > 0 && ends[0].IsRunway)
			{
				ends.Add(ends[0].VisualArrival());
			}
			if (ends.Count == 0)
			{
				TMP_Text tMP_Text4 = InstrumentUi.Text(panel, font, "Runway availability", new Vector2(0f, -107f), new Vector2(224f, 25f), 15f, "No runway approach");
				rows.Add(tMP_Text4.gameObject);
			}
			DirectoryPage(ends.Count + 1, (int i, int y) =>
			{
				if (i == ends.Count)
				{
					Button("View on map", 0f, y, 228f, () =>
					{
						if (SandboxMapView.ShowAirport(airport))
						{
							Toggle();
						}
					});
				}
				else
				{
					ArrivalEnd item = ends[i];
					string text4 = item.Runway;
					List<ArrivalEnd> list = ends.FindAll((ArrivalEnd e) => e.Runway == item.Runway);
					if (item.IsRunway && list.Count > 1)
					{
						list.Sort((ArrivalEnd a, ArrivalEnd b) => Vector3.Dot(a.Threshold, item.Right).CompareTo(Vector3.Dot(b.Threshold, item.Right)));
						int num2 = list.IndexOf(item);
						text4 += ((num2 == 0) ? " L" : ((num2 == list.Count - 1) ? " R" : " C"));
					}
					string text5 = text4;
					if (item == recommended)
					{
						text5 += "  /  Recommended";
					}
					else if (item.IsRunway && TerrainFor(item) == RunwayTerrain.Limited)
					{
						text5 += "  /  Steep entry likely";
					}
					else if (item.BeginnerRunway)
					{
						text5 += "  /  Easiest";
					}
					Button(text4, 0f, y, 228f, () =>
					{
						ClearSelection();
						selected = item;
						selectedPlan = new ArrivalPlanning(item, LandingEntry.Automatic);
						approachOptions = false;
						page = 0;
						message = "";
						Render();
					}, text5);
				}
			});
		}
		if (airport != null || Active != null || armed != null)
		{
			Button("Back", 0f, flag ? num : ((float)((airport == null) ? 229 : 186)), (airport == null) ? 66 : 99, () =>
			{
				if (approachOptions)
				{
					approachOptions = false;
				}
				else if (selected != null)
				{
					ClearSelection();
					page = 0;
				}
				else if (airport != null)
				{
					airport = null;
					page = 0;
				}
				else
				{
					manage = true;
				}
				message = "";
				Render();
			});
		}
		if (Active != null)
		{
			bool flag3 = airport == null;
			Button("Go around", flag3 ? (-79) : (-58), 229f, flag3 ? 79 : 111, StartReturnSearch);
			Button("Clear", flag3 ? 79 : 58, 229f, flag3 ? 79 : 111, () =>
			{
				missionHandled = true;
				Clear();
				Toggle();
			});
		}
	}

	private RunwayTerrain TerrainFor(ArrivalEnd end)
	{
		if (runwayTerrain.TryGetValue(end, out var value))
		{
			return value;
		}
		value = RunwayAdvice.Survey(end, NavigationSurface.Height);
		if (value != RunwayTerrain.Unknown)
		{
			runwayTerrain.Add(end, value);
		}
		return value;
	}

	private static string TerrainHint(RunwayTerrain terrain)
	{
		return terrain switch
		{
			RunwayTerrain.Limited => "Terrain limits final. Expect a steep entry.", 
			RunwayTerrain.Constrained => "Terrain may require a steep descent", 
			_ => "", 
		};
	}

	private string ArmedNote()
	{
		string text = (armed.IsRunway ? ArrivalRouteInfo.Notice(armedPlan.Join.Path, armedPlan.Join.Gate) : "");
		if (!(text != ""))
		{
			return armedPlan.JoinStatus;
		}
		return text;
	}

	private ArrivalEnd FindReciprocal(ArrivalEnd end)
	{
		if (!end.IsRunway || catalogue == null)
		{
			return null;
		}
		Vector3 vector = end.Threshold + end.Forward * end.Size.y;
		foreach (ArrivalEnd item in catalogue)
		{
			if (item.Airport == end.Airport && (item.Threshold - vector).sqrMagnitude < 4f && Vector3.Dot(item.Forward, end.Forward) < -0.99f)
			{
				return item;
			}
		}
		return null;
	}

	private void ShowApproachOnMap()
	{
		if (SandboxMapView.ShowApproach() && open)
		{
			Toggle();
		}
	}

	private void Arm(ArrivalEnd end, LandingEntry entry)
	{
		ArrivalPlanning arrivalPlanning = ((selectedPlan?.End == end && selectedPlan.Entry == entry) ? selectedPlan : new ArrivalPlanning(end, entry));
		if (selectedPlan == arrivalPlanning)
		{
			selectedPlan = null;
		}
		ArmPlan(arrivalPlanning, alternate: false);
	}

	private void ArmPlan(ArrivalPlanning plan, bool alternate)
	{
		ArrivalEnd end = plan.End;
		Clear();
		CancelMissionSearch();
		armedPlan = plan;
		if (open)
		{
			Toggle();
		}
		confirmationTitle.text = end.Name + " " + end.Runway + " selected";
		string approachGpsShortcutLabel = Plugin.Instance.ApproachGpsShortcutLabel;
		TMP_Text tMP_Text = confirmationDetail;
		string text;
		if (alternate)
		{
			text = "Alternate route selected";
		}
		else
		{
			text = ((approachGpsShortcutLabel.Length == 0) ? "Follow the compass diamond after takeoff." : ("Follow compass  |  " + approachGpsShortcutLabel + " opens GPS"));
		}
		tMP_Text.text = text;
		confirmationUntil = Time.unscaledTime + 5f;
		confirmation.gameObject.SetActive(value: true);
	}

	private static Vector3 GroundVelocity(PlaneContainer plane)
	{
		Rigidbody component = plane.GetComponent<Rigidbody>();
		if (!component)
		{
			return Vector3.zero;
		}
		return component.linearVelocity;
	}

	private static Vector3 ClimbHeading(PlaneContainer plane)
	{
		Vector3 vector = Vector3.ProjectOnPlane(GroundVelocity(plane), Vector3.up);
		if (!(vector.sqrMagnitude > 4f))
		{
			return Vector3.ProjectOnPlane(plane.Forward, Vector3.up).normalized;
		}
		return vector.normalized;
	}

	private void StartReturnSearch()
	{
		if (Active == null || !Singleton<PlaneContainer>.Instance)
		{
			return;
		}
		CancelApproachChange();
		if (V2Runway)
		{
			PlaneContainer instance = Singleton<PlaneContainer>.Instance;
			if (!instance.IsGrounded())
			{
				CancelSearch();
				Route = null;
				finalCaptured = false;
				v2Climb = (v2NoClimb = false);
				nextReadout = 0f;
				if (open)
				{
					Toggle();
				}
				searchingEnd = Active;
				goAroundCue.gameObject.SetActive(value: false);
				CueLayout(65f, showBearing: false, showDeviation: false);
				SetCue("Go around / " + Active.Runway, "Checking climb corridor", "Final guidance cleared");
				climbV2 = new ApproachPlannerV2.Request();
				float magnitude = Vector3.ProjectOnPlane(GroundVelocity(instance), Vector3.up).magnitude;
				search = ApproachPlannerV2.Missed(instance.transform.position, ClimbHeading(instance), magnitude, NavigationSurface.Height, climbV2).GetEnumerator();
			}
		}
		else
		{
			returnRetries = 0;
			BeginReturn(Singleton<PlaneContainer>.Instance);
		}
	}

	private void BeginReturn(PlaneContainer plane)
	{
		searchingEnd = Active;
		returnArrival = ReturnPath.RecoveryLeg(Active, arrival);
		float magnitude = Vector3.ProjectOnPlane(GroundVelocity(plane), Vector3.up).magnitude;
		search = ReturnPath.Search(Active, returnArrival, plane.transform.position, ClimbHeading(plane), NavigationSurface.Height, magnitude).GetEnumerator();
		message = "";
		Render();
	}

	private void ContinueSearch(Vector3 plane)
	{
		if (Active != searchingEnd)
		{
			CancelSearch();
			if (open)
			{
				Render();
			}
			return;
		}
		if (climbV2 != null)
		{
			ContinueClimb(plane);
			return;
		}
		long timestamp = Stopwatch.GetTimestamp();
		do
		{
			if (!search.MoveNext())
			{
				CancelSearch();
				message = "No compact climb-out found";
				Render();
				break;
			}
			List<ArrivalGate> current = search.Current;
			if (current == null)
			{
				continue;
			}
			PlaneContainer instance = Singleton<PlaneContainer>.Instance;
			if (!ReturnPath.CanJoin(plane, ClimbHeading(instance), current[0], NavigationSurface.Height))
			{
				CancelSearch();
				if (returnRetries++ < 2)
				{
					BeginReturn(instance);
					break;
				}
				message = "Climb path changed. Try again";
				Render();
			}
			else
			{
				SetRoute(current, plane, current.Count - returnArrival.Count);
				Toggle();
			}
			break;
		}
		while ((double)(Stopwatch.GetTimestamp() - timestamp) < (double)Stopwatch.Frequency * 0.003);
	}

	private void ContinueClimb(Vector3 position)
	{
		long timestamp = Stopwatch.GetTimestamp();
		do
		{
			if (!search.MoveNext())
			{
				CancelSearch();
				v2NoClimb = true;
				message = "Climb guidance unavailable";
				if (open)
				{
					Render();
				}
				break;
			}
			List<ArrivalGate> current = search.Current;
			if (current == null)
			{
				continue;
			}
			if (!NavigationSurface.ClearSight(position, current[0].Point))
			{
				CancelSearch();
				v2NoClimb = true;
				message = "Climb guidance unavailable";
				if (open)
				{
					Render();
				}
			}
			else
			{
				CancelSearch();
				SetRoute(current, position, current.Count);
				v2Climb = true;
				if (open)
				{
					Render();
				}
			}
			break;
		}
		while ((float)(Stopwatch.GetTimestamp() - timestamp) < (float)Stopwatch.Frequency * 0.00055f);
	}

	private void CancelSearch()
	{
		if (search != null)
		{
			message = "";
		}
		search?.Dispose();
		search = null;
		searchingEnd = null;
		returnArrival = null;
		climbV2 = null;
	}

	private void RemoveView()
	{
		if (climbV2 == null)
		{
			CancelSearch();
		}
		if ((bool)root)
		{
			UnityEngine.Object.Destroy(root.gameObject);
		}
		root = null;
		canvas = null;
		open = false;
		rows.Clear();
	}

	private void Reset()
	{
		if ((bool)root)
		{
			RemoveView();
		}
		ResetMission();
		Clear();
		aircraftOwner = null;
		catalogue = null;
		airports.Clear();
		region.Clear();
		islands.Clear();
		island = null;
		airport = null;
		selected = null;
		browsed = false;
		airportScroll = 0f;
	}

	public void Dispose()
	{
		Reset();
	}

	private void RequestApproachChange()
	{
		if (alternatePlan != null)
		{
			return;
		}
		ArrivalEnd arrivalEnd = Active ?? armed;
		if (arrivalEnd == null)
		{
			return;
		}
		CancelApproachChange();
		alternateFrom = arrivalEnd;
		if (CurrentApproachPath != null)
		{
			alternateEnds.Enqueue(arrivalEnd);
		}
		ArrivalEnd arrivalEnd2 = FindReciprocal(arrivalEnd);
		if (arrivalEnd2 != null)
		{
			alternateEnds.Enqueue(arrivalEnd2);
		}
		if (arrivalEnd.Airport != null && catalogue != null)
		{
			foreach (ArrivalEnd item in catalogue)
			{
				if (item != arrivalEnd && item != arrivalEnd2 && item.IsRunway && item.Airport == arrivalEnd.Airport)
				{
					alternateEnds.Enqueue(item);
				}
			}
		}
		NextApproachCandidate();
		Render();
	}

	private void NextApproachCandidate()
	{
		alternatePlan?.Dispose();
		alternatePlan = null;
		if (alternateEnds.Count == 0)
		{
			alternateNotice = (alternateTerrainUnavailable ? "Alternate terrain unavailable" : "No clear alternate");
			return;
		}
		ArrivalEnd arrivalEnd = alternateEnds.Dequeue();
		alternatePlan = new ArrivalPlanning(arrivalEnd, LandingEntry.Automatic, (arrivalEnd == alternateFrom) ? CurrentApproachPath : null);
		alternateNotice = "Checking alternate routes";
	}

	private void StepApproachChange(Vector3 position, Vector3 velocity, bool grounded)
	{
		if (alternatePlan == null)
		{
			return;
		}
		if ((Active ?? armed) != alternateFrom)
		{
			CancelApproachChange();
			return;
		}
		float magnitude = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
		bool changed = alternatePlan.Step(plannerV2, UsingV2, magnitude, canCapture: false, position);
		alternatePlan.UpdatePreview(position, velocity, grounded, changed);
		ArrivalJoin arrivalJoin = alternatePlan.Join;
		if (arrivalJoin.Path != null && alternatePlan.End == alternateFrom && ArrivalRouteInfo.SameCourse(CurrentApproachPath, CurrentApproachGate, arrivalJoin.Path, arrivalJoin.Gate))
		{
			alternatePlan.Paths.Remove(arrivalJoin.Path);
			alternatePlan.UpdatePreview(position, velocity, grounded, changed: true);
		}
		else if (arrivalJoin.Path != null)
		{
			ArrivalPlanning arrivalPlanning = alternatePlan;
			alternatePlan = null;
			arrivalPlanning.KeepRoute(arrivalJoin.Path);
			ArmPlan(arrivalPlanning, alternate: true);
		}
		else if (alternatePlan.Finished)
		{
			alternateTerrainUnavailable |= alternatePlan.Status == ApproachPlannerV2.Availability.TerrainUnavailable;
			NextApproachCandidate();
			if (open && manage)
			{
				Render();
			}
		}
	}

	private void CancelApproachChange()
	{
		alternatePlan?.Dispose();
		alternatePlan = null;
		alternateEnds.Clear();
		alternateFrom = null;
		alternateTerrainUnavailable = false;
		alternateNotice = "";
	}

	private void ChooseRunway()
	{
		CancelApproachChange();
		manage = false;
		airport = (Active ?? armed)?.Airport;
		if (airport != null && region.TryGetValue(airport, out var value))
		{
			island = value;
		}
		ClearSelection();
		page = 0;
		Render();
	}
}
