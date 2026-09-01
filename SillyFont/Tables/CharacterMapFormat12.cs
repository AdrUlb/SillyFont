using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SillyUtil;

namespace SillyFont.Tables;

internal sealed class CharacterMapFormat12 : ICharacterMapFormat<CharacterMapFormat12>
{
	// This implementation makes use of SoA using the following layout (ranges exclusive):
	//  endCharCodes:	[ .. count ]
	//  startCharCodes:	[ count .. count * 2 ]
	//  startGlyphIds:	[ count * 2 .. ]
	// This layout should:
	//  - make binary search as fast as possible (this is the densest possible representation, for cache locality, as the actual search only uses endCharCodes)
	// The record count and all offset logic uses nuint to avoid possible integer extension overhead
	private readonly uint[] _data;
	private readonly nuint _recordCount;

	private CharacterMapFormat12(uint[] data, nuint recordCount)
	{
		_data = data;

		// Start char codes, end char codes, start glyph IDs
		_recordCount = recordCount;
	}

	public static CharacterMapFormat12 Parse(ref SpanReader reader)
	{
		// Language code, only used with the Macintosh platform which at this time is not supported
		reader.ReadUInt32BigEndian();

		var count = (nuint)reader.ReadUInt32BigEndian();

		if (count * 3 > int.MaxValue)
			throw new OutOfMemoryException();

		// startCharCode, endCharCode, startGlyphId
		var data = GC.AllocateUninitializedArray<uint>((int)(count * 3));
		ref var endCharCodes = ref MemoryMarshal.GetArrayDataReference(data);
		ref var startCharCodes = ref Unsafe.Add(ref endCharCodes, count);
		ref var startGlyphIds = ref Unsafe.Add(ref startCharCodes, count);

		var srcBytes = reader.ReadBytes(data.Length * sizeof(uint));
		ref var srcBytesRef = ref MemoryMarshal.GetReference(srcBytes);

		for (nuint i = 0; i < count; i++)
		{
			var entryOffset = i * (3 * sizeof(uint));
			Unsafe.Add(ref startCharCodes, i) = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcBytesRef, entryOffset)); // startCharCode
			Unsafe.Add(ref endCharCodes, i) = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcBytesRef, entryOffset + sizeof(uint))); // endCharCode
			Unsafe.Add(ref startGlyphIds, i) = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcBytesRef, entryOffset + (sizeof(uint) << 1))); // startGlyphId
		}

		if (BitConverter.IsLittleEndian)
			BinaryPrimitives.ReverseEndianness(data.AsSpan(), data.AsSpan());

		return new(data, count);
	}


	public uint GetGlyphIndexForCodepoint(uint codepoint)
	{
		var count = _recordCount;

		if (count == 0)
			return 0;

		nuint first = 0;

		ref var endCharCodes = ref MemoryMarshal.GetArrayDataReference(_data);
		ref var startCharCodes = ref Unsafe.Add(ref endCharCodes, _recordCount);

		if (codepoint < startCharCodes) // Codepoint is smaller than the lowest mapped character, bail early
			return 0;

		// Keep halfing the search space until we find the lowest interval where endCharCode >= codepoint
		while (count > 0)
		{
			var step = count >>> 1;
			var midI = first + step;

			var endCharCode = Unsafe.Add(ref endCharCodes, midI);

			if (endCharCode < codepoint)
			{
				first = midI + 1;
				count -= step + 1;
			}
			else
			{
				count = step;
			}
		}

		if (first >= _recordCount)
			return 0;

		var startCharCode = Unsafe.Add(ref startCharCodes, first);

		if (codepoint < startCharCode) // The lowest record where endCharCode >= codepoint does not match startCharCode <= codepoint
			return 0;

		ref var startGlyphIds = ref Unsafe.Add(ref startCharCodes, _recordCount);
		var startGlyphId = Unsafe.Add(ref startGlyphIds, first);

		return codepoint - startCharCode + startGlyphId;
	}
}
