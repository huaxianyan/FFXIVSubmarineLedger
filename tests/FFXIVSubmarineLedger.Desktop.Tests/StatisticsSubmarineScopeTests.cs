using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// A submarine switched off stops feeding the totals, while records with no submarine stay in:
/// a name the log did not carry is not the player's decision.
/// </summary>
public sealed class StatisticsSubmarineScopeTests
{
    [Fact]
    public async Task SwitchedOffSubmarine_LeavesTheTotalAndTheShareList()
    {
        Data data = new();

        StatisticsPageViewModel page = await BuildAsync(data);

        // 10,000 counted + 20,000 with no submarine. The levelling submarine's 1,000 is out.
        Assert.Contains("30,000", page.TotalDetailLabel);
        Assert.Contains(page.SubmarineShares, x => x.SubmarineName == "Blackberry");
        Assert.DoesNotContain(page.SubmarineShares, x => x.SubmarineName == "Blueberry");
    }

    [Fact]
    public async Task EverythingSwitchedOff_KeepsRecordsThatNameNoSubmarine()
    {
        Data data = new(allOff: true);

        StatisticsPageViewModel page = await BuildAsync(data);

        Assert.True(page.HasRecords);
        Assert.Contains("20,000", page.TotalDetailLabel);

        // Only the unassigned group is left: both submarines are off.
        Assert.Single(page.SubmarineShares);
        Assert.DoesNotContain(page.SubmarineShares, x => x.SubmarineName == "Blueberry");
    }

    [Fact]
    public async Task NoSwitchesTouched_CountsEveryRecord()
    {
        Data data = new(allOn: true);

        StatisticsPageViewModel page = await BuildAsync(data);

        Assert.Contains("31,000", page.TotalDetailLabel);
        Assert.Equal(3, page.SubmarineShares.Count);
    }

    private static async Task<StatisticsPageViewModel> BuildAsync(Data data)
    {
        StatisticsPageViewModel page = new(
            data.Records,
            data.Submarines,
            new CharacterService(data.Characters),
            () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));

        await page.LoadAsync();
        return page;
    }

    private sealed class Data
    {
        private static readonly Character Owner = new()
        {
            Id = Guid.NewGuid(),
            Name = "Tiina Branford",
            World = "Titan",
        };

        public Data(bool allOff = false, bool allOn = false)
        {
            List<Submarine> submarines =
            [
                new() { Id = Guid.NewGuid(), CharacterId = Owner.Id, Name = "Blackberry", IsCounted = true },
                new() { Id = Guid.NewGuid(), CharacterId = Owner.Id, Name = "Blueberry", IsCounted = false },
            ];

            if (allOff || allOn)
            {
                foreach (Submarine submarine in submarines)
                    submarine.IsCounted = allOn;
            }

            Submarines = new Subs(submarines);
            Characters = new Chars(Owner);
            Records = new Records(
            [
                Record(new DateOnly(2026, 11, 1), submarines[0].Id, 10_000),
                Record(new DateOnly(2026, 11, 2), submarines[1].Id, 1_000),
                Record(new DateOnly(2026, 11, 3), null, 20_000),
            ]);
        }

        public Records Records { get; }

        public Subs Submarines { get; }

        public Chars Characters { get; }

        private static LootRecord Record(DateOnly date, Guid? submarine, long price) => new()
        {
            CharacterId = Owner.Id,
            SubmarineId = submarine,
            Date = date,
            Items = [new LootItem { ItemId = 5189, ItemName = "エメラルド", Quantity = 1, UnitPrice = price }],
        };
    }

    private sealed class Records(List<LootRecord> items) : ILootRecordRepository
    {
        public Task<IReadOnlyList<LootRecord>> ListAsync(
            DateOnly? from = null, DateOnly? to = null, Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LootRecord>>(items);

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

    private sealed class Subs(List<Submarine> items) : ISubmarineRepository
    {
        public Task<IReadOnlyList<Submarine>> ListAsync(Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Submarine>>(items);

        public Task<Submarine?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Submarine?>(items.FirstOrDefault(x => x.Id == id));

        public Task AddAsync(Submarine submarine, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddRosterAsync(Character character, IReadOnlyList<Submarine> submarines, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(Submarine submarine, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;

        public Task SetCountedAsync(Guid id, bool counted, CancellationToken ct = default)
        {
            items.FirstOrDefault(x => x.Id == id)?.IsCounted = counted;
            return Task.CompletedTask;
        }

        public Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<Submarine?> FindByNameAsync(Guid characterId, string name, CancellationToken ct = default) =>
            Task.FromResult<Submarine?>(items.FirstOrDefault(x => x.CharacterId == characterId && x.Name == name));

        public Task SaveRosterAsync(
            Character character,
            bool updateCharacter,
            IReadOnlyList<Guid> deletions,
            IReadOnlyList<SubmarineRename> renames,
            IReadOnlyList<Submarine> additions,
            CancellationToken ct = default) => Task.CompletedTask;

        public Task RenameAsync(IReadOnlyList<SubmarineRename> renames, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class Chars(Character owner) : ICharacterRepository
    {
        public Task<IReadOnlyList<Character>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Character>>([owner]);

        public Task<Character?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Character?>(owner);

        public Task AddAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }
}
