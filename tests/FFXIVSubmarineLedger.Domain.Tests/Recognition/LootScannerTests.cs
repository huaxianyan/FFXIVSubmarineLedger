using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;

namespace FFXIVSubmarineLedger.Domain.Tests.Recognition;

public sealed class LootScannerTests
{
    private static readonly ItemCatalog Catalog = new(
    [
        TestCatalogData.Item(22507, "沈没船の高級首飾り", 34500, false),
        TestCatalogData.Item(22500, "沈没船の指輪", 8000, false),
        TestCatalogData.Item(23222, "海産油脂", 1, false),
        TestCatalogData.Item(5189, "エメラルド", 2, true),
        TestCatalogData.Item(5069, "ゴールドインゴット", 4, true),
        TestCatalogData.Item(5187, "ルビー", 2, true),
    ]);

    [Fact]
    public void Scan_CollectsLootLinesAndSkipsEverythingElse()
    {
        string[] lines =
        [
            "[11:40] テストさんは p沈没船の高級首飾りX5を入手した。",
            "[11:40] 潜水艦「テスト」の探索完了を確認しました",
            "[11:40] pシャーク級艦尾を修理しました",
            "[11:41] テストさんは pエメラルド29を入手 した。",
        ];

        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(lines, Catalog);

        Assert.Equal(2, loot.Count);
        Assert.Equal([1, 4], loot.Select(x => x.LineNumber));
        Assert.Equal(172500, loot[0].Subtotal);
        Assert.Equal(58, loot[1].Subtotal);
    }

    [Fact]
    public void Scan_CorrectsTheItemNameThatOcrGotOneCharacterWrong()
    {
        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(
            ["[11:40] テストさんは p沈没船の高級括飾りX5を入手した。"],
            Catalog);

        RecognizedLoot entry = Assert.Single(loot);
        Assert.True(entry.IsKnown);
        Assert.Equal("沈没船の高級首飾り", entry.ItemName);
        Assert.Equal(22507u, entry.ItemId);
        Assert.Equal(34500, entry.UnitPrice);
    }

    [Fact]
    public void Scan_FlagsAnItemNameThatFitsMoreThanOneEntry()
    {
        // Both candidates sit at edit distance 1; silently picking one is not allowed.
        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(
            ["[11:40] テストさんは p沈没船の高級括飾りX5を入手した。"],
            new ItemCatalog(
            [
                TestCatalogData.Item(22506, "沈没船の高級耳飾り", 30000, false),
                TestCatalogData.Item(22507, "沈没船の高級首飾り", 34500, false),
            ]));

        RecognizedLoot entry = Assert.Single(loot);
        Assert.True(entry.IsAmbiguous);
        Assert.Equal(2, entry.Candidates.Count);

        // The default candidate is the higher-priced one.
        Assert.Equal("沈没船の高級首飾り", entry.ItemName);
        Assert.Equal(34500, entry.UnitPrice);
    }

    [Fact]
    public void Scan_AppliesTheHighQualityPriceOnlyWhereTheItemCanBeHighQuality()
    {
        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(
            [
                // This item can be HQ: NQ 4 -> HQ 5.
                "[11:41] テストさんは pbゴールドインゴットで 25を入手した。",
                // This item cannot be HQ: the extra mark is an OCR misread, priced as NQ.
                "[11:41] テストさんは p沈没船の指輪で 4を入手した。",
            ],
            Catalog);

        Assert.Equal(2, loot.Count);
        Assert.True(loot[0].IsHighQuality);
        Assert.Equal(5, loot[0].UnitPrice);
        Assert.False(loot[1].IsHighQuality);
        Assert.Equal(8000, loot[1].UnitPrice);
    }

    [Fact]
    public void Scan_AssignsLootToTheSubmarineNamedAfterIt()
    {
        // In the log the submarine name follows its loot batch, so attribution goes to the previous batch.
        string[] lines =
        [
            "[11:40] テストさんは p沈没船の高級首飾りX5を入手した。",
            "[11:40] テストさんは p海産油脂X 3を入手した。",
            "[11:40] 潜水艦「Strawberry」の探索完了を確認しました",
            "[11:40] 潜水艦「Strawberry」が出港しました",
            "[11:41] テストさんは pルビー※ 30を入手した。",
            "[11:41] 潜水艦「Blackberry」の探索完了を確認しました",
        ];

        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(lines, Catalog);

        Assert.Equal(3, loot.Count);
        Assert.All(loot.Take(2), entry => Assert.Equal("Strawberry", entry.SubmarineName));
        Assert.Equal("Blackberry", loot[2].SubmarineName);
    }

    [Fact]
    public void Scan_LeavesLootWithoutAMatchingReturnUnattributed()
    {
        // Voyage done but the "complete" line has not scrolled in (or was pushed out).
        string[] lines =
        [
            "[11:40] テストさんは p沈没船の指輪X4を入手した。",
            "[11:41] 潜水艦「Strawberry」の探索完了を確認しました",
            "[11:42] テストさんは pルビー×30を入手した。",
        ];

        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(lines, Catalog);

        Assert.Equal(2, loot.Count);
        Assert.Equal("Strawberry", loot[0].SubmarineName);
        Assert.Null(loot[1].SubmarineName);
    }

    [Fact]
    public void Scan_ReadsTheChatLogFormEndToEnd()
    {
        // A real chat-box batch: HQ as a [HQ] suffix, submarine name after the loot lines.
        string[] lines =
        [
            "[10:45] テストさんはルビー×28を入手した。",
            "[10:45] テストさんはルビー[HQ]×29を入手した。",
            "[10:45] 潜水艦「Strawberry」の探索完了を確認しました。",
        ];

        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(lines, Catalog);

        Assert.Equal(2, loot.Count);
        Assert.False(loot[0].IsHighQuality);
        Assert.Equal(2, loot[0].UnitPrice);

        Assert.True(loot[1].IsHighQuality);
        Assert.Equal(3, loot[1].UnitPrice);
        Assert.Equal("Strawberry", loot[1].SubmarineName);
    }

    [Fact]
    public void Scan_KeepsUnknownItemsWithoutInventingAPrice()
    {
        RecognizedLoot entry = Assert.Single(
            LootScanner.Scan(["[11:41] テストさんは p謎の巻物X3を入手した。"], Catalog));

        Assert.False(entry.IsKnown);
        Assert.Equal("謎の巻物", entry.ItemName);
        Assert.Equal(3, entry.Quantity);
        Assert.Equal(0, entry.UnitPrice);
        Assert.Equal(0, entry.Subtotal);
    }
}
