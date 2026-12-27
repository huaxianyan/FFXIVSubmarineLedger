using FFXIVSubmarineLedger.Domain.Settings;
using FFXIVSubmarineLedger.Application.Updates;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Desktop.Services;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly ApplicationComposition _composition;
    private readonly ChatLogDump _chatDump;

    public MainWindowViewModel(ApplicationComposition composition, Func<TopLevel?> topLevelProvider)
    {
        _composition = composition;
        _chatDump = new ChatLogDump(composition.DataDirectory);

        Characters = new CharacterManagerViewModel(
            composition.Characters,
            composition.Roster,
            composition.Submarines,
            composition.Records,
            topLevelProvider);
        Records = new RecordsPageViewModel(
            topLevelProvider,
            Characters,
            composition.Characters,
            composition.Records,
            composition.Submarines,
            composition.CatalogSource,
            composition.ItemIcons,
            _chatDump);
        Ledger = new LedgerPageViewModel(
            composition.Records,
            composition.Submarines,
            composition.Characters,
            topLevelProvider,
            composition.CatalogSource);
        Statistics = new StatisticsPageViewModel(
            composition.Records,
            composition.Submarines,
            composition.Characters,
            topLevelProvider,
            composition.CatalogSource);
        Settings = new SettingsPageViewModel(
            topLevelProvider,
            composition.Backup,
            composition.Settings,
            composition.Updates,
            composition.DataDirectory,
            composition.Database.DatabasePath,
            composition.CatalogSource,
            _chatDump);

        // Manual entry writes records behind the other pages' backs; reload them so totals match.
        Records.RecordsChanged += async (_, _) =>
        {
            await Ledger.LoadAsync().ConfigureAwait(true);
            await Statistics.LoadAsync().ConfigureAwait(true);
        };

        // A submarine joining or leaving the statistics changes every total on that page.
        Characters.SubmarinesCountedChanged += async (_, _) =>
            await Statistics.LoadAsync().ConfigureAwait(true);

        // After a language switch, page headers, tab labels and statistics strings must follow.
        Loc.Instance.LanguageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(PageTitle));

            Records.Relocalize();
            Characters.Relocalize();
            Settings.Relocalize();
            Ledger.Relocalize();
            Statistics.Relocalize();
            Ledger.Filter.Relocalize();
            Statistics.Filter.Relocalize();

            if (_updateAvailableVersion.Length > 0)
                UpdateNotice = Loc.Format("status.updateAvailable", _updateAvailableVersion);
        };
    }

    public CharacterManagerViewModel Characters { get; }

    public RecordsPageViewModel Records { get; }

    public LedgerPageViewModel Ledger { get; }

    public StatisticsPageViewModel Statistics { get; }

    public SettingsPageViewModel Settings { get; }

    /// <summary>Auto-check for updates once, after the main window has rendered its first frame.</summary>
    public void StartStartupUpdateCheck() => _ = CheckForUpdatesOnStartupAsync();

    private string _updateAvailableVersion = string.Empty;

    /// <summary>Auto-check for updates once at startup; a failed check stays quiet and never disturbs bookkeeping.</summary>
    private async Task CheckForUpdatesOnStartupAsync()
    {
        try
        {
            AppSettings options = await _composition.Settings.GetAsync().ConfigureAwait(true);
            if (!options.CheckForUpdates)
                return;

            UpdateCheckResult result = await _composition.Updates.CheckAsync().ConfigureAwait(true);

            if (result is { Status: UpdateStatus.Available, Release: { } release })
            {
                _updateAvailableVersion = release.Version;
                UpdateNotice = Loc.Format("status.updateAvailable", release.Version);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed update check must not occupy the status bar: the user did not ask for it.
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRecordsPage))]
    [NotifyPropertyChangedFor(nameof(IsLedgerPage))]
    [NotifyPropertyChangedFor(nameof(IsFilterPage))]
    [NotifyPropertyChangedFor(nameof(ActiveFilter))]
    [NotifyPropertyChangedFor(nameof(IsStatisticsPage))]
    [NotifyPropertyChangedFor(nameof(IsCharactersPage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    [NotifyPropertyChangedFor(nameof(PageTitle))]
    private NavigationPage _currentPage = NavigationPage.Records;

    /// <summary>
    /// Only set when the startup check finds a newer release; the sidebar shows it at the bottom
    /// and stays empty otherwise. Load status ("N characters loaded") is not shown: it says nothing
    /// the user needs to act on.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdateNotice))]
    private string _updateNotice = string.Empty;

    public bool HasUpdateNotice => UpdateNotice.Length > 0;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady))]
    private bool _isLoading = true;

    /// <summary>
    /// The window is shown only after InitializeAsync finishes, so this stays false until the
    /// initial data is ready; tests and the render probe still flip it to expose the shell.
    /// </summary>
    public bool IsReady => !IsLoading;

    public bool IsRecordsPage => CurrentPage == NavigationPage.Records;

    public bool IsLedgerPage => CurrentPage == NavigationPage.Ledger;

    /// <summary>The title-bar filter is meaningful only on these two pages.</summary>
    public bool IsFilterPage => CurrentPage is NavigationPage.Ledger or NavigationPage.Statistics;

    /// <summary>The current page's filter; the title bar binds to it.</summary>
    public RecordFilter ActiveFilter => CurrentPage == NavigationPage.Statistics
        ? Statistics.Filter
        : Ledger.Filter;

    public bool IsStatisticsPage => CurrentPage == NavigationPage.Statistics;

    public bool IsCharactersPage => CurrentPage == NavigationPage.Characters;

    public bool IsSettingsPage => CurrentPage == NavigationPage.Settings;

    public string PageTitle => CurrentPage switch
    {
        NavigationPage.Records => Loc.Get("nav.records"),
        NavigationPage.Ledger => Loc.Get("nav.ledger"),
        NavigationPage.Statistics => Loc.Get("nav.statistics"),
        NavigationPage.Characters => Loc.Get("nav.characters"),
        NavigationPage.Settings => Loc.Get("nav.settings"),
        _ => Loc.Get("app.brand"),
    };

    [RelayCommand]
    private void ShowRecords() => CurrentPage = NavigationPage.Records;

    [RelayCommand]
    private void ShowLedger()
    {
        CurrentPage = NavigationPage.Ledger;
        _ = Ledger.LoadAsync();
    }

    [RelayCommand]
    private void ShowStatistics()
    {
        CurrentPage = NavigationPage.Statistics;
        _ = Statistics.LoadAsync();
    }

    [RelayCommand]
    private void ShowCharacters() => CurrentPage = NavigationPage.Characters;

    [RelayCommand]
    private void ShowSettings() => CurrentPage = NavigationPage.Settings;

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            await Characters.LoadAsync().ConfigureAwait(true);
            await Ledger.LoadAsync().ConfigureAwait(true);
            await Statistics.LoadAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task InitializeAsync()
    {
        try
        {
            // Read the debug switch first: if the user enabled it on the settings page, a restarted watch should keep dumping.
            AppSettings settings = await _composition.Settings.GetAsync().ConfigureAwait(true);
            _chatDump.Enabled = settings.DumpChatLog;

            await RefreshAsync().ConfigureAwait(true);
        }
        finally
        {
            IsLoading = false;
        }
    }
}
