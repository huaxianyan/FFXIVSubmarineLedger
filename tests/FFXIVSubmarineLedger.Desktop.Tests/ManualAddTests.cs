using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>Manual entry has to book one record per filled submarine, exactly like recognition.</summary>
public sealed class ManualAddTests
{
    [Fact]
    public async Task Save_BooksOneRecordPerFilledSubmarine()
    {
        var records = new CapturingRecords();
        var submarines = new TwoSubmarines(Sample.Character.Id);
        var viewModel = new ManualAddViewModel(
            Sample.Characters,
            submarines,
            records,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()),
            new NoIcons());

        await viewModel.LoadAsync();

        Assert.Equal(2, viewModel.Sections.Count);

        ManualSubmarineSection first = viewModel.Sections[0];
        first.AddRowCommand.Execute(null);
        first.Rows[0].SelectedItem = viewModel.Items.First(x => x.Entry.CanBeHq);
        first.Rows[0].Quantity = 4;

        ManualSubmarineSection second = viewModel.Sections[1];
        second.AddRowCommand.Execute(null);
        second.Rows[0].SelectedItem = viewModel.Items.First(x => x.Entry.CanBeHq);
        second.Rows[0].Quantity = 2;

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.StatusMessage);
        Assert.Equal(2, records.Saved.Count);
        Assert.Equal([submarines.First.Id, submarines.Second.Id], records.Saved.Select(x => x.SubmarineId));
        Assert.All(records.Saved, record => Assert.Equal(Sample.Character.Id, record.CharacterId));
        Assert.Equal([4L, 2L], records.Saved.Select(x => x.Items.Sum(i => (long)i.Quantity)));
    }

    [Fact]
    public async Task Save_SkipsSubmarinesWithoutLines()
    {
        var records = new CapturingRecords();
        var submarines = new TwoSubmarines(Sample.Character.Id);
        var viewModel = new ManualAddViewModel(
            Sample.Characters,
            submarines,
            records,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()),
            new NoIcons());

        await viewModel.LoadAsync();

        viewModel.Sections[1].AddRowCommand.Execute(null);
        viewModel.Sections[1].Rows[0].SelectedItem = viewModel.Items.First();
        viewModel.Sections[1].Rows[0].Quantity = 1;

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Single(records.Saved);
        Assert.Equal(submarines.Second.Id, records.Saved[0].SubmarineId);
    }

    [Fact]
    public async Task Save_WithNothingFilled_KeepsDialogOpen()
    {
        var records = new CapturingRecords();
        var viewModel = new ManualAddViewModel(
            Sample.Characters,
            new TwoSubmarines(Sample.Character.Id),
            records,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()),
            new NoIcons());

        await viewModel.LoadAsync();

        bool? closed = null;
        viewModel.CloseRequested += (_, saved) => closed = saved;

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Null(closed);
        Assert.Empty(records.Saved);
        Assert.NotEmpty(viewModel.StatusMessage);
    }

    /// <summary>Tests never download: an empty icon is a valid state for the picker.</summary>
    private sealed class NoIcons : IItemIconSource
    {
        public Task<Avalonia.Media.Imaging.Bitmap?> GetAsync(uint itemId, CancellationToken ct = default) =>
            Task.FromResult<Avalonia.Media.Imaging.Bitmap?>(null);
    }

    private sealed class CapturingRecords : ILootRecordRepository
    {
        public List<LootRecord> Saved { get; } = [];

        public Task<IReadOnlyList<LootRecord>> ListAsync(
            DateOnly? from = null, DateOnly? to = null, Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LootRecord>>([]);

        public Task<LootRecord?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<LootRecord?>(null);

        public Task AddAsync(LootRecord record, CancellationToken ct = default)
        {
            Saved.Add(record);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IReadOnlyList<LootRecord> records, CancellationToken ct = default)
        {
            Saved.AddRange(records);
            return Task.CompletedTask;
        }

        public Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class TwoSubmarines(Guid characterId) : ISubmarineRepository
    {
        public Task SetCountedAsync(Guid id, bool counted, CancellationToken ct = default) => Task.CompletedTask;

        public Submarine First { get; } = new()
        {
            Id = Guid.NewGuid(), CharacterId = characterId, Name = "Blackberry", SortOrder = 0,
        };

        public Submarine Second { get; } = new()
        {
            Id = Guid.NewGuid(), CharacterId = characterId, Name = "Blueberry", SortOrder = 1,
        };

        public Task<IReadOnlyList<Submarine>> ListAsync(
            Guid? owner = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Submarine>>([First, Second]);

        public Task<Submarine?> FindByNameAsync(
            Guid owner, string name, CancellationToken ct = default) =>
            Task.FromResult<Submarine?>(First.Name == name ? First : Second.Name == name ? Second : null);

        public Task AddAsync(Submarine submarine, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddRosterAsync(Character character, IReadOnlyList<Submarine> submarines, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(Submarine submarine, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;

        public Task RenameAsync(IReadOnlyList<SubmarineRename> renames, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SaveRosterAsync(
            Character character,
            bool updateCharacter,
            IReadOnlyList<Guid> deletions,
            IReadOnlyList<SubmarineRename> renames,
            IReadOnlyList<Submarine> additions,
            CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
