using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using SillyUtil.Extensions;
using ZLinq;

namespace SillyFont.Tables;

internal readonly record struct FontNamesTable(
	string? Copyright,
	string? Family,
	string? Subfamily,
	string? UniqueIdentifier,
	string? FullName,
	string? Release,
	string? PostScriptName,
	string? Trademark,
	string? Manufacturer,
	string? Designer,
	string? Description,
	string? VendorUrl,
	string? DesignerUrl,
	string? License,
	string? LicenseInfoUrl,
	string? SampleText,
	string? PostScriptCIDFindFontName,
	string? WWSFamilyName,
	string? WWSSubfamilyName,
	string? LightBackgroundPaletteName,
	string? DarkBackgroundPaletteName,
	string? VariantsPostScriptNamePrefix
)
{
	public static uint Tag { get; } = BinaryPrimitives.ReadUInt32BigEndian("name"u8);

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

	private readonly record struct NameRecord(PlatformId PlatformId, ushort PlatformSpecificId, ushort LanguageId, ushort NameId, ushort Length, ushort Offset);

	internal static FontNamesTable Parse(Stream stream)
	{
		Span<byte> header = stackalloc byte[6];
		stream.ReadExactly(header);

		var format = BinaryPrimitives.ReadUInt16BigEndian(header);
		var count = BinaryPrimitives.ReadUInt16BigEndian(header[2..]);
		var stringOffset = BinaryPrimitives.ReadUInt16BigEndian(header[4..]);

		if (format is not (0 or 1))
			throw new NotSupportedException("Unsupported format in Font Names Table.");

		var namesBufferLength = 0;

		using var records = ArrayPool<NameRecord>.Shared.Lease(count, false);

		using (var recordsBytes = ArrayPool<byte>.Shared.Lease(6 * sizeof(ushort) * count, false))
		{
			stream.ReadExactly(recordsBytes.Span);

			for (var i = 0; i < count; i++)
			{
				var span = recordsBytes.Span.Slice(i * 12, 12);

				var record = new NameRecord(
					(PlatformId)BinaryPrimitives.ReadUInt16BigEndian(span),
					BinaryPrimitives.ReadUInt16BigEndian(span[2..]),
					BinaryPrimitives.ReadUInt16BigEndian(span[4..]),
					BinaryPrimitives.ReadUInt16BigEndian(span[6..]),
					BinaryPrimitives.ReadUInt16BigEndian(span[8..]),
					BinaryPrimitives.ReadUInt16BigEndian(span[10..])
				);

				records.Span[i] = record;
				namesBufferLength = int.Max(namesBufferLength, record.Offset + record.Length);
			}
		}

		using var namesData = ArrayPool<byte>.Shared.Lease(namesBufferLength, false);
		stream.Position = stringOffset;
		stream.ReadExactly(namesData.Span);

		string? copyright = null;
		string? family = null;
		string? subfamily = null;
		string? uniqueIdentifier = null;
		string? fullName = null;
		string? release = null;
		string? postScriptName = null;
		string? trademark = null;
		string? manufacturer = null;
		string? designer = null;
		string? description = null;
		string? vendorUrl = null;
		string? designerUrl = null;
		string? license = null;
		string? licenseInfoUrl = null;
		string? sampleText = null;
		string? postScriptCIDFindFontName = null;
		string? wwsFamilyName = null;
		string? wwsSubfamilyName = null;
		string? lightBackgroundPaletteName = null;
		string? darkBackgroundPaletteName = null;
		string? variantsPostScriptNamePrefix = null;

		foreach (var (platformId, platformSpecificId, languageId, nameId, length, offset) in records.Span.AsValueEnumerable().OrderBy(GetRecordPriority))
		{
			var nameSpan = namesData.Span.Slice(offset, length);

			string? name = null;

			switch (platformId)
			{
				case PlatformId.Unicode:
				case PlatformId.Windows
					when (WindowsPlatformSpecificId)platformSpecificId is WindowsPlatformSpecificId.Symbol or WindowsPlatformSpecificId.UnicodeBmp
					or WindowsPlatformSpecificId.UnicodeFull && languageId == 1033:
					name = Encoding.BigEndianUnicode.GetString(nameSpan); break;
			}

			if (name != null)
			{
				switch (nameId)
				{
					case 0: copyright ??= name; break;
					case 1: family ??= name; break;
					case 2: subfamily ??= name; break;
					case 3: uniqueIdentifier ??= name; break;
					case 4: fullName ??= name; break;
					case 5: release ??= name; break;
					case 6: postScriptName ??= name; break;
					case 7: trademark ??= name; break;
					case 8: manufacturer ??= name; break;
					case 9: designer ??= name; break;
					case 10: description ??= name; break;
					case 11: vendorUrl ??= name; break;
					case 12: designerUrl ??= name; break;
					case 13: license ??= name; break;
					case 14: licenseInfoUrl ??= name; break;

					case 16: family = name; break;
					case 17: subfamily = name; break;
					case 18: fullName = name; break;
					case 19: sampleText = name; break;
					case 20: postScriptCIDFindFontName = name; break;
					case 21: wwsFamilyName = name; break;
					case 22: wwsSubfamilyName = name; break;
					case 23: lightBackgroundPaletteName = name; break;
					case 24: darkBackgroundPaletteName = name; break;
					case 25: variantsPostScriptNamePrefix = name; break;
				}
			}
		}

		return new(
			copyright,
			family,
			subfamily,
			uniqueIdentifier,
			fullName,
			release,
			postScriptName,
			trademark,
			manufacturer,
			designer,
			description,
			vendorUrl,
			designerUrl,
			license,
			licenseInfoUrl,
			sampleText,
			postScriptCIDFindFontName,
			wwsFamilyName,
			wwsSubfamilyName,
			lightBackgroundPaletteName,
			darkBackgroundPaletteName,
			variantsPostScriptNamePrefix
		);
	}


	private static int GetRecordPriority(NameRecord record) => (record.PlatformId, record.PlatformSpecificId) switch
	{
		// Unicode Full
		(PlatformId.Windows, (ushort)WindowsPlatformSpecificId.UnicodeFull) => 0,
		(PlatformId.Unicode, (ushort)UnicodePlatformSpecificId.Unicode20OrLaterSemantics) => 0,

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

	internal Names ToNames() => new(
		Copyright: Copyright,
		Family: Family,
		Subfamily: Subfamily,
		UniqueIdentifier: UniqueIdentifier,
		FullName: FullName,
		Release: Release,
		PostScriptName: PostScriptName,
		Trademark: Trademark,
		Manufacturer: Manufacturer,
		Designer: Designer,
		Description: Description,
		VendorUrl: VendorUrl,
		DesignerUrl: DesignerUrl,
		License: License,
		LicenseInfoUrl: LicenseInfoUrl,
		SampleText: SampleText,
		PostScriptCIDFindFontName: PostScriptCIDFindFontName,
		WWSFamilyName: WWSFamilyName,
		WWSSubfamilyName: WWSSubfamilyName,
		LightBackgroundPaletteName: LightBackgroundPaletteName,
		DarkBackgroundPaletteName: DarkBackgroundPaletteName,
		VariantsPostScriptNamePrefix: VariantsPostScriptNamePrefix
	);
}
