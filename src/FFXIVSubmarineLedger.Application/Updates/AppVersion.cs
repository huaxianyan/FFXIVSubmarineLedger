using System.Globalization;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <summary>
/// 版本号比较。GitHub 上的 tag 习惯带前缀（<c>v0.2.0</c>），也可能带预发布后缀
/// （<c>v0.2.0-beta.1</c>），这里只比较数字部分。
///
/// 预发布后缀不单独排序：GitHub 的 <c>/releases/latest</c> 本来就不返回预发布与草稿，
/// 所以到这里的都是正式版。
/// </summary>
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
