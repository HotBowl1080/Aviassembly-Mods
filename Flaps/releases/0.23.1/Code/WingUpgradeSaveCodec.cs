using System.Collections.Generic;
using System.IO;

internal static class WingUpgradeSaveCodec
{
	internal struct Record
	{
		internal int partIndex;

		internal int wingIndex;

		internal byte wingType;

		internal float basePrice;

		internal WingUpgradeOptions options;
	}

	private const ulong Magic = 3544408014130793542uL;

	private const int Version = 1;

	private const int RecordSize = 14;

	private const int MaxRecords = 100000;

	private static void Validate(Record record, HashSet<string> seen)
	{
		if (record.partIndex < 0 || record.wingIndex < 0 || !WingFlapIds.IsValid(record.wingType) || record.options == WingUpgradeOptions.None || (record.options & ~(WingUpgradeOptions.Flaps | WingUpgradeOptions.Spoilers)) != 0 || (record.wingType != 1 && (record.options & WingUpgradeOptions.Spoilers) != 0) || !WingUpgradeEconomy.Finite(record.basePrice) || record.basePrice < 0f || !WingUpgradeEconomy.Finite(WingUpgradeEconomy.TotalPrice(record.basePrice, record.options)) || !seen.Add(record.partIndex + ":" + record.wingIndex))
		{
			throw new InvalidDataException("Invalid Flap Mod upgrade record");
		}
	}

	internal static void Append(Stream destination, IList<Record> records)
	{
		if (records.Count == 0)
		{
			return;
		}
		if (records.Count > 100000)
		{
			throw new InvalidDataException("Too many upgrade records");
		}
		HashSet<string> seen = new HashSet<string>();
		using MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write(1);
		binaryWriter.Write(records.Count);
		foreach (Record record in records)
		{
			Validate(record, seen);
			binaryWriter.Write(record.partIndex);
			binaryWriter.Write(record.wingIndex);
			binaryWriter.Write(record.wingType);
			binaryWriter.Write(record.basePrice);
			binaryWriter.Write((byte)record.options);
		}
		binaryWriter.Flush();
		destination.Position = destination.Length;
		memoryStream.Position = 0L;
		memoryStream.CopyTo(destination);
		BinaryWriter binaryWriter2 = new BinaryWriter(destination);
		binaryWriter2.Write((int)memoryStream.Length);
		binaryWriter2.Write(3544408014130793542uL);
		binaryWriter2.Flush();
	}

	internal static bool TryRead(Stream source, out List<Record> records)
	{
		records = new List<Record>();
		if (!source.CanRead || !source.CanSeek || source.Length < 12)
		{
			return false;
		}
		long position = source.Position;
		try
		{
			source.Position = source.Length - 12;
			BinaryReader binaryReader = new BinaryReader(source);
			int num = binaryReader.ReadInt32();
			if (binaryReader.ReadUInt64() != 3544408014130793542L)
			{
				return false;
			}
			if (num < 8 || num > 1400008 || num > source.Length - 12)
			{
				throw new InvalidDataException("Invalid Flap Mod extension length");
			}
			source.Position = source.Length - 12 - num;
			if (binaryReader.ReadInt32() != 1)
			{
				throw new InvalidDataException("Unsupported Flap Mod save version");
			}
			int num2 = binaryReader.ReadInt32();
			if (num2 < 0 || num2 > 100000 || num != 8 + num2 * 14)
			{
				throw new InvalidDataException("Invalid Flap Mod record count");
			}
			HashSet<string> seen = new HashSet<string>();
			for (int i = 0; i < num2; i++)
			{
				Record record = new Record
				{
					partIndex = binaryReader.ReadInt32(),
					wingIndex = binaryReader.ReadInt32(),
					wingType = binaryReader.ReadByte(),
					basePrice = binaryReader.ReadSingle(),
					options = (WingUpgradeOptions)binaryReader.ReadByte()
				};
				Validate(record, seen);
				records.Add(record);
			}
			return true;
		}
		finally
		{
			source.Position = position;
		}
	}
}
