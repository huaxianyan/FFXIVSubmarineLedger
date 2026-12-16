using System.Collections.ObjectModel;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Infrastructure.Catalog;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// Ledger page: line-by-line records. Filtering sits in the title bar (<c>MainWindow</c>),
/// styled like the statistics page but with its own independent filter state.
/// </summary>
public sealed partial class LedgerPageViewModel : ObservableObject
{
    private readonly ILootRecordRepository _records;
    private readonly ISubmarineRepository _submarines;
    private readonly CharacterService _characters;
    private readonly Func<TopLevel?> _topLevelProvider;
    private readonly Lazy<ItemCatalog> _catalog;

    private IReadOnlyList<LootRecord> _all = [];
    private IReadOnlyDictionary<Guid, string> _names = new Dictionary<Guid, string>();
    private IReadOnlyDictionary<Guid, string> _submarineNames = new Dictionary<Guid, string>();

    public LedgerPageViewModel(
        ILootRecordRepository records,
        ISubmarineRepository submarines,
        CharacterService characters,
        Func<TopLevel?> topLevelProvider,
        Lazy<ItemCatalog> catalog)
    {
        _records = records;
        _submarines = submarines;
        _characters = characters;
        _topLevelProvider = topLevelProvider;
        _catalog = catalog;

        Filter.Changed += (_, _) => ApplyFilter();
    }

    /// <summary>This page's own filter state.</summary>
    public RecordFilter Filter { get; } = new();

    public ObservableCollection<RecordRowViewModel> Records { get; } = [];

    /// <summary>Load-failure message. Fire-and-forget calls have nobody observing exceptions, so this must surface it.</summary>
    private string _statusMessage = string.Empty;

    /// <summary>
    /// Notifies on every assignment, equal text included. The generated setter skips a repeated
    /// value, so saving or dragging twice in a row would raise the toast only the first time.
    /// </summary>
    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            _statusMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasStatus));
        }
    }

    public bool HasStatus => StatusMessage.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecords))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool _isLoaded;

    public string CountLabel => Loc.Format("ledger.count", Records.Count);

    public bool HasRecords => Records.Count > 0;

    public bool IsEmpty => IsLoaded && Records.Count == 0;

    public async Task LoadAsync()
    {
        try
        {
            _all = await _records.ListAsync().ConfigureAwait(true);
            IReadOnlyList<Character> owners = await _characters.ListAsync(includeInactive: true).ConfigureAwait(true);
            IReadOnlyList<Submarine> allSubmarines = await _submarines.ListAsync().ConfigureAwait(true);

            _names = owners.ToDictionary(x => x.Id, x => x.DisplayName);
            _submarineNames = allSubmarines.ToDictionary(x => x.Id, x => x.Name);

            Filter.Reset(owners, _all, id => SubmarineNameOf(id));
            ApplyFilter();

            IsLoaded = true;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Fire-and-forget callers (language switch, page switch) observe no exceptions; without this catch the page freezes on stale data.
            StatusMessage = Loc.Format("stats.loadFailed", exception.Message);
        }
    }

    /// <summary>Reload after a language switch: filter labels and item names must follow.</summary>
    public void Relocalize() => _ = LoadAsync();

    private void ApplyFilter()
    {
        // Newest first: the just-recorded voyage should be visible immediately.
        IReadOnlyList<LootRecord> filtered = [.. Filter
            .Apply(_all)
            .OrderByDescending(x => x.Date)
            .ThenByDescending(x => x.CreatedAt)];

        Records.Clear();
        foreach (LootRecord record in filtered)
        {
            Records.Add(new RecordRowViewModel(
                record,
                NameOf(record.CharacterId),
                SubmarineNameOf(record.SubmarineId),
                this,
                ResolveItemName));
        }

        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(HasRecords));
        OnPropertyChanged(nameof(IsEmpty));
    }

    internal async Task DeleteAsync(RecordRowViewModel row)
    {
        await _records.DeleteAsync(row.Id).ConfigureAwait(true);
        await LoadAsync().ConfigureAwait(true);
    }

    internal string NameOf(Guid characterId) =>
        _names.GetValueOrDefault(characterId, Loc.Get("stats.unknownCharacter"));

    internal string SubmarineNameOf(Guid? submarineId) => submarineId is { } id
        ? _submarineNames.GetValueOrDefault(id, Loc.Get("stats.unknownSubmarine"))
        : Loc.Get("records.subUnmarked");

    /// <summary>Storage keeps the log-language name; display maps by ItemId to the UI language.</summary>
    private string ResolveItemName(uint itemId, string fallback) =>
        itemId != 0 && TryFindItem(itemId) is { } entry ? entry.DisplayName : fallback;

    private LootCatalogEntry? TryFindItem(uint itemId)
    {
        try
        {
            return _catalog.Value.Find(itemId);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or FileNotFoundException)
        {
            return null;
        }
    }
}
