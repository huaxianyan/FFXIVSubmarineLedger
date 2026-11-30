using FFXIVSubmarineLedger.Domain.Catalog;

namespace FFXIVSubmarineLedger.Domain.Tests;

/// <summary>Catalog builder for tests. Names are per-language key/value pairs; tests care about one spelling.</summary>
internal static class TestCatalogData
{
    public static LootCatalogEntry Item(uint itemId, string name, int shopPriceNq, bool canBeHq = false) => new(
        itemId,
        new Dictionary<string, string>(StringComparer.Ordinal) { ["ja"] = name, ["zh-Hans"] = name },
        shopPriceNq,
        canBeHq);
}
