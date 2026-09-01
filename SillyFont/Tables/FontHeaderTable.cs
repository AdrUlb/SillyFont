using System.Buffers;
using System.Buffers.Binary;
using SillyUtil;
using SillyUtil.Extensions;

namespace SillyFont.Tables;

internal enum FontDirectionHint : short
{
	MixedDirectional = 0,
	StronglyLeftToRight = 1,
	StronglyLeftToRightAndNeutrals = 2,
	StronglyRightToLeft = -1,
	StronglyRightToLeftAndNeutrals = -2
}

internal enum IndexToLocFormat : short
{
	// NOTE: Should another format be added here, make sure to add a case for it in IndexToLocationTable.cs
	Short = 0,
	Long = 1
}

internal readonly record struct FontHeaderTable(
	Fixed32 FontRevision,
	bool BaselineAtY0,
	bool LeftSidebearingAtX0,
	bool ScaledPointSizeAndActualPointSizeDiffer,
	bool UseIntegerScaling,
	bool InstructionsMayAlterAdvanceWidth,
	bool VerticalBaselineAtX0,
	bool LosslesslyTransformed,
	bool FontConverted,
	bool ClearTypeOptimized,
	bool GenericSymbolsForCodepointRanges,

	// Range from 64 to 16384
	ushort UnitsPerEm,
	DateTime Created,
	DateTime Modified,

	// Universal maximums/minimums for all glyph bounding boxes
	short XMin,
	short YMin,
	short XMax,
	short YMax,

	// Mac Style
	bool IsBold,
	bool IsItalic,
	bool IsUnderline,
	bool IsOutline,
	bool IsShadow,
	bool IsCondensed,
	bool IsExtended,

	// According to TrueType docs "smallest readoable size in pixels"
	ushort LowestRecPpem,
	FontDirectionHint FontDirectionHint,
	IndexToLocFormat IndexToLocFormat
)
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("head"u8);

	private static readonly DateTime _longDateTimeEpoch = new DateTime(1904, 1, 1, 0, 0, 0, DateTimeKind.Utc);

	internal static FontHeaderTable Parse(Stream stream)
	{
		var version = Fixed32.FromRaw(stream.ReadInt32BigEndian());

		if (version != Fixed32.FromRaw(0x00010000)) // Version 1.0
			throw new NotSupportedException("Unsupported version in Font Header Table.");

		using var buffer = ArrayPool<byte>.Shared.Lease(50, false);
		stream.ReadExactly(buffer.Span);
		var reader = new SpanReader(buffer.Span);

		var fontRevision = Fixed32.FromRaw(reader.ReadInt32BigEndian());
		var checksumAdjust = reader.ReadInt32BigEndian();
		_ = checksumAdjust;

		var magicNumber = reader.ReadInt32BigEndian();

		if (magicNumber != 0x5F0F3CF5)
			throw new InvalidDataException("Invalid magic number in header table.");

		var flags = reader.ReadUInt16BigEndian();
		var baselineAtY0 = flags.GetBit(0);
		var leftSidebearingAtX0 = flags.GetBit(1);
		var scaledPointSizeAndActualPointSizeDiffer = flags.GetBit(2);
		var useIntegerScaling = flags.GetBit(3);
		var instructionsMayAlterAdvanceWidth = flags.GetBit(4);
		var verticalBaselineAtX0 = flags.GetBit(5);
		var losslesslyTransformed = flags.GetBit(11);
		var fontConverted = flags.GetBit(12);
		var clearTypeOptimized = flags.GetBit(13);
		var genericSymbolsForCodepointRanges = flags.GetBit(14);

		var unitsPerEm = reader.ReadUInt16BigEndian();

		var created = _longDateTimeEpoch.AddSeconds(reader.ReadInt64BigEndian());
		var modified = _longDateTimeEpoch.AddSeconds(reader.ReadInt64BigEndian());

		var xMin = reader.ReadInt16BigEndian();
		var yMin = reader.ReadInt16BigEndian();
		var xMax = reader.ReadInt16BigEndian();
		var yMax = reader.ReadInt16BigEndian();

		var macStyle = reader.ReadUInt16BigEndian();
		var isBold = macStyle.GetBit(0);
		var isItalic = macStyle.GetBit(1);
		var isUnderline = macStyle.GetBit(2);
		var isOutline = macStyle.GetBit(3);
		var isShadow = macStyle.GetBit(4);
		var isCondensed = macStyle.GetBit(5);
		var isExtended = macStyle.GetBit(6);

		var lowestRecPpem = reader.ReadUInt16BigEndian();
		var fontDirectionHint = (FontDirectionHint)reader.ReadInt16BigEndian();
		var indexToLocFormat = (IndexToLocFormat)reader.ReadInt16BigEndian();

		var glyphDataFormat = reader.ReadInt16BigEndian();

		if (glyphDataFormat != 0)
			throw new NotSupportedException("Unsupported glyph data format in 'head' table.");

		return new(
			FontRevision: fontRevision,
			BaselineAtY0: baselineAtY0,
			LeftSidebearingAtX0: leftSidebearingAtX0,
			ScaledPointSizeAndActualPointSizeDiffer: scaledPointSizeAndActualPointSizeDiffer,
			UseIntegerScaling: useIntegerScaling,
			InstructionsMayAlterAdvanceWidth: instructionsMayAlterAdvanceWidth,
			VerticalBaselineAtX0: verticalBaselineAtX0,
			LosslesslyTransformed: losslesslyTransformed,
			FontConverted: fontConverted,
			ClearTypeOptimized: clearTypeOptimized,
			GenericSymbolsForCodepointRanges: genericSymbolsForCodepointRanges,
			UnitsPerEm: unitsPerEm,
			Created: created,
			Modified: modified,
			XMin: xMin,
			YMin: yMin,
			XMax: xMax,
			YMax: yMax,
			IsBold: isBold,
			IsItalic: isItalic,
			IsUnderline: isUnderline,
			IsOutline: isOutline,
			IsShadow: isShadow,
			IsCondensed: isCondensed,
			IsExtended: isExtended,
			LowestRecPpem: lowestRecPpem,
			FontDirectionHint: fontDirectionHint,
			IndexToLocFormat: indexToLocFormat
		);
	}
}
