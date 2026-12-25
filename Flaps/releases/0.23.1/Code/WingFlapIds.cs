using System;

internal static class WingFlapIds
{
	internal const byte BigWing = 1;

	internal const byte StraightWing = 2;

	private static readonly string[] Prefabs = new string[13]
	{
		"BigWing", "StraightWing", "SmallRecreationalWing", "GliderWing", "SmallJetWing", "ElectronWing", "DeltaWing02", "Wing", "DeltaWing01", "TailWing",
		"Tailwing02", "Tailwing03", "Tailwing04"
	};

	internal static byte Of(string name)
	{
		if (name.StartsWith("BigWing", StringComparison.Ordinal))
		{
			return 1;
		}
		if (name.StartsWith("StraightWing", StringComparison.Ordinal))
		{
			return 2;
		}
		int num = name.IndexOf('(');
		string value = ((num < 0) ? name : name.Substring(0, num).TrimEnd());
		return (byte)(Array.IndexOf(Prefabs, value) + 1);
	}

	internal static bool IsValid(byte id)
	{
		return id > 0 && id <= Prefabs.Length;
	}
}
