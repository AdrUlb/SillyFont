using System.Runtime.InteropServices;

namespace SillyFont;

public readonly record struct HorizontalMetric(ushort AdvanceWidth, short LeftSideBearing);
