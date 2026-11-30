using FFXIVSubmarineLedger.Domain.Texts;

namespace FFXIVSubmarineLedger.Application.Names;

/// <summary>How an OCR'd name relates to known names.</summary>
public enum NameMatchKind
{
    /// <summary>The log had no such name.</summary>
    Missing,

    /// <summary>Exact match with a known name.</summary>
    Exact,

    /// <summary>Misread, but exactly one known name is close enough; take it.</summary>
    Corrected,

    /// <summary>Similar but not decidable (several equally close, or borderline distance); a human picks.</summary>
    Ambiguous,

    /// <summary>No known name nearby; treat as new.</summary>
    New,
}

/// <param name="Name">The matched name; null when unmatched or ambiguous.</param>
/// <param name="Kind">How the decision was reached.</param>
/// <param name="NearNames">Similar known names, closest first, for "please pick one" hints.</param>
public readonly record struct NameGuess(string? Name, NameMatchKind Kind, IReadOnlyList<string> NearNames);

/// <summary>
/// Match an OCR'd name back to known names. Used for both submarine and character names.
///
/// Misreads otherwise create phantom objects: one screenshot turned Strawberry / Blackberry /
/// Blueberry into Strawberrv / Blackberrvy / Blug5erry — three extra submarines in the database.
/// Character names misread the same way (Tiina Branford -> Tilna Branford). These names are player-chosen and few,
/// so matching back is always preferred over creating new.
///
/// Two thresholds, both scaled by name length (shorter names tolerate fewer differences):
/// the tight one allows rewriting directly, only when exactly one known name falls inside it;
/// the looser one only feeds candidate lists for humans — names in that band are neither
/// rewritten nor created. Real new names never merge into old ones, and one misread character
/// never spawns a duplicate.
/// </summary>
public static class NameMatcher
{
    /// <summary>Max differences for direct rewriting (upper bound for long names).</summary>
    public const int AutoDistance = 2;

    /// <param name="read">The OCR'd name; may be null or empty.</param>
    /// <param name="known">A known name.</param>
    public static NameGuess Guess(string? read, IReadOnlyList<string> known)
    {
        ArgumentNullException.ThrowIfNull(known);

        if (string.IsNullOrEmpty(read))
            return new NameGuess(null, NameMatchKind.Missing, []);

        string readKey = NormalizeKey(read);

        if (known.FirstOrDefault(name => NormalizeKey(name).Equals(readKey, StringComparison.Ordinal)) is { } same)
            return new NameGuess(same, NameMatchKind.Exact, []);

        List<(string Name, int Distance)> scored =
        [
            .. known
                .Distinct(StringComparer.Ordinal)
                .Select(name => (Name: name, Distance: TextDistance.Levenshtein(readKey, NormalizeKey(name))))
                .Where(x => x.Distance <= HintLimit(NormalizeKey(x.Name)))
                .OrderBy(x => x.Distance)
                .ThenBy(x => x.Name, StringComparer.Ordinal),
        ];

        if (scored.Count == 0)
            return new NameGuess(null, NameMatchKind.New, []);

        int best = scored[0].Distance;
        List<string> nearest = [.. scored.Where(x => x.Distance == best).Select(x => x.Name)];

        if (nearest.Count == 1 && best <= AutoLimit(NormalizeKey(nearest[0])))
            return new NameGuess(nearest[0], NameMatchKind.Corrected, []);

        return new NameGuess(null, NameMatchKind.Ambiguous, [.. scored.Select(x => x.Name)]);
    }

    /// <summary>
    /// 比对用的键：**抹掉空格、统一小写**。
    ///
    /// 两件事都得做。空格是因为整行在解析入口就削了空白（OCR 常在字间插空），
    /// 名字到这儿会变成 <c>TiinaBranford</c>；大小写是因为玩家手填时不会照抄游戏里的
    /// <c>Tiina Branford</c>，填成 <c>tiina branford</c> 甚至全大写都很正常——
    /// 按大小写敏感去比，前者只是「读歪一个字」要反复提示，后者会被当成从没见过的名字，
    /// 整批收益都认不出角色、艇还会被当成新的再建一艘。
    /// </summary>
    /// <summary>
    /// 两个名字是否同一（先归一化再按序比较）。角色页的查重与归属解析必须同一个口径，
    /// 否则同一个名字从不同入口进来会得到不同结论。
    /// </summary>
    public static bool Matches(string left, string right) =>
        string.Equals(NormalizeKey(left), NormalizeKey(right), StringComparison.Ordinal);

    public static string NormalizeKey(string name) =>
        name.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("　", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

    /// <summary>
    /// Max differences for direct rewriting. Names of 8 chars or fewer are never rewritten:
    /// numbered names like "Sub1"/"Sub2" are common in FFXIV and one character off may be a
    /// genuinely different submarine.
    /// </summary>
    private static int AutoLimit(string name) => name.Length >= 8 ? Math.Min(AutoDistance, name.Length / 4) : 0;

    /// <summary>Max differences for candidates only, one band looser than auto-rewrite.</summary>
    private static int HintLimit(string name) => name.Length >= 6 ? Math.Min(3, name.Length / 3) : 1;
}
