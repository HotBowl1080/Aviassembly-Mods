using System;
using System.Globalization;

namespace Aviassembly.Performance240;

internal sealed class FlightBenchmark
{
	private readonly int[] bins = new int[2001];

	private int count;

	private int withinBudget;

	private int target;

	private double elapsed;

	private double worst;

	private bool recording;

	internal void Start(int targetFps)
	{
		target = targetFps;
		count = (withinBudget = 0);
		elapsed = (worst = 0.0);
		Array.Clear(bins, 0, bins.Length);
		recording = true;
	}

	internal bool Cancel()
	{
		bool result = recording;
		recording = false;
		return result;
	}

	internal bool Collect(double seconds)
	{
		if (!recording || seconds <= 0.0)
		{
			return false;
		}
		count++;
		elapsed += seconds;
		worst = Math.Max(worst, seconds);
		if (seconds <= 1.0 / (double)target)
		{
			withinBudget++;
		}
		int num = (int)Math.Min(2000.0, Math.Ceiling(seconds * 20000.0));
		bins[num]++;
		if (elapsed < 30.0)
		{
			return false;
		}
		recording = false;
		return true;
	}

	internal string Report()
	{
		int num = (int)Math.Ceiling((double)count * 0.99);
		int i;
		for (i = 0; i < bins.Length - 1; i++)
		{
			if ((num -= bins[i]) <= 0)
			{
				break;
			}
		}
		string text = ((i == 2000) ? ">99.95" : ((double)i / 20.0).ToString("F2", CultureInfo.InvariantCulture));
		return string.Format(CultureInfo.InvariantCulture, "Benchmark | {0:F1}s | {1:F1} average FPS | P99 frame time {2} ms | worst {3:F2} ms | {4:F1}% within {5:F3} ms ({6} FPS target)", elapsed, (double)count / elapsed, text, worst * 1000.0, 100.0 * (double)withinBudget / (double)count, 1000.0 / (double)target, target);
	}
}
