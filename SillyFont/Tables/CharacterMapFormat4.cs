using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SillyUtil;

namespace SillyFont.Tables;

internal sealed class CharacterMapFormat4 : ICharacterMapFormat<CharacterMapFormat4>
{
	// ushort[segCount] endCode,
	// ushort[1] reserved,
	// ushort[segCount] startCode,
	// ushort[segCount] idDelta,
	// ushort[segCount] idRangeOffset
	// ushort[..] glyphIndices
	private readonly ushort[] _data;
	private readonly nuint _segCount;
	private readonly nuint _glyphIndicesOffsetMax;

	private CharacterMapFormat4(ushort[] data, nuint segCount)
	{
		_data = data;
		_segCount = segCount;
		_glyphIndicesOffsetMax = (nuint)data.Length - (segCount * 3 + 1) - 1;
	}

	public static CharacterMapFormat4 Parse(ref SpanReader reader)
	{
		// Language code, only used with the Macintosh platform which at this time is not supported
		reader.ReadUInt16BigEndian();

		var segCountX2 = reader.ReadUInt16BigEndian();
		// Ignore searchRange, entrySelector, rangeShift, prefer deriving independently
		reader.ReadUInt16BigEndian();
		reader.ReadUInt16BigEndian();
		reader.ReadUInt16BigEndian();

		var segCount = (nuint)segCountX2 >>> 1;

		var dataShorts = reader.Span.Length / 2;

		if ((nuint)dataShorts < segCount * 4 + 1)
			throw new EndOfStreamException();

		var data = GC.AllocateUninitializedArray<ushort>(dataShorts);

		reader.ReadBytes(data.Length * 2).CopyTo(MemoryMarshal.AsBytes(data.AsSpan()));

		if (BitConverter.IsLittleEndian)
			BinaryPrimitives.ReverseEndianness(data.AsSpan(), data.AsSpan());

		return new(data, segCount);
	}

	public uint GetGlyphIndexForCodepoint(uint codepoint)
	{
		if (codepoint > ushort.MaxValue)
			return 0;

		ref var endCodes = ref MemoryMarshal.GetArrayDataReference(_data);
		ref var startCodes = ref Unsafe.Add(ref endCodes, _segCount + 1);
		ref var idDeltas = ref Unsafe.Add(ref startCodes, _segCount);
		ref var idRangeOffsets = ref Unsafe.Add(ref idDeltas, _segCount);

		// To use these arrays, it is necessary to search for the first endCode that is greater than or equal to the character code to be mapped.
		var index = FindEncodeIndex(ref endCodes);

		if (index >= _segCount)
			return 0;

		// If the corresponding startCode is less than or equal to the character code, then use the corresponding idDelta and idRangeOffset to map the character code to the glyph index.
		// Otherwise, the missing character glyph is returned.
		var startCode = Unsafe.Add(ref startCodes, index);

		if (startCode > codepoint)
			return 0;

		// All idDelta[i] arithmetic is modulo 65536
		ushort glyphIndex;

		if (Unsafe.Add(ref idRangeOffsets, index) == 0)
		{
			glyphIndex = (ushort)unchecked(Unsafe.Add(ref idDeltas, index) + codepoint);
		}
		else
		{
			// According to the TrueType docs the address of a glyph is given by the following equation:
			//   glyphIndex = *(&idRangeOffset[i] + idRangeOffset[i] / 2 + (c - startCode[i]))
			// This is the same as
			//   glyphIndex = idRangeOffset[i + idRangeOffset[i] / 2 + (c - startCode[i])]
			var offset = index + ((nuint)Unsafe.Add(ref idRangeOffsets, index) >>> 1) + (codepoint - startCode);

			// Avoid out-of-bounds read
			if (offset > _glyphIndicesOffsetMax)
				return 0;

			glyphIndex = Unsafe.Add(ref idRangeOffsets, offset);

			// Once the glyph indexing operation is complete, the glyph ID at the indicated address is checked. If it's not 0 (that is, if it's not the missing glyph), the value is added to idDelta[i] to get the actual glyph ID to use.
			if (glyphIndex != 0)
			{
				unchecked
				{
					glyphIndex += Unsafe.Add(ref idDeltas, index);
				}
			}
		}

		return glyphIndex;

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		nuint FindEncodeIndex(ref ushort endCodes)
		{
			var count = _segCount;

			if (count == 0)
				return 0;

			nuint first = 0;

			while (count > 0)
			{
				var step = count >>> 1;
				var midI = first + step;

				var endCode = Unsafe.Add(ref endCodes, midI);

				if (endCode < codepoint)
				{
					first = midI + 1;
					count -= step + 1;
				}
				else
				{
					count = step;
				}
			}

			return first;
		}
	}
}
