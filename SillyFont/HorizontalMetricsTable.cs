using System.Buffers;
using System.Runtime.InteropServices;
using SillyUtil;
using SillyUtil.Extensions;

namespace SillyFont;

internal readonly record struct HorizontalMetricsTable(IReadOnlyList<HorizontalMetric> Entries)
{
	internal static HorizontalMetricsTable Parse(Stream stream, MaximumParametersTable maximumParameters, HorizontalHeaderTable horizontalHeader)
	{
		if (horizontalHeader.NumOfLongHorMetrics < 1 || horizontalHeader.NumOfLongHorMetrics > maximumParameters.NumGlyphs)
			throw new InvalidDataException("Invalid number of long horizontal metrics.");

		var entries = GC.AllocateUninitializedArray<HorizontalMetric>(maximumParameters.NumGlyphs);

		ushort advanceWidth = 0;

		using var buffer = ArrayPool<byte>.Shared.Lease(
			horizontalHeader.NumOfLongHorMetrics * Marshal.SizeOf<HorizontalMetric>() +
			(maximumParameters.NumGlyphs - horizontalHeader.NumOfLongHorMetrics) * sizeof(short)
		);

		stream.ReadExactly(buffer.Span);
		var reader = new SpanReader(buffer.Span);

		for (var i = 0; i < horizontalHeader.NumOfLongHorMetrics; i++)
		{
			advanceWidth = reader.ReadUInt16BigEndian();
			var leftSideBearing = reader.ReadInt16BigEndian();

			entries[i] = new(advanceWidth, leftSideBearing);
		}

		for (var i = horizontalHeader.NumOfLongHorMetrics; i < maximumParameters.NumGlyphs; i++)
		{
			var leftSideBearing = reader.ReadInt16BigEndian();
			entries[i] = new(advanceWidth, leftSideBearing);
		}

		return new(entries);
	}
}
