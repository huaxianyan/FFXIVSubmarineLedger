using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Application.Records;

/// <param name="ItemId">Zero for a name that is not in the catalog.</param>
/// <param name="UnitPrice">User-filled for unknown items; zero when left blank.</param>
public sealed record LootEntryInput(
    uint ItemId,
    string ItemName,
    int Quantity,
    bool IsHighQuality,
    long UnitPrice,
    bool IsUnknown);

/// <remarks>
/// Lines merge on item id plus quality. The same item can appear on several log lines but is one
/// entry in the ledger. Quality must be part of the key because HQ and NQ have different prices.
/// A name outside the catalog has no id, so it merges on the name instead.
/// </remarks>
public static class LootRecordFactory
{
    public static LootRecord Build(
        Guid characterId,
        DateOnly date,
        IReadOnlyList<LootEntryInput> entries,
        string note = "")
    {
        ArgumentNullException.ThrowIfNull(entries);

        var merged = new Dictionary<string, LootItem>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (LootEntryInput entry in entries)
        {
            if (entry.Quantity <= 0)
                continue;

            string key = MergeKey(entry);

            if (merged.TryGetValue(key, out LootItem? existing))
            {
                existing.Quantity += entry.Quantity;
                continue;
            }

            merged[key] = new LootItem
            {
                ItemId = entry.ItemId,
                ItemName = entry.ItemName,
                Quantity = entry.Quantity,
                IsHighQuality = entry.IsHighQuality,
                UnitPrice = entry.UnitPrice,
                IsUnknown = entry.IsUnknown,
            };

            order.Add(key);
        }

        return new LootRecord
        {
            CharacterId = characterId,
            Date = date,
            Note = note,
            Items = [.. order.Select(key => merged[key])],
        };
    }

    private static string MergeKey(LootEntryInput entry)
    {
        string identity = entry.IsUnknown
            ? $"u:{entry.ItemName}"
            : $"i:{entry.ItemId}";

        return entry.IsHighQuality ? identity + ":hq" : identity;
    }
}
