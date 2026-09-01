using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using SillyFont.Tables;
using SillyUtil.Extensions;

namespace SillyFont;

public readonly record struct FontMetrics(short Ascent, short Descent, short LineGap, ushort MaxAdvanceWidth);

public sealed class Font
{
	public Names Names { get; }
	public FontMetrics Metrics { get; }

	private readonly IReadOnlyList<HorizontalMetric> _horizontalMetrics;
	private readonly CharacterToGlyphMappingTable _characterToGlyphMappingTable;
	private readonly IReadOnlyList<uint> _glyphOffsetsById;

	private Font(
		FontHeaderTable fontHeaderTable,
		FontNamesTable fontNamesTable,
		MaximumProfileTable maximumProfileTable,
		HorizontalHeaderTable horizontalHeaderTable,
		HorizontalMetricsTable horizontalMetricsTable,
		CharacterToGlyphMappingTable characterToGlyphMappingTable,
		GlyphDataLocationTable glyphDataLocation,
		GlyphOutlineTable glyphOutline
	)

	{
		Names = fontNamesTable.ToNames();

		Metrics = new(
			Ascent: horizontalHeaderTable.Ascent,
			Descent: horizontalHeaderTable.Descent,
			LineGap: horizontalHeaderTable.LineGap,
			MaxAdvanceWidth: horizontalHeaderTable.AdvanceWidthMax
		);

		_horizontalMetrics = horizontalMetricsTable.Entries;
		_characterToGlyphMappingTable = characterToGlyphMappingTable;
		_glyphOffsetsById = glyphDataLocation.Offsets;
	}

	public uint GetGlyphIndex(uint codepoint)
	{
		return _characterToGlyphMappingTable.GetGlyphIndexForCodepoint(codepoint);
	}

	public static Font FromStream(Stream stream)
	{
		if (!stream.CanRead)
			throw new NotSupportedException("Stream must be readable.");

		if (!stream.CanSeek)
			throw new NotSupportedException("Stream must be seekable.");

		var fontStart = stream.Position;
		var fontStream = stream.SubStream(fontStart, stream.Length - fontStart);
		long fontLength;

		FontHeaderTable fontHeaderTable;
		FontNamesTable fontNamesTable;
		MaximumProfileTable maximumProfileTable;
		HorizontalHeaderTable horizontalHeaderTable;
		HorizontalMetricsTable horizontalMetricsTable;
		CharacterToGlyphMappingTable characterToGlyphMappingTable;
		GlyphDataLocationTable glyphDataLocationTable;
		GlyphOutlineTable glyphOutlineTable;

		using (var tableDirectory = new TableDirectory(fontStream, out fontLength))
		{
			//tableDirectory.ValidateChecksums();

			var isTrueType = tableDirectory.ScalerType is 0x74727565 or 0x00010000;

			if (!isTrueType)
				throw new NotSupportedException("Font is not a TrueType Font.");

			using (var s = tableDirectory.CreateTableStream(FontHeaderTable.Tag))
				fontHeaderTable = FontHeaderTable.Parse(s);

			using (var s = tableDirectory.CreateTableStream(FontNamesTable.Tag))
				fontNamesTable = FontNamesTable.Parse(s);

			using (var s = tableDirectory.CreateTableStream(MaximumProfileTable.Tag))
				maximumProfileTable = MaximumProfileTable.Parse(s);

			using (var s = tableDirectory.CreateTableStream(HorizontalHeaderTable.Tag))
				horizontalHeaderTable = HorizontalHeaderTable.Parse(s);

			using (var s = tableDirectory.CreateTableStream(HorizontalMetricsTable.Tag))
				horizontalMetricsTable = HorizontalMetricsTable.Parse(s, maximumProfileTable, horizontalHeaderTable);

			using (var s = tableDirectory.CreateTableStream(CharacterToGlyphMappingTable.Tag))
				characterToGlyphMappingTable = CharacterToGlyphMappingTable.Parse(s);

			using (var s = tableDirectory.CreateTableStream(GlyphDataLocationTable.Tag))
				glyphDataLocationTable = GlyphDataLocationTable.Parse(s, fontHeaderTable, maximumProfileTable);

			using (var s = tableDirectory.CreateTableStream(GlyphOutlineTable.Tag))
				glyphOutlineTable = GlyphOutlineTable.Parse(s);
		}

		stream.Position = fontStart + fontLength;

		return new(
			fontHeaderTable,
			fontNamesTable,
			maximumProfileTable,
			horizontalHeaderTable,
			horizontalMetricsTable,
			characterToGlyphMappingTable,
			glyphDataLocationTable,
			glyphOutlineTable
		);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Font FromFile(string filePath)
	{
		using var fs = File.OpenRead(filePath);
		return FromStream(fs);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Font FromBytes(ReadOnlySpan<byte> bytes)
	{
		unsafe
		{
			fixed (byte* b = bytes)
			{
				using var stream = new UnmanagedMemoryStream(b, bytes.Length, bytes.Length, FileAccess.Read);
				return FromStream(stream);
			}
		}
	}
}
