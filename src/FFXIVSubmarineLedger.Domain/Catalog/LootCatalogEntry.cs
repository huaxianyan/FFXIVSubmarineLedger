namespace FFXIVSubmarineLedger.Domain.Catalog;

/// <summary>
/// One row of the submarine drop catalog: item id, per-language names, NQ vendor
/// price, whether HQ exists. The catalog doubles as the matching candidate set
/// during recognition and the price lookup during accounting. Only NQ price is
/// stored; HQ derives via <see cref="ShopPrice" />.
/// </summary>
/// <param name="ItemId">In-game item id, unique across languages; the join key for names.</param>
/// <param name="Names">Language tag to item name. Matched against the language the log is written in.</param>
/// <param name="ShopPriceNq">NQ vendor price.</param>
/// <param name="CanBeHq">Whether an HQ variant exists.</param>
public sealed record LootCatalogEntry(
    uint ItemId,
    IReadOnlyDictionary<string, string> Names,
    int ShopPriceNq,
    bool CanBeHq)
{
    /// <summary>Name in the requested language; falls back to any available name.</summary>
    public string NameIn(string language)
        => Names.TryGetValue(language, out string? name) ? name : CanonicalName;

    /// <summary>Name in the current UI language, for data binding.</summary>
    public string DisplayName => NameIn(Domain.Settings.ItemDisplayLanguage.Current);

    /// <summary>First language's spelling, used as the canonical name on save.</summary>
    public string CanonicalName => Names.Values.First();

    /// <summary>Every language's spelling. Logs may be in any language, so matching scans all of them.</summary>
    public IReadOnlyList<string> AllNames => [.. Names.Values];
}
