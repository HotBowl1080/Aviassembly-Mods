using UnityEngine;

namespace Aviassembly.Atmosphere;

internal sealed class LandingCycle
{
	private bool sawSupport;

	private bool landed;

	private bool pending;

	private float airborneTime;

	private float lowest;

	private float highest;

	private float supportTime;

	internal bool Armed { get; private set; }

	internal LandingStep Advance(bool supported, float altitude, float seconds)
	{
		if (!supported)
		{
			if (airborneTime == 0f)
			{
				lowest = (highest = altitude);
			}
			lowest = Mathf.Min(lowest, altitude);
			highest = Mathf.Max(highest, altitude);
			airborneTime += seconds;
			if ((!sawSupport && airborneTime >= 1.2f) || airborneTime >= 5f || (airborneTime >= (landed ? 2f : 1.2f) && highest - lowest >= (landed ? 10f : 5f)))
			{
				Armed = true;
			}
			if (airborneTime >= 2.25f)
			{
				pending = false;
			}
			supportTime = 0f;
			return LandingStep.None;
		}
		sawSupport = true;
		airborneTime = 0f;
		if (!Armed)
		{
			return LandingStep.None;
		}
		supportTime += seconds;
		if (!pending)
		{
			pending = true;
			return LandingStep.Capture;
		}
		if (supportTime < 0.18f)
		{
			return LandingStep.None;
		}
		landed = true;
		Armed = (pending = false);
		return LandingStep.Confirm;
	}
}
