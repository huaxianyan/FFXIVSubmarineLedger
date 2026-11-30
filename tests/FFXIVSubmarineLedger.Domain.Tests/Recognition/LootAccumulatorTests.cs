using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;

namespace FFXIVSubmarineLedger.Domain.Tests.Recognition;

public sealed class LootAccumulatorTests
{
    private const string NecklaceLine = "[10:45] テストさんは沈没船の高級首飾り×5を入手した。";

    [Fact]
    public void TakeNew_ReturnsEverythingOnceThenNothing()
    {
        var accumulator = new LootAccumulator();
        IReadOnlyList<RecognizedLoot> entries = [Entry("Strawberry", NecklaceLine)];

        Assert.Single(accumulator.TakeNew(entries));
        Assert.Empty(accumulator.TakeNew(entries));
    }

    [Fact]
    public void TakeNew_KeepsIdenticalLinesThatBelongToDifferentSubmarines()
    {
        // A real bug: the identical loot line text appears under two submarines, and text-only dedup
        // swallowed the second submarine's entry, moving its money to the first.
        var accumulator = new LootAccumulator();
        IReadOnlyList<RecognizedLoot> entries =
        [
            Entry("Blackberry", NecklaceLine),
            Entry("Cranberry", NecklaceLine),
        ];

        IReadOnlyList<RecognizedLoot> fresh = accumulator.TakeNew(entries);

        Assert.Equal(2, fresh.Count);
        Assert.Equal(["Blackberry", "Cranberry"], fresh.Select(x => x.SubmarineName));
        Assert.Empty(accumulator.TakeNew(entries));
    }

    [Fact]
    public void TakeNew_CountsRepeatsInsideTheSameSubmarine()
    {
        var accumulator = new LootAccumulator();
        IReadOnlyList<RecognizedLoot> one = [Entry("Blackberry", NecklaceLine)];
        IReadOnlyList<RecognizedLoot> two = [Entry("Blackberry", NecklaceLine), Entry("Blackberry", NecklaceLine)];

        Assert.Single(accumulator.TakeNew(one));
        Assert.Single(accumulator.TakeNew(two));
        Assert.Empty(accumulator.TakeNew(two));
    }

    [Fact]
    public void TakeNew_HandlesTheRingBufferDroppingTheOldestLines()
    {
        var accumulator = new LootAccumulator();
        accumulator.TakeNew([Entry("Strawberry", NecklaceLine), Entry("Blackberry", NecklaceLine)]);

        // Once the ring is full the earliest lines are pushed out and the whole content shifts forward.
        IReadOnlyList<RecognizedLoot> shifted =
        [
            Entry("Blackberry", NecklaceLine),
            Entry("Blueberry", NecklaceLine),
        ];

        IReadOnlyList<RecognizedLoot> fresh = accumulator.TakeNew(shifted);

        Assert.Equal("Blueberry", Assert.Single(fresh).SubmarineName);
    }

    [Fact]
    public void TakeNew_DeliversALineOnceItsSubmarineIsKnown()
    {
        var accumulator = new LootAccumulator();

        Assert.Empty(accumulator.TakeNew([]));

        IReadOnlyList<RecognizedLoot> withSub = [Entry("Cranberry", NecklaceLine)];
        Assert.Single(accumulator.TakeNew(withSub));
    }

    private static RecognizedLoot Entry(string submarine, string rawLine) => new(
        LineNumber: 1,
        ItemText: "沈没船の高級首飾り",
        Item: TestCatalogData.Item(22507, "沈没船の高級首飾り", 34500, false),
        Candidates: [],
        ItemName: "沈没船の高級首飾り",
        ItemId: 22507,
        Quantity: 5,
        IsHighQuality: false,
        UnitPrice: 34500,
        CharacterName: "Tiina Branford",
        SubmarineName: submarine,
        RawLine: rawLine);
}
