namespace FFXIVSubmarineLedger.Domain.Settings;

/// <summary>
/// Current display language for item names, as a language tag (<c>zh-Hans</c>, <c>ja</c>).
/// Item names render in many places (confirm rows, candidate dropdowns, statistics
/// detail, CSV); threading a language parameter through every call would leak UI
/// concerns into domain objects, hence this single mutable point.
/// Display only: never used for matching or pricing.
/// </summary>
public static class ItemDisplayLanguage
{
    /// <summary>Language tag, matches resource file names <c>strings.&lt;tag&gt;.json</c>.</summary>
    public const string Fallback = "zh-Hans";

    public static string Current { get; set; } = Fallback;
}
