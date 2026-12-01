using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Catalog;

namespace FFXIVSubmarineLedger.Infrastructure.Parsing;

/// <summary>One recognized loot line.</summary>
/// <param name="LineNumber">1-based log line index, to line up with on-screen row overlays.</param>
/// <param name="ItemText">OCR'd item name as read; the only clue when the catalog misses.</param>
/// <param name="Item">Catalog entry matched, null when unmatched.</param>
/// <param name="Candidates">Equally close catalog entries. More than one means a human must
/// pick — silently pricing the first one is not acceptable.</param>
/// <param name="ItemName">Adopted name: catalog spelling on match, raw text otherwise.</param>
/// <param name="ItemId">Catalog item id, 0 when unmatched.</param>
/// <param name="Quantity">Amount obtained.</param>
/// <param name="IsHighQuality">HQ flag; the basis for pricing at the HQ rate.</param>
/// <param name="UnitPrice">Vendor sell price; 0 when unmatched, waiting for the user.</param>
/// <param name="CharacterName">Loot owner from the log's "&lt;name&gt; ha" subject; null when the line has none.</param>
/// <param name="SubmarineName">Owning submarine; null when the "voyage complete" line has not arrived.</param>
/// <param name="RawLine">Original log line, for dedup and debugging.</param>
public sealed record RecognizedLoot(
    int LineNumber,
    string ItemText,
    LootCatalogEntry? Item,
    IReadOnlyList<LootCatalogEntry> Candidates,
    string ItemName,
    uint ItemId,
    int Quantity,
    bool IsHighQuality,
    int UnitPrice,
    string? CharacterName,
    string? SubmarineName,
    string RawLine)
{
    public bool IsKnown => Item is not null;

    /// <summary>More than one equally close catalog name; a human must settle the price.</summary>
    public bool IsAmbiguous => Candidates.Count > 1;

    public int Subtotal => Quantity * UnitPrice;
}

/// <summary>
/// Turn OCR'd lines into loot records: parse line structure, match the catalog, price it.
/// Unrecognized lines are skipped silently — "voyage complete", repairs and departures all
/// get filtered out on this path.
/// </summary>
public static class LootScanner
{
    /// <param name="includeUnattributed">
    /// Whether loot lines still waiting for a submarine name go to the caller. One-shot reads
    /// pass true (the backlog may genuinely lack the "voyage complete" line); watch polling
    /// passes false — those lines usually just have not found their owner yet, and settling
    /// early would book them to the wrong submarine.
    /// </param>
    public static IReadOnlyList<RecognizedLoot> Scan(
        IReadOnlyList<string> lines,
        ItemCatalog catalog,
        bool includeUnattributed = true)
    {
        return ScanDetailed(lines, catalog, includeUnattributed).Results;
    }

    /// <summary>Scan result. <see cref="UnattributedCount" /> counts held-back lines waiting for attribution.</summary>
    public sealed record ScanResult(IReadOnlyList<RecognizedLoot> Results, int UnattributedCount);

    /// <summary>
    /// Scan with the held-back count. Watch mode correctness relies on "Sharlayan replays the
    /// whole history every call" — if it ever switches to incremental delivery, held-back lines
    /// never reappear and loot silently disappears. Surfacing this count keeps such an upstream
    /// change visible the moment it happens.
    /// </summary>
    public static ScanResult ScanDetailed(
        IReadOnlyList<string> lines,
        ItemCatalog catalog,
        bool includeUnattributed = true)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(catalog);

        var results = new List<RecognizedLoot>();

        // The submarine name follows its loot lines, so buffer them until the return line settles it.
        var pending = new List<(int LineNumber, LootLine Parsed)>();

        for (int index = 0; index < lines.Count; index++)
        {
            if (JapaneseLogLineParser.TryParseSubmarineReturn(lines[index], out string submarineName))
            {
                Flush(pending, submarineName, catalog, results);
                pending.Clear();
                continue;
            }

            if (JapaneseLogLineParser.TryParse(lines[index], out LootLine parsed))
                pending.Add((index + 1, parsed));
        }

        // Lines still waiting for an owner at the end: a one-shot scan returns them unattributed,
        // while the watcher holds them back until the next return line arrives.
        if (includeUnattributed)
        {
            Flush(pending, submarineName: null, catalog, results);
            return new ScanResult(results, 0);
        }

        return new ScanResult(results, pending.Count);
    }

    private static void Flush(
        List<(int LineNumber, LootLine Parsed)> pending,
        string? submarineName,
        ItemCatalog catalog,
        List<RecognizedLoot> results)
    {
        foreach ((int lineNumber, LootLine parsed) in pending)
        {
            ItemMatch match = ItemMatcher.Match(parsed.ItemText, catalog.Entries);

            if (match.Item is not { } item)
            {
                // Keep the HQ flag even off-catalog: the price is zero, but the user needs it when filling one in.
                results.Add(new RecognizedLoot(
                    lineNumber,
                    parsed.ItemText,
                    null,
                    [],
                    parsed.ItemText,
                    0,
                    parsed.Quantity,
                    parsed.LooksHighQuality,
                    0,
                    parsed.ActorName,
                    submarineName,
                    parsed.RawLine));
                continue;
            }

            // The catalog says this item has no HQ variant, so the mark before the count is a misread symbol.
            bool highQuality = parsed.LooksHighQuality && item.CanBeHq;

            results.Add(new RecognizedLoot(
                lineNumber,
                parsed.ItemText,
                item,
                match.Candidates,
                item.CanonicalName,
                item.ItemId,
                parsed.Quantity,
                highQuality,
                ShopPrice.For(item.ShopPriceNq, highQuality),
                parsed.ActorName,
                submarineName,
                parsed.RawLine));
        }
    }
}
