using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// The two average modes must read from the same snapshot: switching is a display toggle, and the
/// estimated figure is never what the actual mode shows.
/// </summary>
public sealed class StatisticsAverageModeTests
{
    [Fact]
    public async Task SwitchingModes_ShowsTheEstimateThenTheCompleteMonthTotal()
    {
        StatisticsPageViewModel viewModel = new(
            new ThreeMonthRecords(),
            Sample.SubmarineRepository,
            Sample.Characters,
            () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));

        await viewModel.LoadAsync();

        Assert.True(viewModel.IsExpectedMode);

        // 24,000 over 4/31 + 1 + 1/31 months.
        double months = (4.0 / 31) + 1 + (1.0 / 31);
        Assert.Equal(24000 / months, viewModel.AveragePerMonthValue!.Value, precision: 6);

        string expectedTitle = viewModel.MonthAverageTitle;

        viewModel.IsExpectedMode = false;

        Assert.False(viewModel.IsExpectedMode);
        Assert.True(viewModel.IsActualMode);

        // Only November is complete, and it holds a single 8,000 record.
        Assert.Equal(8000, viewModel.AveragePerMonthValue!.Value, precision: 6);
        Assert.NotEqual(expectedTitle, viewModel.MonthAverageTitle);

        // Neither mode has a yearly figure here: 35 days is under the estimate floor and under a year.
        Assert.Null(viewModel.AveragePerYearValue);
    }

    [Fact]
    public async Task ActualMode_ShowsAReasonWhenNoMonthIsComplete()
    {
        StatisticsPageViewModel viewModel = new(
            new SameMonthRecords(),
            Sample.SubmarineRepository,
            Sample.Characters,
            () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));

        await viewModel.LoadAsync();
        viewModel.IsExpectedMode = false;

        Assert.Null(viewModel.AveragePerMonthValue);
        Assert.Equal("—", viewModel.AveragePerMonthLabel);
        Assert.NotEmpty(viewModel.AveragePerMonthDetailLabel);
    }

    private sealed class ThreeMonthRecords : ILootRecordRepository
    {
        private static readonly List<LootRecord> Data =
        [
            Day(new DateOnly(2026, 10, 28)),
            Day(new DateOnly(2026, 11, 15)),
            Day(new DateOnly(2026, 12, 1)),
        ];

        private static LootRecord Day(DateOnly date) => new()
        {
            CharacterId = Sample.Character.Id,
            Date = date,
            Items = [new LootItem { ItemId = 5189, ItemName = "エメラルド", Quantity = 1, UnitPrice = 8000 }],
        };

        public Task<IReadOnlyList<LootRecord>> ListAsync(
            DateOnly? from = null, DateOnly? to = null, Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LootRecord>>(Data);

        public Task<LootRecord?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<LootRecord?>(null);

        public Task AddAsync(LootRecord record, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddRangeAsync(IReadOnlyList<LootRecord> records, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class SameMonthRecords : ILootRecordRepository
    {
        private static readonly List<LootRecord> Data =
        [
            new()
            {
                CharacterId = Sample.Character.Id,
                Date = new DateOnly(2026, 10, 5),
                Items = [new LootItem { ItemId = 5189, ItemName = "エメラルド", Quantity = 1, UnitPrice = 8000 }],
            },
            new()
            {
                CharacterId = Sample.Character.Id,
                Date = new DateOnly(2026, 10, 9),
                Items = [new LootItem { ItemId = 5189, ItemName = "エメラルド", Quantity = 1, UnitPrice = 8000 }],
            },
        ];

        public Task<IReadOnlyList<LootRecord>> ListAsync(
            DateOnly? from = null, DateOnly? to = null, Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LootRecord>>(Data);

        public Task<LootRecord?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<LootRecord?>(null);

        public Task AddAsync(LootRecord record, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddRangeAsync(IReadOnlyList<LootRecord> records, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }
}
