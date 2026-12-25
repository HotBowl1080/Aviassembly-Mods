using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class ArrivalPlanning : IDisposable
{
	internal readonly ArrivalEnd End;

	internal readonly LandingEntry Entry;

	internal readonly List<List<ArrivalGate>> Paths = new List<List<ArrivalGate>>();

	private readonly List<ArrivalGate> excluded;

	private int? pinnedSide;

	private IEnumerator<List<ArrivalGate>> search;

	private ApproachPlannerV2.Availability v2Result;

	private string searchingPlanner;

	private int world = -1;

	private int searchCoverage;

	private int speedBand;

	private bool started;

	private bool triedCapture;

	private bool originalMissing;

	private float retryAt;

	private float nextPreview;

	private int previewCoverage = -1;

	private IEnumerator<(ArrivalJoin Join, ArrivalJoin.SurveyStatus Status, float? DepartureAltitude)> joinSearch;

	private ArrivalJoin.SurveyStatus joinStatus;

	private bool previewOnGround;

	internal ApproachPlannerV2.Availability Status { get; private set; }

	internal string RoutePlanner { get; private set; }

	internal ArrivalJoin Join { get; private set; }

	internal float? DepartureJoinAltitude { get; private set; }

	internal bool Finished
	{
		get
		{
			if (search == null && joinSearch == null)
			{
				if (!started)
				{
					return Status == ApproachPlannerV2.Availability.TerrainUnavailable;
				}
				return true;
			}
			return false;
		}
	}

	internal bool ShowAirportBearing
	{
		get
		{
			if (Paths.Count == 0)
			{
				return Status == ApproachPlannerV2.Availability.Checking;
			}
			return false;
		}
	}

	internal string JoinStatus
	{
		get
		{
			if (Join.Path == null)
			{
				if (Paths.Count <= 0)
				{
					if (Status != ApproachPlannerV2.Availability.TerrainBlocked)
					{
						if (Status != ApproachPlannerV2.Availability.TerrainUnavailable)
						{
							if (Status != ApproachPlannerV2.Availability.NoUsableRoute)
							{
								return "Checking terrain";
							}
							return "No route found";
						}
						return "Terrain unavailable";
					}
					return "Terrain on final";
				}
				return JoinProgress;
			}
			return "Join ready";
		}
	}

	private string JoinProgress
	{
		get
		{
			if (!DepartureJoinAltitude.HasValue)
			{
				if (joinStatus != ArrivalJoin.SurveyStatus.Checking)
				{
					if (joinStatus != ArrivalJoin.SurveyStatus.Blocked)
					{
						if (joinStatus != ArrivalJoin.SurveyStatus.Unavailable)
						{
							return "No join from here";
						}
						return "Join terrain unavailable";
					}
					return "Terrain blocks join";
				}
				return "Checking join corridor";
			}
			return "Climb before joining";
		}
	}

	private int? SearchSide
	{
		get
		{
			int? result = pinnedSide;
			if (!result.HasValue)
			{
				if (Entry != LandingEntry.Automatic)
				{
					return 0;
				}
				return null;
			}
			return result;
		}
	}

	internal bool CanRetry
	{
		get
		{
			if (Paths.Count == 0 && search == null)
			{
				return Status != ApproachPlannerV2.Availability.Checking;
			}
			return false;
		}
	}

	internal ArrivalPlanning(ArrivalEnd end, LandingEntry entry)
		: this(end, entry, null)
	{
	}

	internal ArrivalPlanning(ArrivalEnd end, LandingEntry entry, List<ArrivalGate> excluded)
	{
		End = end;
		Entry = entry;
		this.excluded = excluded;
	}

	internal bool Step(ApproachPlannerV2 planner, bool usingV2, float speed, bool canCapture, Vector3 aircraft)
	{
		int revision = NavigationSurface.Revision;
		bool flag = usingV2 && End.IsRunway;
		int num = ((!(speed < 50f)) ? ((speed < 85f) ? 1 : 2) : 0);
		bool flag2 = started && search == null && Paths.Count == 0 && searchCoverage != NavigationSurface.CoverageRevision && Time.unscaledTime >= retryAt;
		if (((world != revision) | flag2) || ((flag & canCapture) && !triedCapture && speedBand != num))
		{
			Dispose();
			world = revision;
			Status = ApproachPlannerV2.Availability.Checking;
		}
		triedCapture |= canCapture;
		if (!started)
		{
			if (Time.unscaledTime < retryAt)
			{
				return false;
			}
			if (!NavigationSurface.Available)
			{
				Status = ApproachPlannerV2.Availability.TerrainUnavailable;
				retryAt = Time.unscaledTime + 1f;
				return true;
			}
			started = true;
			speedBand = num;
			searchCoverage = NavigationSurface.CoverageRevision;
			originalMissing = false;
			v2Result = ApproachPlannerV2.Availability.Checking;
			Status = ApproachPlannerV2.Availability.Checking;
			search = SearchRoutes(planner, flag, speed, aircraft).GetEnumerator();
		}
		if (search == null)
		{
			return false;
		}
		long timestamp = Stopwatch.GetTimestamp();
		double num2 = (double)Stopwatch.Frequency * (flag ? 0.00055 : ((Paths.Count > 0 && !canCapture) ? 0.0008 : 0.003));
		do
		{
			if (!search.MoveNext())
			{
				search.Dispose();
				search = null;
				if (Paths.Count == 0)
				{
					Status = FailureStatus(v2Result, originalMissing, searchCoverage != NavigationSurface.CoverageRevision);
					retryAt = Time.unscaledTime + 2f;
					if (Status == ApproachPlannerV2.Availability.TerrainUnavailable)
					{
						started = false;
					}
				}
				return true;
			}
			List<ArrivalGate> current = search.Current;
			if (current != null && current.Count != 0 && !ArrivalRouteInfo.SameCourse(excluded, 0, current, 0))
			{
				Paths.Add(current);
				RoutePlanner = searchingPlanner;
				Status = ApproachPlannerV2.Availability.Ready;
				return true;
			}
		}
		while ((double)(Stopwatch.GetTimestamp() - timestamp) < num2);
		return false;
	}

	internal static ApproachPlannerV2.Availability FailureStatus(ApproachPlannerV2.Availability v2Status, bool originalMissing, bool coverageChanged)
	{
		if (!coverageChanged)
		{
			switch (v2Status)
			{
			case ApproachPlannerV2.Availability.TerrainUnavailable:
				break;
			case ApproachPlannerV2.Availability.TerrainBlocked:
				return v2Status;
			default:
				if (!originalMissing)
				{
					return ApproachPlannerV2.Availability.NoUsableRoute;
				}
				return ApproachPlannerV2.Availability.TerrainUnavailable;
			}
		}
		return ApproachPlannerV2.Availability.TerrainUnavailable;
	}

	private IEnumerable<List<ArrivalGate>> SearchRoutes(ApproachPlannerV2 planner, bool v2, float speed, Vector3 aircraft)
	{
		searchingPlanner = (v2 ? "V2" : "Original");
		IEnumerable<List<ArrivalGate>> enumerable = (v2 ? SearchV2(planner, speed, aircraft) : SearchOriginal(aircraft));
		foreach (List<ArrivalGate> item in enumerable)
		{
			yield return item;
		}
		if (Paths.Count > 0 || !End.IsRunway || (v2 && v2Result == ApproachPlannerV2.Availability.TerrainBlocked))
		{
			yield break;
		}
		searchingPlanner = (v2 ? "Original fallback" : "V2 fallback");
		IEnumerable<List<ArrivalGate>> enumerable2 = (v2 ? SearchOriginal(aircraft) : SearchV2(planner, speed, aircraft));
		foreach (List<ArrivalGate> item2 in enumerable2)
		{
			yield return item2;
		}
	}

	private IEnumerable<List<ArrivalGate>> SearchV2(ApproachPlannerV2 planner, float speed, Vector3 aircraft)
	{
		ApproachPlannerV2.Request request = new ApproachPlannerV2.Request();
		bool missing = false;
		foreach (List<ArrivalGate> item in ArrivalPath.SizeRoutes(End, planner.Search(End, SearchSide, speed, request), aircraft, Height, !SearchSide.HasValue || SearchSide.Value == 0))
		{
			yield return item;
		}
		v2Result = request.Status;
		if (v2Result == ApproachPlannerV2.Availability.Ready && Paths.Count == 0)
		{
			v2Result = (missing ? ApproachPlannerV2.Availability.TerrainUnavailable : ApproachPlannerV2.Availability.NoUsableRoute);
		}
		bool Height(Vector3 point, out float height)
		{
			bool flag = NavigationSurface.PreparedHeight(point, out height);
			missing |= !flag;
			return flag;
		}
	}

	private IEnumerable<List<ArrivalGate>> SearchOriginal(Vector3 aircraft)
	{
		int[] array;
		if (End.IsRunway)
		{
			array = ((!SearchSide.HasValue) ? new int[3] { 0, -1, 1 } : new int[1] { SearchSide.Value });
		}
		else
		{
			array = new int[1];
		}
		int[] array2 = array;
		foreach (int num in array2)
		{
			foreach (List<ArrivalGate> item in ArrivalPath.SizeRoutes(End, ArrivalPath.Search(End, num, RunwayGlide.Aim(End.Size.y), Height), aircraft, Height, num == 0))
			{
				yield return item;
			}
		}
		bool Height(Vector3 point, out float height)
		{
			bool flag = NavigationSurface.PreparedHeight(point, out height);
			originalMissing |= !flag;
			return flag;
		}
	}

	internal void KeepRoute(List<ArrivalGate> path)
	{
		search?.Dispose();
		search = null;
		Paths.Clear();
		Paths.Add(path);
		if (End.IsRunway)
		{
			float num = Vector3.Dot(path[0].Point - End.Threshold, End.Right);
			pinnedSide = ((!(Mathf.Abs(num) < 60f)) ? Math.Sign(num) : 0);
		}
	}

	internal void UpdatePreview(Vector3 position, Vector3 velocity, bool grounded, bool changed)
	{
		if (Paths.Count == 0)
		{
			ClearJoin();
			return;
		}
		int coverageRevision = NavigationSurface.CoverageRevision;
		bool flag = previewOnGround != grounded || previewCoverage != coverageRevision || (Join.Path != null && !Paths.Contains(Join.Path));
		if (flag)
		{
			ClearJoin();
		}
		previewOnGround = grounded;
		previewCoverage = coverageRevision;
		bool finalOnly = Entry == LandingEntry.JoinFinal;
		if (grounded)
		{
			if ((changed | flag) || Time.unscaledTime >= nextPreview)
			{
				Join = ArrivalJoin.Select(End, Paths, finalOnly, position, velocity, grounded: true, Join);
				joinStatus = ArrivalJoin.SurveyStatus.NoCourse;
				nextPreview = Time.unscaledTime + 0.65f;
			}
			return;
		}
		if (Join.TryContinue(position, out var next))
		{
			Join = next;
			return;
		}
		if (joinSearch == null)
		{
			if (!changed && !flag && Time.unscaledTime < nextPreview)
			{
				return;
			}
			ArrivalJoin prior = Join;
			if (prior.Connector != null)
			{
				Join = default;
			}
			joinSearch = SurveyJoin(finalOnly, position, velocity, prior).GetEnumerator();
			joinStatus = ArrivalJoin.SurveyStatus.Checking;
		}
		long timestamp = Stopwatch.GetTimestamp();
		while (joinSearch.MoveNext())
		{
			(ArrivalJoin, ArrivalJoin.SurveyStatus, float?) current = joinSearch.Current;
			if (current.Item2 != ArrivalJoin.SurveyStatus.Checking)
			{
				(Join, joinStatus, DepartureJoinAltitude) = current;
				break;
			}
			if ((double)(Stopwatch.GetTimestamp() - timestamp) > (double)Stopwatch.Frequency * 0.00055)
			{
				return;
			}
		}
		joinSearch.Dispose();
		joinSearch = null;
		nextPreview = Time.unscaledTime + 0.65f;
	}

	private IEnumerable<(ArrivalJoin Join, ArrivalJoin.SurveyStatus Status, float? DepartureAltitude)> SurveyJoin(bool finalOnly, Vector3 position, Vector3 velocity, ArrivalJoin prior)
	{
		float runwayHeight = 0f;
		foreach (var result in ArrivalJoin.Survey(End, Paths, finalOnly, position, velocity, prior, NavigationSurface.SurveySight))
		{
			if (result.Status == ArrivalJoin.SurveyStatus.Blocked && TryDepartureHeight(position, velocity, out runwayHeight))
			{
				break;
			}
			yield return (Join: result.Join, Status: result.Status, DepartureAltitude: null);
			if (result.Status != ArrivalJoin.SurveyStatus.Checking)
			{
				yield break;
			}
		}
		float higher = runwayHeight + Mathf.Ceil((position.y - runwayHeight + 10f) / 25f) * 25f;
		int band = 0;
		while (band < 2)
		{
			foreach (var item in ArrivalJoin.Survey(aircraft: new Vector3(position.x, higher, position.z), end: End, paths: Paths, finalOnly: finalOnly, velocity: velocity, previous: prior, sight: NavigationSurface.SurveySight))
			{
				if (item.Status == ArrivalJoin.SurveyStatus.Ready)
				{
					yield return (Join: default, Status: ArrivalJoin.SurveyStatus.Ready, DepartureAltitude: higher);
					yield break;
				}
				if (item.Status == ArrivalJoin.SurveyStatus.Checking)
				{
					yield return (Join: default, Status: ArrivalJoin.SurveyStatus.Checking, DepartureAltitude: null);
				}
			}
			band++;
			higher += 25f;
		}
		yield return (Join: default, Status: ArrivalJoin.SurveyStatus.Blocked, DepartureAltitude: null);
	}

	private bool TryDepartureHeight(Vector3 position, Vector3 velocity, out float height)
	{
		height = 0f;
		if (!End.IsRunway || velocity.y <= 1f)
		{
			return false;
		}
		Vector3 lhs = Vector3.ProjectOnPlane(velocity, Vector3.up);
		if (lhs.sqrMagnitude < 324f)
		{
			return false;
		}
		lhs.Normalize();
		foreach (ArrivalEnd runway in ApproachZones.Runways)
		{
			if (runway.Airport == End.Airport || Vector3.Dot(lhs, runway.Forward) < 0.8f)
			{
				continue;
			}
			Vector3 lhs2 = position - runway.Threshold;
			if (!(lhs2.y < 0f) && !(lhs2.y > 135f))
			{
				float num = Vector3.Dot(lhs2, runway.Forward) - runway.Size.y;
				if (!(num < 0f - runway.Size.y) && !(num > 480f) && !(Mathf.Abs(Vector3.Dot(lhs2, runway.Right)) > runway.Size.x * 0.5f + 75f))
				{
					height = runway.Threshold.y;
					return true;
				}
			}
		}
		return false;
	}

	private void ClearJoin()
	{
		joinSearch?.Dispose();
		joinSearch = null;
		Join = default;
		DepartureJoinAltitude = null;
		joinStatus = ArrivalJoin.SurveyStatus.NoCourse;
		nextPreview = 0f;
	}

	internal void Retry()
	{
		if (CanRetry)
		{
			Dispose();
			Status = ApproachPlannerV2.Availability.Checking;
		}
	}

	public void Dispose()
	{
		search?.Dispose();
		search = null;
		RoutePlanner = null;
		Paths.Clear();
		ClearJoin();
		started = (triedCapture = false);
		retryAt = 0f;
	}
}
