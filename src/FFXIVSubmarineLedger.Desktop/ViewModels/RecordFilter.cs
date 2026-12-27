using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// Character/submarine filter state. The ledger and statistics pages each hold one; the UI is
/// shared (the title-bar block, see <c>MainWindow</c>).
/// </summary>
public sealed partial class RecordFilter : ObservableObject
{
    private IReadOnlyList<LootRecord> _all = [];

    /// <summary>Suppress Changed while rebuilding dropdowns; emit once at the end.</summary>
    private bool _suppressChanged;
    private Func<Guid, string> _submarineNameOf = _ => string.Empty;

    public ObservableCollection<FilterOption> CharacterOptions { get; } = [];

    /// <summary>Submarine dropdown; populated only after a character is selected.</summary>
    public ObservableCollection<FilterOption> SubmarineOptions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFilterBySubmarine))]
    private FilterOption? _selectedCharacter;

    [ObservableProperty]
    private FilterOption? _selectedSubmarine;

    // CalendarDatePicker.SelectedDate is DateTime? (not DatePicker's DateTimeOffset?);
    // binding the wrong type throws InvalidCastException straight into the UI, so follow the control.

    /// <summary>Range start; empty means unbounded.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeLabel))]
    [NotifyPropertyChangedFor(nameof(HasRange))]
    private DateTime? _rangeStart;

    /// <summary>Range end; empty means unbounded.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeLabel))]
    [NotifyPropertyChangedFor(nameof(HasRange))]
    private DateTime? _rangeEnd;

    /// <summary>Submarine names are unique only within a character, so no submarine filter without one.</summary>
    public bool CanFilterBySubmarine => SelectedCharacter?.Id is not null;

    /// <summary>Whether a date filter is active; the calendar icon button highlights on it.</summary>
    public bool HasRange => RangeStart is not null || RangeEnd is not null;

    /// <summary>Text on the filter button: "all dates" when unset, otherwise the range.</summary>
    public string RangeLabel
    {
        get
        {
            if (RangeStart is null && RangeEnd is null)
                return Loc.Get("stats.rangeAll");

            string from = RangeStart?.ToString("yyyy-MM-dd") ?? "…";
            string to = RangeEnd?.ToString("yyyy-MM-dd") ?? "…";
            return $"{from} ~ {to}";
        }
    }

    /// <summary>The filter changed; owners recompute their data on it.</summary>
    public event EventHandler? Changed;

    partial void OnSelectedCharacterChanged(FilterOption? value) => RebuildSubmarines(notifyChanged: true);

    partial void OnSelectedSubmarineChanged(FilterOption? value)
    {
        if (!_suppressChanged)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    partial void OnRangeStartChanged(DateTime? value) =>
        Changed?.Invoke(this, EventArgs.Empty);

    partial void OnRangeEndChanged(DateTime? value) =>
        Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>Recompute the button text after a language switch (the unset text is localized).</summary>
    public void Relocalize() => OnPropertyChanged(nameof(RangeLabel));

    /// <summary>Clear the date range, back to "all dates".</summary>
    [RelayCommand]
    private void ClearRange()
    {
        RangeStart = null;
        RangeEnd = null;
    }

    /// <summary>
    /// Rebuild both dropdowns from the current character and records, then notify once.
    /// Submarine options come from submarines this character actually has records for: filtering
    /// by a submarine with no records is pointless.
    /// </summary>
    public void Reset(
        IReadOnlyList<Character> owners,
        IReadOnlyList<LootRecord> all,
        Func<Guid, string> submarineNameOf)
    {
        _all = all;
        _submarineNameOf = submarineNameOf;

        CharacterOptions.Clear();
        CharacterOptions.Add(new FilterOption(null, Loc.Get("stats.allCharacters")));
        foreach (Character owner in owners)
            CharacterOptions.Add(new FilterOption(owner.Id, owner.DisplayName));

        bool outerSuppressed = _suppressChanged;
        _suppressChanged = true;
        try
        {
            // Keep the user's current selection; a changed data source must not silently drop it.
            FilterOption? previous = SelectedCharacter;
            SelectedCharacter = previous?.Id is { } id && CharacterOptions.Any(x => x.Id == id)
                ? CharacterOptions.First(x => x.Id == id)
                : CharacterOptions[0];

            RebuildSubmarines(notifyChanged: false);
        }
        finally
        {
            _suppressChanged = outerSuppressed;
        }

        if (!outerSuppressed)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Apply the filter to records.</summary>
    public IReadOnlyList<LootRecord> Apply(IReadOnlyList<LootRecord> all)
    {
        IEnumerable<LootRecord> filtered = all;

        if (SelectedCharacter?.Id is { } characterId)
            filtered = filtered.Where(x => x.CharacterId == characterId);

        if (SelectedSubmarine?.Id is { } submarineId)
            filtered = filtered.Where(x => x.SubmarineId == submarineId);

        if (RangeStart is not null || RangeEnd is not null)
        {
            // One-sided ranges treat the missing side as unbounded; a reversed pair is read as the intended span.
            DateOnly from = RangeStart is { } start ? DateOnly.FromDateTime(start) : DateOnly.MinValue;
            DateOnly to = RangeEnd is { } end ? DateOnly.FromDateTime(end) : DateOnly.MaxValue;

            if (from > to)
                (from, to) = (to, from);

            filtered = filtered.Where(x => x.Date >= from && x.Date <= to);
        }

        return [.. filtered];
    }

    private void RebuildSubmarines() => RebuildSubmarines(notifyChanged: false);

    /// <summary>
    /// Rebuild the submarine dropdown. With <paramref name="notifyChanged" /> false, Changed is
    /// emitted at most once: switching characters may already trigger one (the submarine truly
    /// changed) and a second would recompute the statistics page twice. A language switch rebuilds
    /// options without changing the selection, which does need the explicit notify.
    /// </summary>
    private void RebuildSubmarines(bool notifyChanged)
    {
        bool outerSuppressed = _suppressChanged;
        _suppressChanged = true;
        FilterOption? previousSubmarine = SelectedSubmarine;
        try
        {
            SubmarineOptions.Clear();
        SubmarineOptions.Add(new FilterOption(null, Loc.Get("stats.allSubmarines")));

        if (SelectedCharacter?.Id is { } characterId)
        {
            IEnumerable<Guid> submarineIds = _all
                .Where(x => x.CharacterId == characterId && x.SubmarineId is not null)
                .Select(x => x.SubmarineId!.Value)
                .Distinct()
                .OrderBy(_submarineNameOf, StringComparer.Ordinal);

            foreach (Guid submarineId in submarineIds)
                SubmarineOptions.Add(new FilterOption(submarineId, _submarineNameOf(submarineId)));
        }

            // After a character switch the old pick belongs to someone else; back to "all submarines".
            FilterOption? previous = SelectedSubmarine;
            SelectedSubmarine = previous?.Id is { } id && SubmarineOptions.Any(x => x.Id == id)
                ? SubmarineOptions.First(x => x.Id == id)
                : SubmarineOptions[0];
        }
        finally
        {
            _suppressChanged = outerSuppressed;
        }

        bool submarineChanged = previousSubmarine?.Id != SelectedSubmarine?.Id;
        if (!outerSuppressed && (notifyChanged || submarineChanged))
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
