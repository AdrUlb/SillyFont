using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace SillyFont.Tables;

internal readonly record struct GlyphDataLocationTable(IReadOnlyList<uint> Offsets)
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("loca"u8);

	private static readonly Vector256<byte> endiannessSwapMask256 = Vector256.Create<byte>(
		[1, 0, 3, 2, 5, 4, 7, 6, 9, 8, 11, 10, 13, 12, 15, 14, 17, 16, 19, 18, 21, 20, 23, 22, 25, 24, 27, 26, 29, 28, 31, 30]
	);

	private static readonly Vector128<byte> endiannessSwapMask128 = Vector128.Create<byte>(
		[1, 0, 3, 2, 5, 4, 7, 6, 9, 8, 11, 10, 13, 12, 15, 14]
	);

	public static GlyphDataLocationTable Parse(Stream stream, FontHeaderTable fontHeader, MaximumProfileTable maximumProfile)
	{
		var offsets = GC.AllocateUninitializedArray<uint>(maximumProfile.NumGlyphs + 1);

		switch (fontHeader.IndexToLocFormat)
		{
			case IndexToLocFormat.Short:
			{
				// We use the upper half of the destination offsets buffer as temporary storage for the unextended data
				// This avoids the need to allocate a temporary buffer while ensuring only values that have already been processed are overwritten
				var buffer = MemoryMarshal.AsBytes(offsets.AsSpan())[(offsets.Length * 2)..];
				stream.ReadExactly(buffer);
				ReadShort(buffer, offsets);
				break;
			}
			case IndexToLocFormat.Long:
			{
				stream.ReadExactly(MemoryMarshal.AsBytes(offsets.AsSpan()));

				if (BitConverter.IsLittleEndian)
					BinaryPrimitives.ReverseEndianness(offsets.AsSpan(), offsets.AsSpan());

				break;
			}
			default:
				throw new UnreachableException();
		}

		return new(offsets);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void ReadShort(ReadOnlySpan<byte> source, Span<uint> destination)
	{
		ref var sourceRef = ref MemoryMarshal.GetReference(source);
		ref var destRef = ref MemoryMarshal.GetReference(destination);

		var vec256UShortCount = (nuint)Vector256<ushort>.Count;
		var vec256UIntCount = (nuint)Vector256<uint>.Count;

		var vec128UShortCount = (nuint)Vector128<ushort>.Count;
		var vec128UIntCount = (nuint)Vector128<uint>.Count;

		var count = (nuint)source.Length / sizeof(ushort);

		nuint i = 0;

		if (Vector256.IsHardwareAccelerated && count >= vec256UShortCount) // If AVX2 SIMD is suppported and enough data is present
		{
			var end = count - (count % vec256UShortCount);

			for (; i < end; i += vec256UShortCount)
			{
				// Load 32 bytes (16 shorts)
				var vec = Vector256.LoadUnsafe(ref sourceRef, i * 2);

				// Swap endianness, if required
				if (BitConverter.IsLittleEndian)
					vec = Vector256.Shuffle(vec, endiannessSwapMask256);

				// Zero-extend into 32-bit values
				var (lower, upper) = Vector256.Widen(vec.AsUInt16());

				// Multiply by 2
				lower = Vector256.ShiftLeft(lower, 1);
				upper = Vector256.ShiftLeft(upper, 1);

				// Store
				lower.StoreUnsafe(ref destRef, i);
				upper.StoreUnsafe(ref destRef, i + vec256UIntCount);
			}
		}

		if (Vector128.IsHardwareAccelerated && count - i >= vec128UShortCount) // If SSE SIMD is suppported and enough data is present
		{
			var end = count - (count % vec128UShortCount);

			for (; i < end; i += vec128UShortCount)
			{
				// Load 16 bytes (8 shorts)
				var vec = Vector128.LoadUnsafe(ref sourceRef, i * 2);

				// Swap endianness, if required
				if (BitConverter.IsLittleEndian)
					vec = Vector128.Shuffle(vec, endiannessSwapMask128);

				// Zero-extend into 32-bit values
				var (lower, upper) = Vector128.Widen(vec.AsUInt16());

				// Multiply by 2
				lower = Vector128.ShiftLeft(lower, 1);
				upper = Vector128.ShiftLeft(upper, 1);

				// Store
				lower.StoreUnsafe(ref destRef, i);
				upper.StoreUnsafe(ref destRef, i + vec128UIntCount);
			}
		}

		// Fallback for remaining data
		for (; i < count; i++)
		{
			var value = Unsafe.ReadUnaligned<ushort>(ref Unsafe.Add(ref sourceRef, i * 2));

			if (BitConverter.IsLittleEndian)
				value = BinaryPrimitives.ReverseEndianness(value);

			Unsafe.Add(ref destRef, i) = (uint)value * 2;
		}
	}
}
