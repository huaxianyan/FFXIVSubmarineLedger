using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

public sealed partial class CharacterManagerViewModel(
    CharacterService characters,
    RosterEditor roster,
    ISubmarineRepository submarines,
    ILootRecordRepository records,
    Func<TopLevel?> topLevelProvider) : ObservableObject
{
    [ObservableProperty]
    private ObservableCollection<CharacterRowViewModel> _rows = [];

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string _newWorld = string.Empty;

    /// <summary>Optional profile details typed into the add card; same choices as the edit card.</summary>
    [ObservableProperty]
    private string _newFreeCompanyName = string.Empty;

    [ObservableProperty]
    private string _newFreeCompanyTag = string.Empty;

    [ObservableProperty]
    private string _newHouseName = string.Empty;

    [ObservableProperty]
    private string _newHouseDistrict = HouseProfileOptions.UnsetDistrict;

    [ObservableProperty]
    private string _newHouseWard = HouseProfileOptions.UnsetCount;

    [ObservableProperty]
    private string _newHousePlot = HouseProfileOptions.UnsetCount;

    /// <summary>Optional profile fields stay collapsed until the user opens them.</summary>
    [ObservableProperty]
    private bool _isAddProfileExpanded;

    [ObservableProperty]
    private string _newApartmentName = string.Empty;

    [ObservableProperty]
    private string _newApartmentDistrict = HouseProfileOptions.UnsetDistrict;

    [ObservableProperty]
    private string _newApartmentWard = HouseProfileOptions.UnsetCount;

    [ObservableProperty]
    private string _newApartmentRoom = HouseProfileOptions.UnsetCount;

    public IReadOnlyList<HouseOption> DistrictOptions => HouseProfileOptions.Districts();

    public IReadOnlyList<HouseOption> WardOptions => HouseProfileOptions.Wards();

    public IReadOnlyList<HouseOption> PlotOptions => HouseProfileOptions.Plots();

    public IReadOnlyList<HouseOption> RoomOptions => HouseProfileOptions.Rooms();

    /// <summary>
    /// Optionally fill in the 4 submarine names when adding a character.
    /// Empty slots are skipped — no need to wait for the first voyage.
    /// </summary>
    public ObservableCollection<SubmarineSlotViewModel> NewSubmarines { get; } = CreateSlots();

    private static ObservableCollection<SubmarineSlotViewModel> CreateSlots() =>
    [
        .. Enumerable.Range(0, CharacterRowViewModel.SubmarineSlots)
            .Select(index => new SubmarineSlotViewModel(null, string.Empty, index + 1)),
    ];

    private static int ParseCount(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0 ? value : 0;

    private void ResetNewSubmarines()
    {
        NewSubmarines.Clear();

        foreach (SubmarineSlotViewModel slot in CreateSlots())
            NewSubmarines.Add(slot);
    }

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

    [ObservableProperty]
    private bool _hasCharacters;

    [ObservableProperty]
    private string _countLabel = string.Empty;

    /// <summary>Show the status bar only when there is feedback; avoid a permanent empty strip.</summary>
    public bool HasStatus => StatusMessage.Length > 0;

    public async Task LoadAsync()
    {
        IReadOnlyList<Character> all = await characters.ListAsync(includeInactive: true).ConfigureAwait(true);

        // Fetch all submarines once and group here: few characters, no per-card queries.
        IReadOnlyList<Submarine> everySubmarine = await submarines.ListAsync().ConfigureAwait(true);
        var byCharacter = everySubmarine.ToLookup(x => x.CharacterId);

        Rows = new ObservableCollection<CharacterRowViewModel>(
            all.Select(x => new CharacterRowViewModel(x, this)));

        foreach (CharacterRowViewModel row in Rows)
            row.SetSubmarines([.. byCharacter[row.Id]]);

        HasCharacters = Rows.Count > 0;
        CountLabel = Rows.Count == 0 ? string.Empty : Loc.Format("characters.countLabel", Rows.Count);
    }

    /// <summary>Rebuild code-composed strings after a language switch.</summary>
    public void Relocalize()
    {
        CountLabel = Rows.Count == 0 ? string.Empty : Loc.Format("characters.countLabel", Rows.Count);
        OnPropertyChanged(nameof(DistrictOptions));
        OnPropertyChanged(nameof(WardOptions));
        OnPropertyChanged(nameof(PlotOptions));
        OnPropertyChanged(nameof(RoomOptions));

        foreach (CharacterRowViewModel row in Rows)
            row.Relocalize();

        foreach (SubmarineSlotViewModel slot in NewSubmarines)
            slot.Relocalize();
    }

    [RelayCommand]
    private void ToggleAddProfile() => IsAddProfileExpanded = !IsAddProfileExpanded;

    [RelayCommand]
    private async Task AddAsync()
    {
        try
        {
            await roster.AddAsync(
                    NewName,
                    NewWorld,
                    [.. NewSubmarines.Select(x => x.EditName)],
                    new CharacterProfile(
                        NewFreeCompanyName,
                        NewHouseName,
                        NewHouseDistrict,
                        ParseCount(NewHouseWard),
                        ParseCount(NewHousePlot),
                        NewApartmentName,
                        NewApartmentDistrict,
                        ParseCount(NewApartmentWard),
                        ParseCount(NewApartmentRoom),
                        NewFreeCompanyTag))
                .ConfigureAwait(true);

            NewName = string.Empty;
            NewWorld = string.Empty;
            NewFreeCompanyName = string.Empty;
            NewFreeCompanyTag = string.Empty;
            NewHouseName = string.Empty;
            NewHouseDistrict = HouseProfileOptions.UnsetDistrict;
            NewHouseWard = HouseProfileOptions.UnsetCount;
            NewHousePlot = HouseProfileOptions.UnsetCount;
            NewApartmentName = string.Empty;
            NewApartmentDistrict = HouseProfileOptions.UnsetDistrict;
            NewApartmentWard = HouseProfileOptions.UnsetCount;
            NewApartmentRoom = HouseProfileOptions.UnsetCount;
            IsAddProfileExpanded = false;
            ResetNewSubmarines();
            StatusMessage = Loc.Get("characters.added");
            await LoadAsync().ConfigureAwait(true);
        }
        catch (ValidationException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // DB-constraint surprises must not reach the global handler, which shows "startup failed";
            // a failed save is not a broken app.
            StatusMessage = Loc.Format("characters.saveFailed", exception.Message);
        }
    }

    /// <summary>
    /// Fill name and world from the clipboard. In-game copies usually come as "name@world", which
    /// fills both fields; plain text goes only into <paramref name="target" /> ("world" or "name"),
    /// so pasting a world into the world box no longer overwrites an already-typed name.
    /// </summary>
    [RelayCommand]
    private async Task PasteAsync(string? target)
    {
        if (topLevelProvider()?.Clipboard is not { } clipboard)
            return;

        string? text = await clipboard.TryGetTextAsync().ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(text))
        {
            StatusMessage = Loc.Get("characters.pasteEmpty");
            return;
        }

        (string name, string world) = ParseCharacterText(text);

        if (name.Length == 0)
        {
            StatusMessage = Loc.Get("characters.pasteEmpty");
            return;
        }

        if (world.Length == 0)
        {
            if (target == "world")
                NewWorld = name;
            else
                NewName = name;
        }
        else
        {
            NewName = name;
            NewWorld = world;
        }

        StatusMessage = Loc.Format("characters.pasted", world.Length == 0 ? name : $"{name} @ {world}");
    }

    /// <summary>
    /// Split "name@world". Accepts <c>@</c> and the fullwidth <c>＠</c>, trims both sides;
    /// works with a name only.
    /// </summary>
    public static (string Name, string World) ParseCharacterText(string text)
    {
        string line = text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? string.Empty;

        line = line.Trim();

        int at = line.IndexOf('@', StringComparison.Ordinal);
        if (at < 0)
            at = line.IndexOf('＠', StringComparison.Ordinal);

        return at < 0
            ? (line, string.Empty)
            : (line[..at].Trim(), line[(at + 1)..].Trim());
    }

    /// <summary>
    /// Save the whole roster card: name, world and every submarine name in one go.
    /// Any invalid name bounces back for fixing; nothing is written.
    /// </summary>
    /// <summary>
    /// Save the whole roster card. When this save deletes submarines (names cleared) it is a
    /// two-step confirmation: the first click only swaps the button to "confirm save" and reports
    /// how many would go; the second click writes.
    /// </summary>
    public async Task SaveAsync(CharacterRowViewModel row)
    {
        bool willDelete = row.IsEditing && row.WillDeleteSubmarines();

        if (willDelete && !row.IsPendingSaveConfirm)
        {
            int count = row.Submarines.Count(submarine =>
                row.Slots.FirstOrDefault(x => x.Id == submarine.Id) is not { } slot
                || string.IsNullOrWhiteSpace(slot.EditName));

            row.IsPendingSaveConfirm = true;
            StatusMessage = Loc.Format("characters.saveDeletesSubmarines", count);
            return;
        }

        row.IsPendingSaveConfirm = false;

        try
        {
            await roster.SaveAsync(
                    row.Id,
                    row.EditName,
                    row.EditWorld,
                    [.. row.Slots.Select(x => new RosterSubmarine(x.Id, x.EditName))],
                    row.ToProfile())
                .ConfigureAwait(true);

            StatusMessage = Loc.Format("characters.rosterSaved", row.EditName.Trim());
            row.IsEditing = false;
            await LoadAsync().ConfigureAwait(true);
        }
        catch (ValidationException exception)
        {
            StatusMessage = exception.Message;
        }
    }

    /// <summary>Persist drag order immediately. On failure the UI keeps the old order; retry on the next drag.</summary>
    public async Task SaveSubmarineOrderAsync(CharacterRowViewModel row)
    {
        try
        {
            await submarines
                .SaveOrderAsync([.. row.Submarines.Select(x => x.Id)])
                .ConfigureAwait(true);

            StatusMessage = Loc.Get("characters.orderSaved");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("characters.saveFailed", exception.Message);
        }
    }

    /// <summary>Raised when a submarine joins or leaves the statistics; the statistics page reloads.</summary>
    public event EventHandler? SubmarinesCountedChanged;

    public async Task SaveSubmarineCountedAsync(SubmarineRowViewModel submarine, bool counted)
    {
        await submarines.SetCountedAsync(submarine.Id, counted).ConfigureAwait(true);
        SubmarinesCountedChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ToggleActiveAsync(CharacterRowViewModel row)
    {
        bool target = !row.IsActive;
        await characters.SetActiveAsync(row.Id, target).ConfigureAwait(true);
        StatusMessage = target ? Loc.Format("characters.enabledTo", row.DisplayName) : Loc.Format("characters.disabledTo", row.DisplayName);
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>The row pending deletion. Only a second click on the same row deletes; clicking elsewhere clears it.</summary>
    private CharacterRowViewModel? _pendingDeleteRow;

    /// <summary>
    /// Character deletion is a two-step confirmation: the first click swaps the button to
    /// "confirm delete" and reports in the status bar how much data goes with it; the second
    /// click deletes. One accidental click must not take a character and its whole ledger.
    /// </summary>
    public async Task DeleteAsync(CharacterRowViewModel row)
    {
        if (!ReferenceEquals(_pendingDeleteRow, row))
        {
            await SetPendingDeleteAsync(row).ConfigureAwait(true);
            return;
        }

        try
        {
            await characters.DeleteAsync(row.Id).ConfigureAwait(true);
            StatusMessage = Loc.Format("characters.deleted", row.DisplayName);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("characters.deleteFailed", exception.Message);
        }

        ClearPendingDelete();
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>Arm the pending row and report how many records and submarines go with it; confirmation is offered even when the count is unavailable.</summary>
    private async Task SetPendingDeleteAsync(CharacterRowViewModel row)
    {
        ClearPendingDelete();

        int recordCount = 0;
        try
        {
            recordCount = await records.CountByCharacterAsync(row.Id).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Offer confirmation even without a count; the hint just omits the number.
        }

        _pendingDeleteRow = row;
        row.IsPendingDelete = true;
        StatusMessage = Loc.Format(
            "characters.deleteWarning",
            row.DisplayName,
            recordCount,
            row.Submarines.Count);
    }

    private void ClearPendingDelete()
    {
        if (_pendingDeleteRow is { } previous)
            previous.IsPendingDelete = false;

        _pendingDeleteRow = null;
    }
}
