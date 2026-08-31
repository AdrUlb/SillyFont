using System.Runtime.CompilerServices;
using SillyUtil.Extensions;

namespace SillyFont;

public readonly record struct FontMetrics(short Ascent, short Descent, short LineGap, ushort MaxAdvanceWidth);

public sealed class Font
{
	public Names Names { get; }
	public FontMetrics Metrics { get; }

	private readonly IReadOnlyList<HorizontalMetric> _horizontalMetrics;
	private readonly CharacterMapTable _characterMap;

	private Font(HeaderTable header, NamesTable names, HorizontalHeaderTable horizontalHeader, HorizontalMetricsTable horizontalMetrics, CharacterMapTable characterMap)
	{
		Names = names.ToNames();

		Metrics = new(
			Ascent: horizontalHeader.Ascent,
			Descent: horizontalHeader.Descent,
			LineGap: horizontalHeader.LineGap,
			MaxAdvanceWidth: horizontalHeader.AdvanceWidthMax
		);

		_horizontalMetrics = horizontalMetrics.Entries;
		_characterMap = characterMap;
	}

	public uint GetGlyphIndex(uint codepoint)
	{
		return _characterMap.GetGlyphIndexForCodepoint(codepoint);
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

		HeaderTable header;
		NamesTable names;
		HorizontalHeaderTable horizontalHeader;
		HorizontalMetricsTable horizontalMetrics;
		CharacterMapTable characterMap;

		using (var tableDirectory = new TableDirectory(fontStream, out fontLength))
		{
			//tableDirectory.ValidateChecksums();

			var isTrueType = tableDirectory.ScalerType is 0x74727565 or 0x00010000;

			if (!isTrueType)
				throw new NotSupportedException("Font is not a TrueType Font.");

			using var headStream = tableDirectory.CreateTableStream("head");
			header = HeaderTable.Parse(headStream);

			using var nameStream = tableDirectory.CreateTableStream("name");
			names = NamesTable.Parse(nameStream);

			using var maxpStream = tableDirectory.CreateTableStream("maxp");
			var maximumParameters = MaximumParametersTable.Parse(maxpStream);

			using var hheaStream = tableDirectory.CreateTableStream("hhea");
			horizontalHeader = HorizontalHeaderTable.Parse(hheaStream);

			using var hmtxStream = tableDirectory.CreateTableStream("hmtx");
			horizontalMetrics = HorizontalMetricsTable.Parse(hmtxStream, maximumParameters, horizontalHeader);

			using var cmapStream = tableDirectory.CreateTableStream("cmap");
			characterMap = CharacterMapTable.Parse(cmapStream);

			using var locaStream = tableDirectory.CreateTableStream("loca");
			using var glyfStream = tableDirectory.CreateTableStream("glyf");

		}

		stream.Position = fontStart + fontLength;
		return new(header, names, horizontalHeader, horizontalMetrics, characterMap);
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
