using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Desktop.Views;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Drag reorder lands next to the chip under the pointer. Inserting before a chip that sits later
/// in the list has to account for the index shifting once the source is removed.
/// </summary>
public sealed class SubmarineOrderTests
{
    [Fact]
    public async Task MoveBeforeLaterChip_StopsInFrontOfIt()
    {
        Fixture fixture = await Fixture.LoadAsync();

        await fixture.Row.MoveSubmarineAsync(fixture.Row.Submarines[0], fixture.Row.Submarines[2], after: false);

        Assert.Equal(["Blueberry", "Blackberry", "Strawberry", "Mulberry"], fixture.Names());
    }

    [Fact]
    public async Task MoveAfterLaterChip_StopsBehindIt()
    {
        Fixture fixture = await Fixture.LoadAsync();

        await fixture.Row.MoveSubmarineAsync(fixture.Row.Submarines[0], fixture.Row.Submarines[2], after: true);

        Assert.Equal(["Blueberry", "Strawberry", "Blackberry", "Mulberry"], fixture.Names());
    }

    [Fact]
    public async Task MoveAfterEarlierChip_StopsBehindIt()
    {
        Fixture fixture = await Fixture.LoadAsync();

        await fixture.Row.MoveSubmarineAsync(fixture.Row.Submarines[3], fixture.Row.Submarines[1], after: true);

        Assert.Equal(["Blackberry", "Blueberry", "Mulberry", "Strawberry"], fixture.Names());
    }

    [AvaloniaFact]
    public async Task DraggingChipOntoAnotherChip_ReordersAndSaves()
    {
        Fixture fixture = await Fixture.LoadAsync();
        CharacterManagerView view = new() { DataContext = fixture.Manager };
        var window = new Window { Content = view, Width = 1100, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        try
        {
            Control source = Chip(view, "Blackberry");
            Control target = Chip(view, "Strawberry");

            // Grab the name area, not the checkbox sitting at the right end of the chip.
            Point from = source.TranslatePoint(new Point(6, source.Bounds.Height / 2), window) ?? default;
            Point to = target.TranslatePoint(new Point(target.Bounds.Width - 2, target.Bounds.Height / 2), window) ?? default;

            window.MouseDown(from, MouseButton.Left);
            window.MouseMove(to);
            Dispatcher.UIThread.RunJobs();

            // The chip under the pointer is what makes the drag visible; without it a held chip looks stuck.
            Canvas layer = view.FindControl<Canvas>("DragLayer")!;
            Assert.NotEmpty(layer.Children);

            window.MouseUp(to, MouseButton.Left);

            Dispatcher.UIThread.RunJobs();
            await Task.Delay(150);

            Assert.Equal(["Blueberry", "Strawberry", "Blackberry", "Mulberry"], fixture.Names());
            Assert.Equal(fixture.Row.Submarines.Select(x => x.Id), fixture.SavedOrder);
        }
        finally
        {
            window.Close();
        }
    }

    private static Control Chip(Visual root, string name) =>
        root.GetVisualDescendants()
            .OfType<Border>()
            .First(x => x.DataContext is SubmarineRowViewModel row && row.Name == name);

    private sealed class Fixture(CharacterManagerViewModel manager, Submarines subs)
    {
        public CharacterManagerViewModel Manager { get; } = manager;

        public CharacterRowViewModel Row => Manager.Rows[0];

        /// <summary>Ids the fake repository last received, so a reorder that never persisted fails.</summary>
        public IReadOnlyList<Guid> SavedOrder => subs.LastOrder;

        public static async Task<Fixture> LoadAsync()
        {
            Character owner = new() { Id = Guid.NewGuid(), Name = "Tiina Branford", World = "Titan" };
            Submarines subs = new(owner);
            Characters chars = new(owner);
            Records records = new();

            CharacterManagerViewModel manager = new(
                new CharacterService(chars),
                new RosterEditor(chars, subs, records),
                subs,
                records,
                () => null);

            await manager.LoadAsync();
            return new Fixture(manager, subs);
        }

        public string[] Names() => [.. Row.Submarines.Select(x => x.Name)];
    }

    private sealed class Submarines(Character owner) : ISubmarineRepository
    {
        private readonly List<Submarine> _items =
        [
            new() { Id = Guid.NewGuid(), CharacterId = owner.Id, Name = "Blackberry", SortOrder = 0 },
            new() { Id = Guid.NewGuid(), CharacterId = owner.Id, Name = "Blueberry", SortOrder = 1 },
            new() { Id = Guid.NewGuid(), CharacterId = owner.Id, Name = "Strawberry", SortOrder = 2 },
            new() { Id = Guid.NewGuid(), CharacterId = owner.Id, Name = "Mulberry", SortOrder = 3 },
        ];

        public Task<IReadOnlyList<Submarine>> ListAsync(Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Submarine>>(_items);

        public Task<Submarine?> FindByNameAsync(Guid characterId, string name, CancellationToken ct = default) =>
            Task.FromResult<Submarine?>(_items.FirstOrDefault(x => x.CharacterId == characterId && x.Name == name));

        public Task AddAsync(Submarine submarine, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddRosterAsync(Character character, IReadOnlyList<Submarine> submarines, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(Submarine submarine, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;

        public Task SetCountedAsync(Guid id, bool counted, CancellationToken ct = default) => Task.CompletedTask;

        public Task RenameAsync(IReadOnlyList<SubmarineRename> renames, CancellationToken ct = default) =>
            Task.CompletedTask;

        public IReadOnlyList<Guid> LastOrder { get; private set; } = [];

        public Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default)
        {
            List<Guid> order = [.. orderedIds];
            LastOrder = order;
            _items.Sort((left, right) => order.IndexOf(left.Id).CompareTo(order.IndexOf(right.Id)));
            return Task.CompletedTask;
        }

        public Task SaveRosterAsync(
            Character character,
            bool updateCharacter,
            IReadOnlyList<Guid> deletions,
            IReadOnlyList<SubmarineRename> renames,
            IReadOnlyList<Submarine> additions,
            CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class Characters(Character owner) : ICharacterRepository
    {
        public Task<IReadOnlyList<Character>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Character>>([owner]);

        public Task<Character?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Character?>(owner);

        public Task AddAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class Records : ILootRecordRepository
    {
        public Task<IReadOnlyList<LootRecord>> ListAsync(
            DateOnly? from = null, DateOnly? to = null, Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LootRecord>>([]);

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
