using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Domain.Tests.Records;

public sealed class LootStatisticsTests
{
    [Fact]
    public void Compute_ReturnsZerosWhenThereAreNoRecords()
    {
        LootStatisticsSnapshot stats = LootStatistics.Compute([]);

        Assert.Equal(0, stats.TotalValue);
        Assert.Equal(0, stats.OperatingDays);
        Assert.Null(stats.FirstDate);
        Assert.Empty(stats.ItemsByValue);
    }

    [Fact]
    public void Compute_DividesByTheCalendarSpanNotByRecordCount()
    {
        // Jan 1 to Jan 10: 10 days, under one natural month.
        var records = new List<LootRecord>
        {
            Record(new DateOnly(2026, 1, 1), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 1, 10), ("沈没船の指輪", 8000, 1)),
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        Assert.Equal(16000, stats.TotalValue);
        Assert.Equal(10, stats.OperatingDays);
        Assert.Equal(1600, stats.AveragePerDay);
        Assert.Null(stats.AveragePerMonthExpected);
        Assert.Null(stats.AveragePerYearExpected);
        Assert.Null(stats.AveragePerMonthActual);
        Assert.Null(stats.AveragePerYearActual);
    }

    [Fact]
    public void Compute_ShowsMonthlyEstimateAfterOneFullMonth()
    {
        // Jan 1 to Feb 1: all of January plus one day of February. The partial month counts as
        // 1/28 of a month, not as a whole one.
        var records = new List<LootRecord>
        {
            Record(new DateOnly(2026, 1, 1), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 2, 1), ("沈没船の指輪", 8000, 1)),
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        Assert.Equal(16000 / (1 + 1.0 / 28), stats.AveragePerMonthExpected!.Value, precision: 6);

        // 32 days: still short of the yearly estimate's 45-day floor.
        Assert.Null(stats.AveragePerYearExpected);
    }

    [Fact]
    public void Compute_WeightsPartialMonthsByDaysCovered()
    {
        // 2026-10-28 to 2026-12-01: 4 days of October, all of November, 1 day of December.
        // Charging those as three whole months understated the estimate by a wide margin.
        var records = new List<LootRecord>
        {
            Record(new DateOnly(2026, 10, 28), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 11, 15), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 12, 1), ("沈没船の指輪", 8000, 1)),
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        double months = (4.0 / 31) + 1 + (1.0 / 31);
        Assert.Equal(24000 / months, stats.AveragePerMonthExpected!.Value, precision: 6);

        // Only November is a complete month, so the actual figure is November's own total.
        Assert.Equal(8000, stats.AveragePerMonthActual!.Value, precision: 6);

        // Neither a complete year, nor even 45 days of data.
        Assert.Null(stats.AveragePerYearExpected);
        Assert.Null(stats.AveragePerYearActual);
    }

    [Fact]
    public void Compute_YearlyEstimateStartsAtFortyFiveDays()
    {
        var fortyFour = new List<LootRecord>
        {
            Record(new DateOnly(2026, 1, 1), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 2, 13), ("沈没船の指輪", 8000, 1)),
        };

        var fortyFive = new List<LootRecord>
        {
            Record(new DateOnly(2026, 1, 1), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 2, 14), ("沈没船の指輪", 8000, 1)),
        };

        Assert.Equal(44, LootStatistics.Compute(fortyFour).OperatingDays);
        Assert.Null(LootStatistics.Compute(fortyFour).AveragePerYearExpected);

        Assert.Equal(45, LootStatistics.Compute(fortyFive).OperatingDays);
        Assert.NotNull(LootStatistics.Compute(fortyFive).AveragePerYearExpected);
    }

    [Fact]
    public void Compute_YearlyEstimateTracksTheDailyPace()
    {
        // The estimate is total / fractional years, which is the daily pace times 365.
        var records = new List<LootRecord>
        {
            Record(new DateOnly(2026, 1, 1), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 6, 1), ("沈没船の指輪", 8000, 1)),
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        Assert.Equal(stats.AveragePerDay * 365, stats.AveragePerYearExpected!.Value, precision: 6);
    }

    [Fact]
    public void Compute_CountsMonthsAndYearsAcrossBoundaries()
    {
        var records = new List<LootRecord>
        {
            Record(new DateOnly(2025, 11, 20), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2025, 12, 15), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 2, 5), ("沈没船の指輪", 8000, 1)),
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        // 11 days of November, all of December and January, 5 days of February.
        double months = (11.0 / 30) + 1 + 1 + (5.0 / 28);
        Assert.Equal(24000 / months, stats.AveragePerMonthExpected!.Value, precision: 6);

        // 78 days clears the yearly estimate floor.
        double years = (42.0 / 365) + (36.0 / 365);
        Assert.Equal(24000 / years, stats.AveragePerYearExpected!.Value, precision: 6);

        // December and January are complete; only December has records.
        Assert.Equal(4000, stats.AveragePerMonthActual!.Value, precision: 6);
        Assert.Null(stats.AveragePerYearActual);
    }

    [Fact]
    public void Compute_ActualYearlyAverageNeedsACompleteYear()
    {
        var records = new List<LootRecord>
        {
            Record(new DateOnly(2025, 1, 1), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2025, 12, 31), ("沈没船の指輪", 8000, 1)),
            Record(new DateOnly(2026, 6, 1), ("沈没船の指輪", 8000, 1)),
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        // 2025 is complete; 2026 stops in June.
        Assert.Equal(16000, stats.AveragePerYearActual!.Value, precision: 6);
    }

    [Fact]
    public void Compute_MergesHighQualityAndNormalQualityUnderOneItem()
    {
        var record = new LootRecord
        {
            Date = new DateOnly(2026, 10, 27),
            Items =
            [
                new LootItem { ItemId = 5189, ItemName = "エメラルド", Quantity = 29, IsHighQuality = true, UnitPrice = 3 },
                new LootItem { ItemId = 5189, ItemName = "エメラルド", Quantity = 27, IsHighQuality = false, UnitPrice = 2 },
                new LootItem { ItemId = 22507, ItemName = "沈没船の高級首飾り", Quantity = 5, UnitPrice = 34500 },
            ],
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute([record]);

        LootStatisticsItem gem = stats.ItemsByValue.Single(x => x.ItemName == "エメラルド");
        Assert.Equal(56, gem.Quantity);
        Assert.Equal(141, gem.TotalValue);

        // Value descending: the necklace first.
        Assert.Equal("沈没船の高級首飾り", stats.ItemsByValue[0].ItemName);
        Assert.Equal(100.0 * 141 / 172641, gem.SharePercent, precision: 6);
        Assert.Equal(100, stats.ItemsByValue.Sum(x => x.SharePercent), precision: 6);
    }

    [Fact]
    public void Compute_SplitsTotalsByCharacter()
    {
        Guid alice = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid bob = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var records = new List<LootRecord>
        {
            new() { CharacterId = alice, Date = new DateOnly(2026, 10, 27), Items = [new LootItem { ItemName = "エメラルド", Quantity = 10, UnitPrice = 2 }] },
            new() { CharacterId = bob, Date = new DateOnly(2026, 10, 27), Items = [new LootItem { ItemName = "エメラルド", Quantity = 30, UnitPrice = 2 }] },
            new() { CharacterId = bob, Date = new DateOnly(2026, 10, 28), Items = [new LootItem { ItemName = "エメラルド", Quantity = 40, UnitPrice = 2 }] },
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        Assert.Equal(2, stats.ByCharacter.Count);
        Assert.Equal(bob, stats.ByCharacter[0].CharacterId);
        Assert.Equal(140, stats.ByCharacter[0].TotalValue);
        Assert.Equal(2, stats.ByCharacter[0].RecordCount);
        Assert.Equal(20, stats.ByCharacter[1].TotalValue);
        Assert.Equal(100, stats.ByCharacter.Sum(x => x.SharePercent), precision: 6);
    }

    [Fact]
    public void Compute_SplitsTotalsBySubmarineAndKeepsUnattributedLoot()
    {
        Guid first = Guid.Parse("44444444-4444-4444-4444-444444444441");
        Guid second = Guid.Parse("44444444-4444-4444-4444-444444444442");

        var records = new List<LootRecord>
        {
            new()
            {
                Date = new DateOnly(2026, 10, 27),
                SubmarineId = first,
                Items = [new LootItem { ItemName = "エメラルド", Quantity = 10, UnitPrice = 2 }],
            },
            new()
            {
                Date = new DateOnly(2026, 10, 27),
                SubmarineId = second,
                Items = [new LootItem { ItemName = "エメラルド", Quantity = 40, UnitPrice = 2 }],
            },
            new()
            {
                Date = new DateOnly(2026, 10, 27),
                Items = [new LootItem { ItemName = "エメラルド", Quantity = 5, UnitPrice = 2 }],
            },
        };

        LootStatisticsSnapshot stats = LootStatistics.Compute(records);

        Assert.Equal(3, stats.BySubmarine.Count);
        Assert.Equal(second, stats.BySubmarine[0].SubmarineId);
        Assert.Equal(80, stats.BySubmarine[0].TotalValue);
        // Old records without submarine attribution must appear, never silently dropped.
        Assert.Contains(stats.BySubmarine, x => x.SubmarineId is null && x.TotalValue == 10);
    }

    private static LootRecord Record(DateOnly date, params (string Name, int UnitPrice, int Quantity)[] items)
    {
        return new LootRecord
        {
            Date = date,
            Items =
            [
                .. items.Select(x => new LootItem
                {
                    ItemName = x.Name,
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice,
                }),
            ],
        };
    }
}
