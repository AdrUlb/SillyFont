using System.Buffers;
using System.Buffers.Binary;
using SillyUtil;
using SillyUtil.Extensions;

namespace SillyFont.Tables;

internal readonly record struct HorizontalHeaderTable(
	short Ascent,
	short Descent,
	short LineGap,
	ushort AdvanceWidthMax,
	short MinLeftSideBearing,
	short MinRightSideBearing,
	short XMaxExtent,
	short CaretSlopeRise,
	short CaretSlopeRun,
	short CaretOffset,
	ushort NumOfLongHorMetrics
)
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("hhea"u8);

	internal static HorizontalHeaderTable Parse(Stream stream)
	{
		var version = Fixed32.FromRaw(stream.ReadInt32BigEndian());

		if (version != Fixed32.FromRaw(0x00010000)) // Version 1.0
			throw new NotSupportedException("Unsupported version in Horizontal Header Table.");

		using var buffer = ArrayPool<byte>.Shared.Lease(16 * sizeof(ushort));
		stream.ReadExactly(buffer.Span);
		var reader = new SpanReader(buffer.Span);

		var ascent = reader.ReadInt16BigEndian();
		var descent = reader.ReadInt16BigEndian();
		var lineGap = reader.ReadInt16BigEndian();
		var advanceWidthMax = reader.ReadUInt16BigEndian();
		var minLeftSideBearing = reader.ReadInt16BigEndian();
		var minRightSideBearing = reader.ReadInt16BigEndian();
		var xMaxExtent = reader.ReadInt16BigEndian();
		var caretSlopeRise = reader.ReadInt16BigEndian();
		var caretSlopeRun = reader.ReadInt16BigEndian();
		var caretOffset = reader.ReadInt16BigEndian();

		reader.ReadInt16BigEndian();
		reader.ReadInt16BigEndian();
		reader.ReadInt16BigEndian();
		reader.ReadInt16BigEndian();

		var metricDataFormat = reader.ReadInt16BigEndian();

		if (metricDataFormat != 0)
			throw new NotSupportedException("Unsupported metric data format in 'hhea' table.");

		var numOfLongHorMetrics = reader.ReadUInt16BigEndian();

		return new(
			Ascent: ascent,
			Descent: descent,
			LineGap: lineGap,
			AdvanceWidthMax: advanceWidthMax,
			MinLeftSideBearing: minLeftSideBearing,
			MinRightSideBearing: minRightSideBearing,
			XMaxExtent: xMaxExtent,
			CaretSlopeRise: caretSlopeRise,
			CaretSlopeRun: caretSlopeRun,
			CaretOffset: caretOffset,
			NumOfLongHorMetrics: numOfLongHorMetrics
		);
	}
}
