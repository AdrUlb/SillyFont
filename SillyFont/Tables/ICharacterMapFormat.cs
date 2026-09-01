using SillyUtil;

namespace SillyFont.Tables;

internal interface ICharacterMapFormat
{
	public uint GetGlyphIndexForCodepoint(uint codepoint);
}

internal interface ICharacterMapFormat<out TSelf> : ICharacterMapFormat where TSelf : ICharacterMapFormat<TSelf>
{
	public static abstract TSelf Parse(ref SpanReader reader);
}
