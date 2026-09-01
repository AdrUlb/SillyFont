using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using SillyUtil;
using SillyUtil.Extensions;

namespace SillyFont.Tables;

internal readonly record struct TableRecord(uint Checksum, uint Offset, uint Length);

internal sealed class TableDirectory : IDisposable
{
	private FrozenDictionary<uint, TableRecord> _records { get; }
	private readonly Stream _stream;

	public uint ScalerType { get; }

	internal TableDirectory(Stream stream, out long fontLength)
	{
		ushort numTables;

		using (var buffer = ArrayPool<byte>.Shared.Lease(12))
		{
			stream.ReadExactly(buffer.Span);
			var reader = new SpanReader(buffer.Span);

			ScalerType = reader.ReadUInt32BigEndian();
			numTables = reader.ReadUInt16BigEndian();
			var searchRange = reader.ReadUInt16BigEndian();
			var entrySelector = reader.ReadUInt16BigEndian();
			var rangeShift = reader.ReadUInt16BigEndian();

			_ = searchRange;
			_ = entrySelector;
			_ = rangeShift;
		}

		fontLength = 0L;

		var records = new Dictionary<uint, TableRecord>();

		using (var buffer = ArrayPool<byte>.Shared.Lease(16 * numTables))
		{
			stream.ReadExactly(buffer.Span);
			var reader = new SpanReader(buffer.Span);

			for (var i = 0; i < numTables; i++)
			{
				var tag = reader.ReadUInt32BigEndian();
				var checksum = reader.ReadUInt32BigEndian();
				var offset = reader.ReadUInt32BigEndian();
				var length = reader.ReadUInt32BigEndian();

				records.Add(tag, new(checksum, offset, length));
				fontLength = long.Max(offset + length, fontLength);
			}
		}

		fontLength = (fontLength + 3) / 4 * 4;

		_stream = stream.SubStream(0, fontLength);
		_records = records.ToFrozenDictionary();
	}

	void IDisposable.Dispose()
	{
		_stream.Dispose();
	}

	internal bool TryCreateTableStream(uint tag, [MaybeNullWhen(false)] out Stream tableStream)
	{
		if (!_records.TryGetValue(tag, out var record))
		{
			tableStream = null;
			return false;
		}

		tableStream = _stream.SubStream(record.Offset, (record.Length + 3) / 4 * 4);
		return true;
	}

	internal Stream CreateTableStream(uint tag) => TryCreateTableStream(tag, out var headStream)
		? headStream
		: throw new InvalidDataException($"TrueType Font does not contain a '{tag}' table.");

	public void ValidateChecksums()
	{
		var fileChecksum = CalculateChecksum(_stream);

		if (fileChecksum != 0xB1B0AFBA)
			throw new InvalidDataException("Invalid font file checksum.");

		foreach (var (tag, (checksum, offset, length)) in _records)
		{
			using var tableStream = _stream.SubStream(offset, (length + 3) / 4 * 4);
			tableStream.Position = 0;

			var calculatedChecksum = CalculateChecksum(tableStream);

			// The GENIUSES at Apple decided to stick a field used for the whole-file-checksum in the 'head' table
			//  instead of the global file header where it actually belongs so we need this hack
			if (tag == BinaryPrimitives.ReadUInt32BigEndian("head"u8))
			{
				_stream.Position = offset + 8;
				calculatedChecksum -= _stream.ReadUInt32BigEndian();
			}

			if (calculatedChecksum != checksum)
				throw new InvalidDataException($"Invalid '{tag}' table checksum.");

			_stream.Position = offset;
		}
	}

	private static uint CalculateChecksum(Stream tableStream)
	{
		var sum = 0U;

		if (tableStream.Length > int.MaxValue)
			throw new InvalidDataException($"Font table contains more than {int.MaxValue} bytes.");

		var count = (int)tableStream.Length / 4;

		using var buffer = ArrayPool<byte>.Shared.Lease(count * 4);
		tableStream.ReadExactly(buffer.Span);
		var reader = new SpanReader(buffer.Span);

		for (var i = 0; i < count; i++)
			sum += reader.ReadUInt32BigEndian();

		return sum;
	}
}
