using System.Buffers.Binary;

namespace SillyFont.Tables;

internal readonly record struct GlyphOutlineTable
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("glyf"u8);

	public static GlyphOutlineTable Parse(Stream source)
	{
		return new();
	}
}
