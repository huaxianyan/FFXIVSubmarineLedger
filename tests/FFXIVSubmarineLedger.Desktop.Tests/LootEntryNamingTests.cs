using Avalonia.Headless.XUnit;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// The stored item name must be independent of the UI language. This once took the display name:
/// booking under a Chinese UI stored one spelling, a Japanese UI another — the same item carried
/// two names in the database.
/// </summary>
[Collection(LocalizationCollection.Name)]
public sealed class LootEntryNamingTests
{
    private static readonly LootCatalogEntry Platinum = new(
        9360,
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ja"] = "プラチナインゴット",
            ["zh-Hans"] = "白金锭",
        },
        4,
        true);

    [AvaloniaFact]
    public void EntryStoresTheCanonicalNameWhateverTheUiLanguage()
    {
        try
        {
            Loc.Instance.SetLanguage("zh-Hans");
            LootRowViewModel chinese = Row();
            Assert.Equal("白金锭", chinese.ItemName);
            Assert.Equal("プラチナインゴット", chinese.ToEntry().ItemName);
            Assert.Equal(9360u, chinese.ToEntry().ItemId);

            Loc.Instance.SetLanguage("ja");
            LootRowViewModel japanese = Row();
            Assert.Equal("プラチナインゴット", japanese.ItemName);
            Assert.Equal("プラチナインゴット", japanese.ToEntry().ItemName);
        }
        finally
        {
            Loc.Instance.SetLanguage("zh-Hans");
        }
    }

    [AvaloniaFact]
    public void ItemOutsideTheCatalogKeepsTheRecognizedText()
    {
        var unknown = new RecognizedLoot(
            LineNumber: 1,
            ItemText: "プラチナインゴット",
            Item: null,
            Candidates: [],
            ItemName: "プラチナインゴット",
            ItemId: 0,
            Quantity: 20,
            IsHighQuality: false,
            UnitPrice: 4,
            CharacterName: "Tiina Branford",
            SubmarineName: "Blackberry",
            RawLine: "テスト");

        var row = new LootRowViewModel(unknown, [], null, [new SubmarineChoice(string.Empty)]);
        row.UnitPriceOverride = 4;

        Assert.Equal("プラチナインゴット", row.ToEntry().ItemName);
        Assert.Equal(0u, row.ToEntry().ItemId);
        Assert.True(row.ToEntry().IsUnknown);
    }

    private static LootRowViewModel Row()
    {
        var loot = new RecognizedLoot(
            LineNumber: 1,
            ItemText: "プラチナインゴット",
            Item: Platinum,
            Candidates: [],
            ItemName: "プラチナインゴット",
            ItemId: 9360,
            Quantity: 20,
            IsHighQuality: false,
            UnitPrice: 4,
            CharacterName: "Tiina Branford",
            SubmarineName: "Blackberry",
            RawLine: "テスト");

        return new LootRowViewModel(loot, [], null, [new SubmarineChoice(string.Empty)]);
    }
}
