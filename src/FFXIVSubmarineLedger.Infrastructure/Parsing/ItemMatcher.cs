using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Domain.Texts;

namespace FFXIVSubmarineLedger.Infrastructure.Parsing;

/// <summary>Result of matching an OCR'd item name against the catalog.</summary>
/// <param name="Item">Matched entry, null when unmatched.</param>
/// <param name="Distance">Edit distance, 0 meaning exact.</param>
/// <param name="Candidates">Other equally close entries for the confirm UI.</param>
public sealed record ItemMatch(LootCatalogEntry? Item, int Distance, IReadOnlyList<LootCatalogEntry> Candidates)
{
    public bool IsExact => Item is not null && Distance == 0;

    public bool IsAmbiguous => Candidates.Count > 1;
}

/// <summary>
/// Match an OCR'd item name against the catalog.
///
/// The catalog has only dozens of entries, so per-entry edit distance is fast enough. The test
/// is "close enough", not "closest" — a far-away nearest neighbor counts as a miss and a human picks.
/// </summary>
public static class ItemMatcher
{
    // Item names run 8-12 chars; more than 2 differences is almost never the same item.
    public const int MaxDistance = 2;

    public static ItemMatch Match(string itemText, IReadOnlyList<LootCatalogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(itemText);
        ArgumentNullException.ThrowIfNull(entries);

        string normalized = Normalize(itemText);
        if (normalized.Length == 0)
            return new ItemMatch(null, int.MaxValue, []);

        int limit = Math.Min(MaxDistance, Math.Max(1, normalized.Length / 4));
        int best = int.MaxValue;
        var candidates = new List<LootCatalogEntry>();

        foreach (LootCatalogEntry entry in entries)
        {
            // The log may be in any language, so take the closest spelling of that item.
            int distance = entry.AllNames.Min(name => TextDistance.Levenshtein(normalized, Normalize(name)));
            if (distance > limit)
                continue;

            if (distance < best)
            {
                best = distance;
                candidates.Clear();
                candidates.Add(entry);
            }
            else if (distance == best)
            {
                candidates.Add(entry);
            }
        }

        if (candidates.Count == 0)
            return new ItemMatch(null, int.MaxValue, []);

        // Ties sort by price descending: the confirm screen preselects the first candidate.
        if (candidates.Count > 1)
        {
            candidates.Sort((left, right) =>
            {
                int byPrice = right.ShopPriceNq.CompareTo(left.ShopPriceNq);
                return byPrice != 0 ? byPrice : left.ItemId.CompareTo(right.ItemId);
            });
        }

        return new ItemMatch(candidates[0], best, candidates);
    }

    private static string Normalize(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);

        foreach (char c in text)
        {
            if (!char.IsWhiteSpace(c))
                builder.Append(c);
        }

        return builder.ToString();
    }
}
