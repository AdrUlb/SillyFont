namespace SillyFont;

public readonly record struct Names(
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
);
