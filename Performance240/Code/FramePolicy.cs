namespace Aviassembly.Performance240;

internal sealed class FramePolicy
{
	private double elapsed;

	private int frames;

	private int slowFrames;

	private int slowWindows;

	internal int Level { get; private set; }

	internal bool Observe(double seconds, int target)
	{
		elapsed += seconds;
		frames++;
		if (seconds > 1.08 / (double)target)
		{
			slowFrames++;
		}
		if (elapsed < 1.0)
		{
			return false;
		}
		slowWindows = ((slowFrames * 4 >= frames) ? (slowWindows + 1) : 0);
		if (slowWindows >= 3)
		{
			if (Level < 2)
			{
				Level++;
			}
			slowWindows = 0;
		}
		elapsed = 0.0;
		frames = (slowFrames = 0);
		return true;
	}

	internal void ClearWindow()
	{
		elapsed = 0.0;
		frames = (slowFrames = (slowWindows = 0));
	}

	internal void Reset()
	{
		ClearWindow();
		Level = 0;
	}
}
