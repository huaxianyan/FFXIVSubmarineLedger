using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// The ownership line above the confirm rows has four states, and the save button has to agree with it:
/// a banner that claims the batch is bookable while the button stays off is worse than either alone.
/// </summary>
public sealed class RecordsOwnershipStateTests
{
    private static readonly ItemCatalog Catalog = ItemCatalog.Load();

    [Fact]
    public async Task NoCharacters_ShowsTheHintWithoutALabel()
    {
        RecordsPageViewModel page = await BuildAsync(hasCharacters: false);

        Assert.True(page.ShowOwnershipBanner);
        Assert.False(page.ShowOwnershipLabel);
        Assert.Equal(Loc.Get("status.noCharacterHint"), page.OwnershipSummary);
    }

    [Fact]
    public async Task CharactersButNothingToBook_HidesTheBanner()
    {
        RecordsPageViewModel page = await BuildAsync(hasCharacters: true);

        Assert.False(page.ShowOwnershipBanner);
        Assert.False(page.ShowOwnershipLabel);
        Assert.Empty(page.OwnershipSummary);
        Assert.False(page.CanSave);
    }

    [Fact]
    public async Task RowWithoutCharacter_AsksForOneAndBlocksSaving()
    {
        RecordsPageViewModel page = await BuildAsync(hasCharacters: true);
        page.LootRows.Add(Row(Sample.Submarine.Name, owner: null));
        page.Relocalize();

        Assert.True(page.ShowOwnershipBanner);
        Assert.True(page.ShowOwnershipLabel);
        Assert.Equal(Loc.Format("records.targetUnresolved", 1), page.OwnershipSummary);
        Assert.False(page.CanSave);
    }

    [Fact]
    public async Task RowWithCharacter_NamesThatCharacterAndAllowsSaving()
    {
        RecordsPageViewModel page = await BuildAsync(hasCharacters: true);
        page.LootRows.Add(Row(Sample.Submarine.Name, Owner));
        page.Relocalize();

        Assert.True(page.ShowOwnershipBanner);
        Assert.True(page.ShowOwnershipLabel);
        Assert.Equal(Owner.Label, page.OwnershipSummary);
        Assert.True(page.CanSave);
    }

    [Fact]
    public async Task SubmarineNobodyOwns_BlocksSavingButStillNamesTheCharacter()
    {
        RecordsPageViewModel page = await BuildAsync(hasCharacters: true);
        page.LootRows.Add(Row("Blueberry", Owner));
        page.Relocalize();

        // The banner cannot explain this one: the row carries the note, the button carries the refusal.
        Assert.Equal(Owner.Label, page.OwnershipSummary);
        Assert.False(page.CanSave);
    }

    // Fixed text: Sample.Character is shared and other tests rename it.
    private static CharacterRef Owner => new(Sample.Character.Id, "Tiina Branford", "Titan");

    private static async Task<RecordsPageViewModel> BuildAsync(bool hasCharacters)
    {
        ICharacterRepository characters = hasCharacters ? new OneCharacter() : new NoCharacters();
        var service = new FFXIVSubmarineLedger.Application.Characters.CharacterService(characters);

        CharacterManagerViewModel manager = new(
            service,
            new FFXIVSubmarineLedger.Application.Characters.RosterEditor(
                characters, Sample.SubmarineRepository, Sample.RecordRepository),
            Sample.SubmarineRepository,
            Sample.RecordRepository,
            () => null);

        await manager.LoadAsync();

        return new RecordsPageViewModel(
            () => null,
            manager,
            service,
            Sample.RecordRepository,
            Sample.SubmarineRepository,
            new Lazy<ItemCatalog>(() => Catalog),
            new NoIconSource(),
            new ChatLogDump(Path.GetTempPath()));
    }

    private static LootRowViewModel Row(string submarine, CharacterRef? owner)
    {
        LootCatalogEntry entry = Catalog.Entries[0];

        RecognizedLoot loot = new(
            1,
            entry.AllNames[0],
            entry,
            [entry],
            entry.AllNames[0],
            entry.ItemId,
            1,
            IsHighQuality: false,
            entry.ShopPriceNq,
            Sample.Character.Name,
            submarine,
            $"{Sample.Character.Name}は {entry.AllNames[0]}×1を入手した。");

        return new LootRowViewModel(
            loot,
            owner is null ? [] : [owner],
            owner,
            [new SubmarineChoice(string.Empty)],
            string.Empty,
            string.Empty);
    }

    private sealed class OneCharacter : ICharacterRepository
    {
        private static readonly List<Character> Data = [Sample.Character];

        public Task<IReadOnlyList<Character>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Character>>(Data);

        public Task<Character?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Character?>(Data.FirstOrDefault(x => x.Id == id));

        public Task AddAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class NoIconSource : IItemIconSource
    {
        public Task<Avalonia.Media.Imaging.Bitmap?> GetAsync(uint itemId, CancellationToken ct = default) =>
            Task.FromResult<Avalonia.Media.Imaging.Bitmap?>(null);
    }

    private sealed class NoCharacters : ICharacterRepository
    {
        private static readonly List<Character> Empty = [];

        public Task<IReadOnlyList<Character>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Character>>(Empty);

        public Task<Character?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Character?>(null);

        public Task AddAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateAsync(Character character, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }
}
