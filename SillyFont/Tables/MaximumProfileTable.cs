using System.Buffers;
using System.Buffers.Binary;
using SillyUtil;
using SillyUtil.Extensions;

namespace SillyFont.Tables;

internal readonly record struct MaximumProfileTable(
	ushort NumGlyphs,
	ushort MaxPoints,
	ushort MaxContours,
	ushort MaxComponentPoints,
	ushort MaxComponentContours,
	ushort MaxZones,
	ushort MaxTwilightPoints,
	ushort MaxStorage,
	ushort MaxFunctionDefs,
	ushort MaxInstructionDefs,
	ushort MaxStackElements,
	ushort MaxSizeOfInstructions,
	ushort MaxComponentElements,
	ushort MaxComponentDepth
)
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("maxp"u8);

	internal static MaximumProfileTable Parse(Stream stream)
	{
		var version = Fixed32.FromRaw(stream.ReadInt32BigEndian());

		if (version != Fixed32.FromRaw(0x00010000)) // Version 1.0
			throw new NotSupportedException("Unsupported version in Maximum Profiles Table.");

		using var buffer = ArrayPool<byte>.Shared.Lease(14 * sizeof(ushort));
		stream.ReadExactly(buffer.Span);
		var reader = new SpanReader(buffer.Span);

		return new(
			NumGlyphs: reader.ReadUInt16BigEndian(),
			MaxPoints: reader.ReadUInt16BigEndian(),
			MaxContours: reader.ReadUInt16BigEndian(),
			MaxComponentPoints: reader.ReadUInt16BigEndian(),
			MaxComponentContours: reader.ReadUInt16BigEndian(),
			MaxZones: reader.ReadUInt16BigEndian(),
			MaxTwilightPoints: reader.ReadUInt16BigEndian(),
			MaxStorage: reader.ReadUInt16BigEndian(),
			MaxFunctionDefs: reader.ReadUInt16BigEndian(),
			MaxInstructionDefs: reader.ReadUInt16BigEndian(),
			MaxStackElements: reader.ReadUInt16BigEndian(),
			MaxSizeOfInstructions: reader.ReadUInt16BigEndian(),
			MaxComponentElements: reader.ReadUInt16BigEndian(),
			MaxComponentDepth: reader.ReadUInt16BigEndian()
		);
	}
}
