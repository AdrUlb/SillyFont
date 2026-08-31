using System.Diagnostics;
using SillyFont;

namespace Test;

internal static class Program
{
	private static void Main(string[] args)
	{
		for (var i = 0; i < 10; i++)
			Test();

		//Test();
	}

	private static void Test()
	{
		const string filePath = "/usr/local/share/fonts/WindowsFonts/times.ttf";
		//const string filePath = "/usr/local/share/fonts/WindowsFonts/arial.ttf";
		//const string filePath = "/usr/local/share/fonts/WindowsFonts/calibri.ttf";
		//const string filePath = "/usr/local/share/fonts/WindowsFonts/segoeui.ttf";
		//const string filePath = "/usr/local/share/fonts/WindowsFonts/seguiemj.ttf";
		const char glyphChar = 'A';

		var memoryBefore = GC.GetAllocatedBytesForCurrentThread();

		var startTime = Stopwatch.GetTimestamp();
		var font = Font.FromFile(filePath);
		var glyphIndex = font.GetGlyphIndex(glyphChar);
		var elapsedTime = Stopwatch.GetElapsedTime(startTime);

		Console.WriteLine(glyphIndex);

		var memoryAfter = GC.GetAllocatedBytesForCurrentThread();
		var bytes = memoryAfter - memoryBefore;

		Console.WriteLine($"Memory allocated: {bytes / 1024}K");
		Console.WriteLine($"Time taken: {elapsedTime.TotalMilliseconds:F3}ms");
	}
}
