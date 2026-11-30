using FFXIVSubmarineLedger.Infrastructure.Parsing;

namespace FFXIVSubmarineLedger.Domain.Tests.Recognition;

public sealed class JapaneseLogLineParserTests
{
    [Theory]
    // Both lines come from a real chat-box memory read (character name replaced). They lack the ▶
    // mark seen in screenshots and use a nearly halfwidth x; the parser must accept both shapes.
    [InlineData("[16:11] テストさんは転送網利用券:蒼天街×10を入手した。", "転送網利用券:蒼天街", 10)]
    // Direct chat reads spell HQ as a name suffix [HQ] (screenshots render a round mark); it must not sneak into the name.
    [InlineData("[10:45] テストさんはルビー[HQ]×29を入手した。", "ルビー", 29)]
    [InlineData("[11:40] テストさんは p沈没船の高級首飾りX5を入手した。", "沈没船の高級首飾り", 5)]
    [InlineData("[11:40] テストさんは p海産油脂X 3を入手した。", "海産油脂", 3)]
    [InlineData("[11:41] テストさんは pルビー※ 30を入手した。", "ルビー", 30)]
    [InlineData("[11:41] テストさんは pエメラルド29を入手 した。", "エメラルド", 29)]
    [InlineData("[11:41] テストさんは p沈没船の指輪 X4を入手した。", "沈没船の指輪", 4)]
    // Real screenshot from 2026-11-22: the link mark OCR'd as "5"/"5p", the x as katakana shapes.
    [InlineData("[11:41] テストさんは 5ルビーメ27を入手した。", "ルビー", 27)]
    [InlineData("[11:41] テストさんは 5pエメラルドで 30を入手した。", "エメラルド", 30)]
    [InlineData("[11:41] テストさんは pルビー※ぶ27を入手した。", "ルビー", 27)]
    [InlineData("[11:41] テストさんは 5スターサファイアメメ27を入手した。", "スターサファイア", 27)]
    public void TryParse_ReadsItemAndQuantityThroughOcrNoise(string line, string item, int quantity)
    {
        Assert.True(JapaneseLogLineParser.TryParse(line, out LootLine parsed));
        Assert.Equal(item, parsed.ItemText);
        Assert.Equal(quantity, parsed.Quantity);
        Assert.Equal(line, parsed.RawLine);
    }

    [Theory]
    [InlineData("[11:41] Tiina Branfordは 沈没船の指輪×4を入手した。", "TiinaBranford")]
    [InlineData("[11:41] Tiina Branford はルビー×4を入手した。", "TiinaBranford")]
    [InlineData("[11:41] テストさんはルビー×4を入手した。", "テスト")]
    public void TryParse_TakesTheCharacterNameAsTheOwner(string line, string owner)
    {
        Assert.True(JapaneseLogLineParser.TryParse(line, out LootLine parsed));
        Assert.Equal(owner, parsed.ActorName);
    }

    [Fact]
    public void TryParse_RejectsALineWithoutAnActor()
    {
        // Subject-less prize lines ("...no kouhin to shite") are not voyage loot and must not be attributed by guessing.
        Assert.False(JapaneseLogLineParser.TryParse(
            "[11:41] 沈没船の指輪×4を入手した。",
            out _));
    }

    [Fact]
    public void TryParse_SeesTheHighQualitySuffixUsedByTheChatLog()
    {
        Assert.True(JapaneseLogLineParser.TryParse(
            "[10:45] テストさんはルビー[HQ]×29を入手した。",
            out LootLine parsed));

        Assert.Equal("ルビー", parsed.ItemText);
        Assert.Equal(29, parsed.Quantity);
        Assert.True(parsed.LooksHighQuality);
    }

    [Fact]
    public void TryParse_SeesTheHighQualityMarkerBeforeTheQuantity()
    {
        // OCR turned the HQ mark into a kana character.
        Assert.True(JapaneseLogLineParser.TryParse(
            "[11:41] テストさんは pbゴールドインゴットで 25を入手した。",
            out LootLine parsed));

        Assert.Equal("ゴールドインゴット", parsed.ItemText);
        Assert.Equal(25, parsed.Quantity);
        Assert.True(parsed.LooksHighQuality);
    }

    [Theory]
    [InlineData("[11:40] 潜水艦「Strawberry」の探索完了を確認しました", "Strawberry")]
    // The bottom log lines sit on bright scenery with translucency; OCR often misreads the first
// character, yet the submarine name must still come out.
    [InlineData("[11:41] 替水艦「Cranberry」の探索完了を確認しました", "Cranberry")]
    [InlineData("[11:41] 深水艦「Cranberry」の探索完了を確認しました", "Cranberry")]
    // Whitespace is stripped before parsing, so spaced names arrive without spaces; attribution uses
// the same normalization and is unaffected.
    [InlineData("[11:41] 潜水艦「Black berry」の探索完了を確認しました。", "Blackberry")]
    public void TryParseSubmarineReturn_ReadsTheSubmarineName(string line, string expected)
    {
        Assert.True(JapaneseLogLineParser.TryParseSubmarineReturn(line, out string name));
        Assert.Equal(expected, name);
    }

    [Theory]
    [InlineData("[11:40] 潜水艦「テスト」が出港しました")]
    [InlineData("[11:40] テストさんは p沈没船の指輪X4を入手した。")]
    [InlineData("")]
    public void TryParseSubmarineReturn_IgnoresOtherLines(string line)
    {
        Assert.False(JapaneseLogLineParser.TryParseSubmarineReturn(line, out _));
    }

    [Theory]
    [InlineData("[11:40] 潜水艦「テスト」の探索完了を確認しました")]
    [InlineData("[11:40] pシャーク級艦尾を修理しました")]
    [InlineData("[11:40] 潜水艦「テスト」が出港しました")]
    [InlineData("[11:40] テストさんは p沈没船の指輪を入手した。")]
    // Subject-less prize lines in real chat must never count as loot.
    [InlineData("[16:09] クポフォーチュンの景品として、マジックプリズム:フォルタン×10を入手しました。")]
    [InlineData("")]
    public void TryParse_IgnoresLinesThatAreNotLoot(string line)
    {
        Assert.False(JapaneseLogLineParser.TryParse(line, out _));
    }
}
