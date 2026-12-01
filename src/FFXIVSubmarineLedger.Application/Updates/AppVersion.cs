using System.Globalization;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <remarks>
/// Tags carry a <c>v</c> prefix and may carry a prerelease suffix; only the numeric part is
/// compared. Prereleases need no ordering of their own: the GitHub latest-release endpoint never
/// returns prereleases or drafts in the first place.
/// </remarks>
public static class AppVersion
{
    /// <summary>Extract a comparable version from a tag: "v0.2.0" -> "0.2.0".</summary>
    public static bool TryParse(string? tag, out Version version)
    {
        version = new Version(0, 0);

        if (string.IsNullOrWhiteSpace(tag))
            return false;

        string text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
            text = text[1..];

        int suffix = text.IndexOfAny(['-', '+']);
        if (suffix >= 0)
            text = text[..suffix];

        if (!Version.TryParse(text, out Version? parsed))
            return false;

        // Pad two-part versions like "0.2" to 0.2.0 so Build does not compare as -1.
        version = parsed.Build >= 0 ? parsed : new Version(parsed.Major, parsed.Minor, 0);
        return true;
    }

    /// <summary>Whether the tag is newer than the current version.</summary>
    public static bool IsNewer(string? tag, Version current)
    {
        if (!TryParse(tag, out Version candidate))
            return false;

        return Normalize(candidate) > Normalize(current);
    }

    /// <summary>Display form: "0.1.0".</summary>
    public static string Describe(Version version) =>
        version.Revision > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}")
            : string.Create(CultureInfo.InvariantCulture, $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}");

    private static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
}
