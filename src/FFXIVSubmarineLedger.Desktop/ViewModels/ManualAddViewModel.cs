using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Infrastructure.Catalog;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// Manual entry, for voyages the recognition path missed. Pick a character, then fill in each of
/// their submarines; every submarine with lines becomes one record, matching how recognition saves.
/// </summary>
public sealed partial class ManualAddViewModel(
    CharacterService characters,
    ISubmarineRepository submarines,
    ILootRecordRepository records,
    Lazy<ItemCatalog> catalog,
    IItemIconSource icons) : ObservableObject
{
    public ObservableCollection<ManualCharacterOption> Characters { get; } = [];

    public ObservableCollection<ManualSubmarineSection> Sections { get; } = [];

    /// <summary>Catalog entries in display order, each with its icon; every row's picker shares this list.</summary>
    public ObservableCollection<ManualItemChoice> Items { get; } = [];

    [ObservableProperty]
    private ManualCharacterOption? _selectedCharacter;

    /// <summary>DateTime, not DateTimeOffset: CalendarDatePicker.SelectedDate is DateTime?.</summary>
    [ObservableProperty]
    private DateTime? _date = DateTime.Today;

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
    [NotifyPropertyChangedFor(nameof(TotalLabel))]
    private bool _isBusy;

    public bool HasCharacters => Characters.Count > 0;

    /// <summary>True when the picked character owns no submarine, so the dialog can say why it is empty.</summary>
    [ObservableProperty]
    private bool _hasNoSubmarines;

    public string TotalLabel
    {
        get
        {
            long total = Sections.Sum(x => x.Subtotal);
            return Loc.Format("manual.total", GilFormat.Full(total));
        }
    }

    /// <summary>Raised with true after a successful save, false when the user cancels.</summary>
    public event EventHandler<bool>? CloseRequested;

    public async Task LoadAsync()
    {
        try
        {
            Items.Clear();
            foreach (LootCatalogEntry entry in catalog.Value.Entries
                         .OrderBy(x => x.DisplayName, StringComparer.CurrentCulture))
                Items.Add(new ManualItemChoice(entry));

            foreach (ManualItemChoice choice in Items)
                _ = choice.LoadIconAsync(icons);

            IReadOnlyList<Character> list = await characters.ListAsync(includeInactive: false).ConfigureAwait(true);

            Characters.Clear();
            foreach (Character character in list)
                Characters.Add(new ManualCharacterOption(character.Id, character.DisplayName));

            OnPropertyChanged(nameof(HasCharacters));

            if (Characters.Count > 0)
                SelectedCharacter = Characters[0];
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("manual.loadFailed", exception.Message);
        }
    }

    partial void OnSelectedCharacterChanged(ManualCharacterOption? value)
    {
        // The submarine list belongs to the previous character; drop it before loading the new one.
        _ = LoadSectionsAsync(value);
    }

    private async Task LoadSectionsAsync(ManualCharacterOption? character)
    {
        Sections.Clear();
        HasNoSubmarines = false;

        if (character is null)
            return;

        try
        {
            IReadOnlyList<Submarine> owned = await submarines.ListAsync(character.Id).ConfigureAwait(true);

            foreach (Submarine submarine in owned.OrderBy(x => x.SortOrder))
                Sections.Add(new ManualSubmarineSection(submarine, Items, OnSectionChanged));

            HasNoSubmarines = Sections.Count == 0;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("manual.loadFailed", exception.Message);
        }

        RaiseTotal();
    }

    private void OnSectionChanged()
    {
        RaiseTotal();
    }

    private void RaiseTotal() => OnPropertyChanged(nameof(TotalLabel));

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (SelectedCharacter is null)
        {
            StatusMessage = Loc.Get("manual.pickCharacter");
            return;
        }

        List<ManualSubmarineSection> filled = [.. Sections.Where(x => x.HasLines)];

        if (filled.Count == 0)
        {
            StatusMessage = Loc.Get("manual.nothingToSave");
            return;
        }

        DateOnly date = DateOnly.FromDateTime(Date ?? DateTime.Today);
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);

        // A voyage cannot be recorded in the future; a typo in the year would skew every statistic.
        if (date > today)
        {
            StatusMessage = Loc.Get("manual.futureDate");
            return;
        }

        try
        {
            IsBusy = true;

            List<LootRecord> pending = [.. filled.Select(section =>
            {
                LootRecord record = LootRecordFactory.Build(
                    SelectedCharacter.Id,
                    date,
                    [.. section.Rows.Select(x => x.ToEntry())]);
                record.SubmarineId = section.SubmarineId;
                return record;
            })];

            // One batch, same as the recognition path: a mid-way failure books nothing.
            await records.AddRangeAsync(pending).ConfigureAwait(true);

            CloseRequested?.Invoke(this, true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("manual.saveFailed", exception.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>Character row in the picker.</summary>
public sealed record ManualCharacterOption(Guid Id, string Label);

/// <summary>One submarine and the lines the user typed under it.</summary>
public sealed partial class ManualSubmarineSection(
    Submarine submarine,
    IReadOnlyList<ManualItemChoice> items,
    Action changed) : ObservableObject
{
    public Guid SubmarineId => submarine.Id;

    public string Name => submarine.Name;

    public ObservableCollection<ManualItemRow> Rows { get; } = [];

    public bool HasLines => Rows.Any(x => x.IsFilled);

    public bool IsEmpty => Rows.Count == 0;

    public long Subtotal => Rows.Sum(x => x.Subtotal);

    public string SubtotalLabel => GilFormat.Full(Subtotal);

    [RelayCommand]
    private void AddRow()
    {
        Rows.Add(new ManualItemRow(items, changed, Remove));
        OnPropertyChanged(nameof(IsEmpty));
        RaiseSubtotal();
    }

    private void Remove(ManualItemRow row)
    {
        Rows.Remove(row);
        OnPropertyChanged(nameof(IsEmpty));
        RaiseSubtotal();
    }

    private void RaiseSubtotal()
    {
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(SubtotalLabel));
        changed();
    }
}

/// <summary>One item line: which item, how many, whether HQ.</summary>
public sealed partial class ManualItemRow(
    IReadOnlyList<ManualItemChoice> items,
    Action changed,
    Action<ManualItemRow> remove) : ObservableObject
{
    public IReadOnlyList<ManualItemChoice> Items => items;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBeHq))]
    [NotifyPropertyChangedFor(nameof(UnitPrice))]
    [NotifyPropertyChangedFor(nameof(UnitPriceLabel))]
    [NotifyPropertyChangedFor(nameof(SubtotalLabel))]
    [NotifyPropertyChangedFor(nameof(IsFilled))]
    private ManualItemChoice? _selectedItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubtotalLabel))]
    [NotifyPropertyChangedFor(nameof(IsFilled))]
    private int _quantity = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnitPrice))]
    [NotifyPropertyChangedFor(nameof(UnitPriceLabel))]
    [NotifyPropertyChangedFor(nameof(SubtotalLabel))]
    private bool _isHighQuality;

    /// <summary>HQ only exists for some items; the checkbox stays enabled otherwise.</summary>
    public bool CanBeHq => SelectedItem?.Entry.CanBeHq ?? false;

    public long UnitPrice => SelectedItem is null ? 0 : ShopPrice.For(SelectedItem.Entry.ShopPriceNq, IsHighQuality);

    public string UnitPriceLabel => SelectedItem is null ? "—" : GilFormat.Full(UnitPrice);

    public long Subtotal => (long)Quantity * UnitPrice;

    public string SubtotalLabel => SelectedItem is null ? "—" : GilFormat.Full(Subtotal);

    public bool IsFilled => SelectedItem is not null && Quantity > 0;

    public LootEntryInput ToEntry() => new(
        SelectedItem!.Entry.ItemId,
        SelectedItem.Entry.CanonicalName,
        Quantity,
        IsHighQuality && CanBeHq,
        UnitPrice,
        false);

    [RelayCommand]
    private void Remove() => remove(this);

    partial void OnQuantityChanged(int value) => changed();

    partial void OnSelectedItemChanged(ManualItemChoice? value)
    {
        if (value is { Entry.CanBeHq: false })
            IsHighQuality = false;

        changed();
    }

    partial void OnIsHighQualityChanged(bool value) => changed();
}


/// <summary>
/// One catalog entry as the picker shows it: the icon is what identifies the item, the name alone
/// is too easy to get wrong. Icons load asynchronously and stay empty when the download fails.
/// </summary>
public sealed partial class ManualItemChoice(LootCatalogEntry entry) : ObservableObject
{
    public LootCatalogEntry Entry => entry;

    public string DisplayName => entry.DisplayName;

    [ObservableProperty]
    private Bitmap? _icon;

    public async Task LoadIconAsync(IItemIconSource icons)
    {
        if (Icon is not null)
            return;

        Icon = await icons.GetAsync(entry.ItemId).ConfigureAwait(true);
    }
}
