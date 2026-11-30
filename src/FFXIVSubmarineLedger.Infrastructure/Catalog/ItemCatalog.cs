using System.Text.Json;
using FFXIVSubmarineLedger.Domain.Catalog;

namespace FFXIVSubmarineLedger.Infrastructure.Catalog;

/// <summary>
/// Drop catalog. Prices and the HQ flag come from XIVAPI (<c>PriceLow</c> / <c>CanBeHq</c>);
/// per-language names are keyed by ItemId — Japanese names from XIVAPI, Simplified Chinese
/// names from ffxiv-datamining-cn's Item.csv. Shipped as readable JSON so users can inspect
/// and extend it; adding a language is just another key in <c>names</c>.
/// </summary>
public sealed class ItemCatalog
{
    private readonly Dictionary<uint, LootCatalogEntry> _byId;

    public ItemCatalog(IReadOnlyList<LootCatalogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        Entries = entries;
        _byId = [];

        foreach (LootCatalogEntry entry in entries)
        {
            if (!_byId.TryAdd(entry.ItemId, entry))
                throw new InvalidDataException($"掉落表里 ItemId {entry.ItemId} 重复了。");
        }
    }

    public IReadOnlyList<LootCatalogEntry> Entries { get; }

    /// <summary>Default location: <c>Data/items.json</c> next to the executable.</summary>
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Data", "items.json");

    public static ItemCatalog Load(string? path = null)
    {
        string resolved = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;

        if (!File.Exists(resolved))
            throw new FileNotFoundException($"找不到掉落表：{resolved}", resolved);

        string json = File.ReadAllText(resolved);
        ItemEntry[]? rows = JsonSerializer.Deserialize<ItemEntry[]>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip });

        if (rows is null || rows.Length == 0)
            throw new InvalidDataException($"掉落表是空的：{resolved}");

        foreach (ItemEntry row in rows.Where(x => x.Names is null || x.Names.Count == 0))
            throw new InvalidDataException($"掉落表里 ItemId {row.ItemId} 没有物名：{resolved}");

        return new ItemCatalog(
        [
            .. rows.Select(x => new LootCatalogEntry(
                x.ItemId,
                new Dictionary<string, string>(x.Names, StringComparer.OrdinalIgnoreCase),
                x.ShopPriceNq,
                x.CanBeHq)),
        ]);
    }

    public LootCatalogEntry? Find(uint itemId) => _byId.GetValueOrDefault(itemId);

    private sealed record ItemEntry(
        uint ItemId,
        Dictionary<string, string> Names,
        int ShopPriceNq,
        bool CanBeHq);
}
