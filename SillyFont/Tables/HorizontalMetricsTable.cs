using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using SillyUtil;
using SillyUtil.Extensions;

namespace SillyFont.Tables;

internal readonly record struct HorizontalMetricsTable(IReadOnlyList<HorizontalMetric> Entries)
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("hmtx"u8);

	internal static HorizontalMetricsTable Parse(Stream stream, MaximumProfileTable maximumProfile, HorizontalHeaderTable horizontalHeader)
	{
		if (horizontalHeader.NumOfLongHorMetrics < 1 || horizontalHeader.NumOfLongHorMetrics > maximumProfile.NumGlyphs)
			throw new InvalidDataException("Invalid number of long horizontal metrics.");

		var entries = GC.AllocateUninitializedArray<HorizontalMetric>(maximumProfile.NumGlyphs);

		ushort advanceWidth = 0;

		using var buffer = ArrayPool<byte>.Shared.Lease(
			horizontalHeader.NumOfLongHorMetrics * Marshal.SizeOf<HorizontalMetric>() +
			(maximumProfile.NumGlyphs - horizontalHeader.NumOfLongHorMetrics) * sizeof(short)
		);

		stream.ReadExactly(buffer.Span);
		var reader = new SpanReader(buffer.Span);

		for (var i = 0; i < horizontalHeader.NumOfLongHorMetrics; i++)
		{
			advanceWidth = reader.ReadUInt16BigEndian();
			var leftSideBearing = reader.ReadInt16BigEndian();

			entries[i] = new(advanceWidth, leftSideBearing);
		}

		for (var i = horizontalHeader.NumOfLongHorMetrics; i < maximumProfile.NumGlyphs; i++)
		{
			var leftSideBearing = reader.ReadInt16BigEndian();
			entries[i] = new(advanceWidth, leftSideBearing);
		}

		return new(entries);
	}
}
