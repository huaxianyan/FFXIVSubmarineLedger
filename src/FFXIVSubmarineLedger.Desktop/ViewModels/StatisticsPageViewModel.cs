using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Infrastructure.Catalog;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// Statistics page. All scope rules live in <see cref="LootStatistics"/> and <see cref="LootTrend"/>;
/// this layer only puts numbers on screen.
///
/// Filtering mirrors <see cref="LedgerPageViewModel" /> but each page loads and filters on its own,
/// so changing the filter on one page never affects the other.
/// </summary>
public sealed partial class StatisticsPageViewModel : ObservableObject
{
    private readonly ILootRecordRepository _records;
    private readonly ISubmarineRepository _submarines;
    private readonly CharacterService _characters;
    private readonly Func<TopLevel?> _topLevelProvider;
    private readonly Lazy<ItemCatalog> _catalog;

    private IReadOnlyList<LootRecord> _all = [];
    private IReadOnlyList<LootRecord> _filtered = [];

    /// <summary>
    /// Submarines the player switched off. Their records stay in the database and in the ledger page,
    /// they just do not reach any total, share or chart here.
    /// </summary>
    private HashSet<Guid> _excludedSubmarines = [];

    /// <summary>Filtered records minus the switched-off submarines; what this page computes from.</summary>
    private IReadOnlyList<LootRecord> _scoped = [];
    private IReadOnlyDictionary<Guid, string> _names = new Dictionary<Guid, string>();
    private IReadOnlyDictionary<Guid, string> _submarineNames = new Dictionary<Guid, string>();

    public StatisticsPageViewModel(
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

    /// <summary>This page's own filter; same styling as the ledger page, independent state.</summary>
    public RecordFilter Filter { get; } = new();

    public ObservableCollection<ItemShareRowViewModel> Items { get; } = [];

    public ObservableCollection<CharacterShareRowViewModel> Characters { get; } = [];

    public ObservableCollection<SubmarineShareRowViewModel> SubmarineShares { get; } = [];

    [ObservableProperty]
    private string _totalLabel = "0";

    /// <summary>Exact total ("363,215,608 Gil") as the secondary line; empty below 10k to save space.</summary>
    [ObservableProperty]
    private string _totalDetailLabel = string.Empty;

    [ObservableProperty]
    private string _averagePerDayDetailLabel = string.Empty;

    [ObservableProperty]
    private string _averagePerMonthDetailLabel = string.Empty;

    [ObservableProperty]
    private string _averagePerYearDetailLabel = string.Empty;

    [ObservableProperty]
    private string _averagePerDayLabel = "0";

    [ObservableProperty]
    private string _averagePerMonthLabel = "0";

    [ObservableProperty]
    private string _averagePerYearLabel = "0";

    /// <summary>Card titles follow the mode: estimates at the current pace, or actual full months.</summary>
    [ObservableProperty]
    private string _monthAverageTitle = string.Empty;

    [ObservableProperty]
    private string _yearAverageTitle = string.Empty;

    /// <summary>true shows extrapolated averages; false shows real ones over complete months.</summary>
    [ObservableProperty]
    private bool _isExpectedMode = true;

    [ObservableProperty]
    private double? _averagePerMonthValue;

    [ObservableProperty]
    private double? _averagePerYearValue;

    /// <summary>Kept so switching modes re-reads the same snapshot instead of recomputing it.</summary>
    private LootStatisticsSnapshot? _lastStatistics;

    [ObservableProperty]
    private string _spanLabel = string.Empty;

    [ObservableProperty]
    private string _itemCountLabel = string.Empty;

    /// <summary>Daily trend keeps only this many recent days; older days are unreadable on the chart and hover per point becomes pointless.</summary>
    private const int DailyTrendWindow = 90;

    /// <summary>Monthly trend keeps only this many recent months.</summary>
    private const int MonthlyTrendWindow = 24;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrendTitle))]
    [NotifyPropertyChangedFor(nameof(TrendWindowLabel))]
    [NotifyPropertyChangedFor(nameof(IsDaily))]
    private bool _isMonthly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecords))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool _isLoaded;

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

    public bool IsDaily => !IsMonthly;

    public string TrendTitle => IsMonthly ? Loc.Get("stats.trendMonth") : Loc.Get("stats.trendDay");

    /// <summary>The chart draws a window while totals and exports use all records, so name the window.</summary>
    public string TrendWindowLabel => IsMonthly
        ? Loc.Format("stats.trendWindowMonth", MonthlyTrendWindow)
        : Loc.Format("stats.trendWindowDay", DailyTrendWindow);

    public bool HasStatus => StatusMessage.Length > 0;

    public bool HasRecords => _scoped.Count > 0;

    public bool IsEmpty => IsLoaded && _scoped.Count == 0;

    /// <summary>Daily value trend.</summary>
    [ObservableProperty]
    private TrendSeries? _trend;

    /// <summary>Recompute page text after a language switch.</summary>
    public void Relocalize()
    {
        OnPropertyChanged(nameof(TrendTitle));
        OnPropertyChanged(nameof(TrendWindowLabel));
        _ = LoadAsync();
    }

    /// <summary>Recompute the page summary.</summary>
    public void Load()
    {
        ApplyFilter();
        IsLoaded = true;
    }

    /// <summary>Recompute after the data source refreshes.</summary>
    public async Task LoadAsync()
    {
        try
        {
            _all = await _records.ListAsync().ConfigureAwait(true);
            IReadOnlyList<Character> owners = await _characters.ListAsync(includeInactive: true).ConfigureAwait(true);
            IReadOnlyList<Submarine> allSubmarines = await _submarines.ListAsync().ConfigureAwait(true);

            _names = owners.ToDictionary(x => x.Id, x => x.DisplayName);
            _submarineNames = allSubmarines.ToDictionary(x => x.Id, x => x.Name);
            _excludedSubmarines = [.. allSubmarines.Where(x => !x.IsCounted).Select(x => x.Id)];

            Filter.Reset(owners, _all, id => SubmarineNameOf(id));
            Load();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Fire-and-forget callers (language switch, page switch) observe no exceptions; without this
            // catch the page freezes on stale data with no explanation.
            StatusMessage = Loc.Format("stats.loadFailed", exception.Message);
        }
    }

    /// <summary>
    /// Blank plus a reason, rather than a misleading number: an estimate needs a month of pace, a
    /// real average needs a complete month, and each says which one it is waiting for.
    /// </summary>
    private void ApplyAverageLabels()
    {
        MonthAverageTitle = Loc.Get(IsExpectedMode ? "stats.perMonthExpected" : "stats.perMonth");
        YearAverageTitle = Loc.Get(IsExpectedMode ? "stats.perYearExpected" : "stats.perYear");

        AveragePerMonthLabel = AveragePerMonthValue is { } month ? GilCompact(month) : "—";
        AveragePerMonthDetailLabel = AveragePerMonthValue is { } monthValue
            ? GilDetail(monthValue)
            : Loc.Get(IsExpectedMode ? "stats.underOneMonth" : "stats.noFullMonth");

        AveragePerYearLabel = AveragePerYearValue is { } year ? GilCompact(year) : "—";
        AveragePerYearDetailLabel = AveragePerYearValue is { } yearValue
            ? GilDetail(yearValue)
            : Loc.Get(IsExpectedMode ? "stats.underFortyFiveDays" : "stats.noFullYear");
    }

    /// <summary>Inverse of <see cref="IsExpectedMode" />, so each radio button gets a settable flag.</summary>
    public bool IsActualMode
    {
        get => !IsExpectedMode;
        set => IsExpectedMode = !value;
    }

    partial void OnIsExpectedModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsActualMode));
        RefreshAverageValues();
        ApplyAverageLabels();
    }

    private void RefreshAverageValues()
    {
        if (_lastStatistics is not { } stats)
            return;

        AveragePerMonthValue = IsExpectedMode ? stats.AveragePerMonthExpected : stats.AveragePerMonthActual;
        AveragePerYearValue = IsExpectedMode ? stats.AveragePerYearExpected : stats.AveragePerYearActual;
    }

    [RelayCommand]
    private void ShowExpected() => IsExpectedMode = true;

    [RelayCommand]
    private void ShowActual() => IsExpectedMode = false;

    public enum ShareView
    {
        Characters,
        Submarines,
        Items,
    }

    /// <summary>
    /// 占比卡一次只显示一个维度（角色 / 按艇 / 道具）。角色 1 对 4 艘艇，并排两列卡高度対不齐，
    /// 所以收进一张卡里用页签切换。
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCharacterShareTab))]
    [NotifyPropertyChangedFor(nameof(IsSubmarineShareTab))]
    [NotifyPropertyChangedFor(nameof(IsItemShareTab))]
    private ShareView _shareTab = ShareView.Characters;

    public bool IsCharacterShareTab => ShareTab == ShareView.Characters;

    public bool IsSubmarineShareTab => ShareTab == ShareView.Submarines;

    public bool IsItemShareTab => ShareTab == ShareView.Items;

    [RelayCommand]
    private void ShowCharacterShare() => ShareTab = ShareView.Characters;

    [RelayCommand]
    private void ShowSubmarineShare() => ShareTab = ShareView.Submarines;

    [RelayCommand]
    private void ShowItemShare() => ShareTab = ShareView.Items;

    private void ApplyFilter()
    {
        _filtered = Filter.Apply(_all);
        _scoped = Scope(_filtered);

        LootStatisticsSnapshot stats = LootStatistics.Compute(_scoped);

        TotalLabel = GilCompact(stats.TotalValue);
        TotalDetailLabel = GilDetail(stats.TotalValue);
        AveragePerDayLabel = GilCompact(stats.AveragePerDay);
        AveragePerDayDetailLabel = GilDetail(stats.AveragePerDay);
        _lastStatistics = stats;
        RefreshAverageValues();

        ApplyAverageLabels();

        SpanLabel = stats.RecordCount == 0
            ? Loc.Get("stats.noRecords")
            : Loc.Format("stats.span", $"{stats.FirstDate:yyyy-MM-dd}", stats.OperatingDays, stats.RecordCount);

        ItemCountLabel = Loc.Format("stats.itemCount", stats.ItemCount);

        Items.Clear();
        foreach (LootStatisticsItem item in stats.ItemsByValue)
            Items.Add(new ItemShareRowViewModel(item, ResolveItemName(item.ItemId, item.ItemName)));

        Characters.Clear();
        foreach (LootStatisticsCharacter item in stats.ByCharacter)
            Characters.Add(new CharacterShareRowViewModel(item, NameOf(item.CharacterId)));

        SubmarineShares.Clear();
        foreach (LootStatisticsSubmarine item in stats.BySubmarine)
            SubmarineShares.Add(new SubmarineShareRowViewModel(item, SubmarineNameOf(item.SubmarineId)));

        RefreshTrend();

        OnPropertyChanged(nameof(HasRecords));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void ShowDaily()
    {
        IsMonthly = false;
        RefreshTrend();
    }

    [RelayCommand]
    private void ShowMonthly()
    {
        IsMonthly = true;
        RefreshTrend();
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        if (_topLevelProvider() is not { } topLevel)
        {
            StatusMessage = Loc.Get("stats.pickerUnavailable");
            return;
        }

        try
        {
            IStorageFile? file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.Get("stats.exportTitle"),
                SuggestedFileName = string.Create(
                    CultureInfo.InvariantCulture,
                    $"subledger-{DateTime.Now:yyyyMMdd-HHmm}.csv"),
                FileTypeChoices =
                [
                    new FilePickerFileType(Loc.Get("stats.csvType"))
                    {
                        Patterns = ["*.csv"],
                        MimeTypes = ["text/csv"],
                    },
                ],
            }).ConfigureAwait(true);

            if (file is null)
                return;

            string path = file.Path.LocalPath;
            string csv = LootCsvExporter.ToCsv(_filtered, _names);
            await LootCsvExporter.WriteAsync(path, csv).ConfigureAwait(true);

            int rows = _filtered.Sum(x => x.Items.Count);
            StatusMessage = Loc.Format("stats.exported", rows, path);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("stats.exportFailed", exception.Message);
        }
    }

    /// <summary>
    /// Records from a switched-off submarine drop out. Records with no submarine stay: the log line
    /// carried no name, which is not the same as the player excluding it.
    /// </summary>
    private IReadOnlyList<LootRecord> Scope(IReadOnlyList<LootRecord> records) =>
        _excludedSubmarines.Count == 0
            ? records
            : [.. records.Where(x => x.SubmarineId is not { } id || !_excludedSubmarines.Contains(id))];

    private void RefreshTrend() =>
        Trend = LootTrend.Compute(
            _scoped,
            IsMonthly ? TrendGranularity.Month : TrendGranularity.Day,
            IsMonthly ? MonthlyTrendWindow : DailyTrendWindow);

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

    private string NameOf(Guid characterId) =>
        _names.GetValueOrDefault(characterId, Loc.Get("stats.unknownCharacter"));

    private string SubmarineNameOf(Guid? submarineId) => submarineId is { } id
        ? _submarineNames.GetValueOrDefault(id, Loc.Get("stats.unknownSubmarine"))
        : Loc.Get("records.subUnmarked");

    /// <summary>Primary: rounded magnitude with a unit.</summary>
    private static string GilCompact(long value) => GilFormat.Compact(value);

    private static string GilCompact(double value) => GilFormat.Compact((long)value);

    /// <summary>Secondary: exact value. Below 10k it equals the primary; left empty to save space.</summary>
    private static string GilDetail(long value) => GilFormat.HasDetail(value) ? GilFormat.Full(value) : string.Empty;

    private static string GilDetail(double value) => GilDetail((long)value);
}
