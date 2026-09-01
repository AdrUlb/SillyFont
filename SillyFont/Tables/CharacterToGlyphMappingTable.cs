using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SillyUtil;
using SillyUtil.Extensions;
using ZLinq;

namespace SillyFont.Tables;

internal sealed class CharacterToGlyphMappingTable
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("cmap"u8);

	private enum PlatformId : ushort
	{
		Unicode = 0,
		Macintosh = 1,
		Windows = 3
	}

	private enum UnicodePlatformSpecificId : ushort
	{
		Version10Semantics = 0,
		Version11Semantics = 1,
		Iso10646Semantics = 2,
		Unicode20OrLaterSemanticsBmpOnly = 3,
		Unicode20OrLaterSemantics = 4,
		UnicodeVariationSequences = 5,
		UnicodeFullRepertoire = 6
	}

	private enum WindowsPlatformSpecificId : ushort
	{
		Symbol = 0,
		UnicodeBmp = 1,
		ShiftJis = 2,
		Prc = 3,
		Big5 = 4,
		Wansung = 5,
		Johab = 6,
		UnicodeFull = 10
	}

	private const uint _quickLookupTableSize = 256;

	[InlineArray((int)_quickLookupTableSize)]
	private struct QuickLookupTable
	{
		private uint _element0;

		public readonly uint GetUnsafe(uint index) => Unsafe.Add(ref Unsafe.AsRef(in this)._element0, index);

		public void SetUnsafe(uint index, uint value) => Unsafe.Add(ref _element0, index) = value;
	}

	private readonly record struct EncodingRecord(PlatformId PlatformId, ushort PlatformSpecificId, uint Offset);
	private readonly ICharacterMapFormat _format;
	private readonly QuickLookupTable _quickLookupTable;

	private CharacterToGlyphMappingTable(ICharacterMapFormat format)
	{
		_format = format;

		for (var i = 0U; i < _quickLookupTableSize; i++)
			_quickLookupTable.SetUnsafe(i, format.GetGlyphIndexForCodepoint(i));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public uint GetGlyphIndexForCodepoint(uint codepoint) => codepoint < _quickLookupTableSize
		? _quickLookupTable.GetUnsafe(codepoint)
		: _format.GetGlyphIndexForCodepoint(codepoint);

	internal static CharacterToGlyphMappingTable Parse(Stream stream)
	{
		var version = stream.ReadUInt16BigEndian();

		if (version != 0)
			throw new NotSupportedException("Unsupported version in Character to Glyph Mapping Table.");

		var count = stream.ReadUInt16BigEndian();

		using var encodingRecords = ArrayPool<EncodingRecord>.Shared.Lease(count);

		using (var buffer = ArrayPool<byte>.Shared.Lease(count * Marshal.SizeOf<EncodingRecord>()))
		{
			stream.ReadExactly(buffer.Span);
			var reader = new SpanReader(buffer.Span);

			for (var i = 0; i < count; i++)
			{
				var platformId = (PlatformId)reader.ReadUInt16BigEndian();
				var platformSpecificId = reader.ReadUInt16BigEndian();
				var offset = reader.ReadUInt32BigEndian();
				encodingRecords.Span[i] = new(platformId, platformSpecificId, offset);
			}
		}

		ICharacterMapFormat? format = null;

		foreach (var (_, _, offset) in encodingRecords.Span.AsValueEnumerable().OrderBy(GetRecordPriority))
		{
			stream.Position = offset;
			var formatId = stream.ReadUInt16BigEndian();

			switch (formatId)
			{
				case 4:
				{
					var length = stream.ReadUInt16BigEndian();
					format = ParseFormat<CharacterMapFormat4>(stream, offset, length);
					break;
				}
				case 12:
				{
					stream.Seek(2, SeekOrigin.Current); // Reserved, set to 0
					var length = stream.ReadInt32BigEndian();
					format = ParseFormat<CharacterMapFormat12>(stream, offset, length);
					break;
				}
				default:
					continue;
			}

			break;
		}

		if (format == null)
			throw new NotSupportedException("Font does not contain a supported character map.");

		return new(format);
	}

	private static T ParseFormat<T>(Stream stream, uint offset, int length) where T : ICharacterMapFormat<T>
	{
		using var buffer = ArrayPool<byte>.Shared.Lease(length - (int)(stream.Position - offset));
		stream.ReadExactly(buffer.Span);
		var reader = new SpanReader(buffer.Span);
		return T.Parse(ref reader);
	}

	private static int GetRecordPriority(EncodingRecord record) => (record.PlatformId, record.PlatformSpecificId) switch
	{
		// Unicode Full
		(PlatformId.Windows, (ushort)WindowsPlatformSpecificId.UnicodeFull) => 0,
		(PlatformId.Unicode, (ushort)UnicodePlatformSpecificId.Unicode20OrLaterSemantics) => 0,
		(PlatformId.Unicode, (ushort)UnicodePlatformSpecificId.UnicodeFullRepertoire) => 1,

		// Unicode BMP
		(PlatformId.Windows, (ushort)WindowsPlatformSpecificId.UnicodeBmp) => 2,
		(PlatformId.Unicode, (ushort)UnicodePlatformSpecificId.Unicode20OrLaterSemanticsBmpOnly) => 3,
		(PlatformId.Unicode, (ushort)UnicodePlatformSpecificId.Iso10646Semantics) => 4,
		// NOTE: certain codepoints do not align with modern Unicode, this is therefore technically "broken" but it's not worth the effort to remap these characters
		(PlatformId.Unicode, (ushort)UnicodePlatformSpecificId.Version11Semantics) => 5,
		(PlatformId.Unicode, (ushort)UnicodePlatformSpecificId.Version10Semantics) => 6,

		(PlatformId.Windows, (ushort)WindowsPlatformSpecificId.Symbol) => 7,

		_ => int.MaxValue,
	};
}
