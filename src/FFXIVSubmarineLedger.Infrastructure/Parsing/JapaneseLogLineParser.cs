using System.Globalization;

namespace FFXIVSubmarineLedger.Infrastructure.Parsing;

/// <summary>
/// Raw fields from one Japanese loot log line. The item name is still the OCR string,
/// not yet compared against the catalog.
/// </summary>
/// <param name="ItemText">Item name with the character name, link markup and quantity removed.</param>
/// <param name="Quantity">Amount obtained.</param>
/// <param name="LooksHighQuality">Extra mark before the quantity, possibly the HQ symbol. The catalog wins when it says the item cannot be HQ.</param>
/// <param name="RawLine">Original line, kept for the confirm UI and debugging.</param>
public sealed record LootLine(
    string ActorName,
    string ItemText,
    int Quantity,
    bool LooksHighQuality,
    string RawLine);

/// <summary>
/// Japanese client log line parsing.
///
/// A real line looks like "[11:40] CharacterName ha > SunkenShipNecklace x5 wo nyushoku shita."
/// OCR misreads the symbols, so the parser matches structure, not fixed glyphs: ends with the
/// "wo nyushoku" phrase, digits at the tail, noise characters before them, "ha" plus link
/// markup before that.
/// </summary>
public static class JapaneseLogLineParser
{
    private const string LootAnchor = "を入手";

    /// <summary>
    /// Shapes the multiplication sign is OCR'd into. The kana entries were seen in real samples
    /// (2026-11-22): the sign is thin and slanted and frequently reads as katakana "me". Only
    /// add shapes actually seen in samples.
    /// </summary>
    private const string TimesNoise = "×XxｘⅩ*＊・･※メぶ";

    /// <summary>
    /// Shapes the HQ mark is OCR'd into. Stripped only in the short span between item name and
    /// quantity, one layer only — an item name genuinely ending in one of these kana would lose
    /// a character, which catalog matching corrects (no such name exists in the catalog today).
    /// </summary>
    private const string HighQualityNoise = "◉⦿ぐでゅ";

    /// <summary>
    /// The item-link mark before the name is OCR'd into arbitrary junk ("5", "p", "pg", "5p"...).
    /// Enumerating shapes never catches up, so jump straight to the first kana/kanji: Japanese
    /// item names always start with one.
    /// </summary>
    private static bool IsItemNameStart(char c) =>
        c is >= '\u3041' and <= '\u3096'     // hiragana
            or >= '\u30A1' and <= '\u30FA'   // katakana
            or >= '\u4E00' and <= '\u9FFF'   // kanji
            or '\u3005' or '\u3006' or '\u30F6'; // 々 〆 ヶ

    /// <summary>
    /// Direct chat reads spell HQ as a name suffix "[HQ]" (screenshots render it as a round mark).
    /// Both must be recognized, or the name carries [HQ], misses the catalog and the price is lost.
    /// </summary>
    private static readonly string[] HighQualitySuffixes = ["[HQ]", "［HQ］", "[hq]", "［hq］"];

    /// <summary>Max character-name length; a "ha" past this belongs to the item name.</summary>
    private const int ActorNameLimit = 40;

    /// <summary>
    /// Match the shortened prefix, not the full word: the bottom log lines sit on bright scenery
    /// with translucency and OCR often misreads the first character (observed in real shots).
    /// The shortened prefix + return-marker combination is unique to this line in the log, so
    /// matching one character fewer does not hurt uniqueness.
    /// </summary>
    private const string SubmarinePrefix = "水艦「";
    private const string SubmarineReturnMarker = "」の探索完了";

    public static bool TryParse(string line, out LootLine parsed)
    {
        parsed = null!;

        if (string.IsNullOrWhiteSpace(line))
            return false;

        string text = StripWhitespace(line);
        int anchor = text.IndexOf(LootAnchor, StringComparison.Ordinal);
        if (anchor <= 0)
            return false;

        string head = text[..anchor];

        // Quantity: the trailing run of digits.
        int digitStart = head.Length;
        while (digitStart > 0 && char.IsAsciiDigit(head[digitStart - 1]))
            digitStart--;

        if (digitStart == head.Length)
            return false;

        if (!int.TryParse(head[digitStart..], NumberStyles.None, CultureInfo.InvariantCulture, out int quantity)
            || quantity <= 0)
        {
            return false;
        }

        string rest = head[..digitStart];
        bool looksHighQuality = false;

        // Between digits and name is noise: multiplication-sign shapes are dropped, HQ-mark shapes become the HQ hint.
        while (rest.Length > 0)
        {
            char last = rest[^1];

            if (TimesNoise.Contains(last, StringComparison.Ordinal))
            {
                rest = rest[..^1];
                continue;
            }

            if (HighQualityNoise.Contains(last, StringComparison.Ordinal))
            {
                looksHighQuality = true;
                rest = rest[..^1];
                continue;
            }

            break;
        }

        // The "<name> ha" separator must be found: real chat also has subject-less lines like
        // prize text ("...no kouhin to shite..."). Those are not voyage loot and must not become records.
        if (!TryTakeActorPrefix(rest, out string actorName, out rest))
            return false;

        rest = TrimLeadingLinkNoise(rest);

        foreach (string suffix in HighQualitySuffixes)
        {
            if (!rest.EndsWith(suffix, StringComparison.Ordinal))
                continue;

            looksHighQuality = true;
            rest = rest[..^suffix.Length];
            break;
        }

        if (rest.Length == 0)
            return false;

        parsed = new LootLine(actorName, rest, quantity, looksHighQuality, line);
        return true;
    }

    /// <summary>
    /// Recognize the "voyage complete confirmed" line and return the submarine name.
    ///
    /// In the log the name comes AFTER its batch of loot lines, so attribution runs backwards:
    /// one completion line settles the loot lines accumulated before it.
    /// </summary>
    public static bool TryParseSubmarineReturn(string line, out string submarineName)
    {
        submarineName = string.Empty;

        if (string.IsNullOrWhiteSpace(line))
            return false;

        string text = StripWhitespace(line);

        int start = text.IndexOf(SubmarinePrefix, StringComparison.Ordinal);
        if (start < 0)
            return false;

        int nameStart = start + SubmarinePrefix.Length;
        int nameEnd = text.IndexOf(SubmarineReturnMarker, nameStart, StringComparison.Ordinal);
        if (nameEnd <= nameStart)
            return false;

        submarineName = text[nameStart..nameEnd].Trim();
        return submarineName.Length > 0;
    }

    /// <summary>
    /// Strip link-markup noise before the item name. If everything gets stripped, return the
    /// original: such a line must surface as "unmatched" for a human, not vanish as a parse failure.
    /// </summary>
    private static string TrimLeadingLinkNoise(string text)
    {
        int start = 0;
        while (start < text.Length && !IsItemNameStart(text[start]))
            start++;

        return start == text.Length ? text : text[start..];
    }

    /// <summary>
    /// Split "character name ha" after the timestamp: <paramref name="actorName"/> owns the loot,
    /// <paramref name="rest"/> starts at the item name. false when no "ha" is found.
    /// </summary>
    private static bool TryTakeActorPrefix(string text, out string actorName, out string rest)
    {
        actorName = string.Empty;
        rest = string.Empty;

        int start = 0;

        if (text.StartsWith('['))
        {
            int close = text.IndexOf(']', StringComparison.Ordinal);
            if (close > 0)
                start = close + 1;
        }

        int limit = Math.Min(text.Length, start + ActorNameLimit);
        if (limit <= start)
            return false;

        int actorEnd = text.IndexOf('は', start, limit - start);
        if (actorEnd < 0)
            return false;

        // Whitespace is already stripped on entry (OCR inserts spaces between glyphs), so only honorifics go here.
        actorName = text[start..actorEnd].Trim();
        if (actorName.EndsWith("さん", StringComparison.Ordinal))
            actorName = actorName[..^2];
        rest = text[(actorEnd + 1)..];
        return true;
    }

    private static string StripWhitespace(string text)
    {
        Span<char> buffer = text.Length <= 512 ? stackalloc char[text.Length] : new char[text.Length];
        int length = 0;

        foreach (char c in text)
        {
            if (!char.IsWhiteSpace(c))
                buffer[length++] = c;
        }

        return new string(buffer[..length]);
    }
}
