using FFXIVSubmarineLedger.Application.Updates;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Backup;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Settings;
using FFXIVSubmarineLedger.Domain.Settings;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Platform.Windows;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// Settings page. Beyond showing where data lives, its main job is getting data OUT —
/// the database sits in AppData, and without an export path there is effectively no backup.
/// </summary>
public sealed partial class SettingsPageViewModel(
    Func<TopLevel?> topLevelProvider,
    BackupService backup,
    SettingsService settings,
    UpdateService updates,
    string dataDirectory,
    string databasePath,
    Lazy<ItemCatalog> catalog,
    ChatLogDump chatDump) : ObservableObject
{
    /// <summary>Colour theme options; labels follow the display language.</summary>
    public IReadOnlyList<ThemeChoice> ThemeOptions { get; private set; } = BuildThemeOptions();

    [ObservableProperty]
    private ThemeChoice? _selectedTheme;

    /// <summary>Sync the theme dropdown on first show; startup already applied the saved theme.</summary>
    public void EnsureThemeSelected()
        => SelectedTheme ??= ThemeOptions.FirstOrDefault(x => x.Theme == ThemeManager.Current) ?? ThemeOptions[0];

    partial void OnSelectedThemeChanged(ThemeChoice? value)
    {
        if (value is null || value.Theme == ThemeManager.Current)
            return;

        ThemeManager.Apply(value.Theme);
        _ = settings.SetUiThemeAsync(value.Theme);
        StatusMessage = Loc.Format("settings.themeChanged", value.Label);
    }

    /// <summary>Proxy mode options; text follows the language and is rebuilt on switch.</summary>
    public IReadOnlyList<ProxyOption> ProxyOptions { get; private set; } = BuildProxyOptions();

    /// <summary>Protocol options for the custom proxy.</summary>
    public IReadOnlyList<ProtocolOption> ProtocolOptions { get; private set; } = BuildProtocolOptions();

    public string CurrentVersionLabel => Loc.Format("settings.currentVersion", AppVersion.Describe(updates.Current));

    /// <summary>Whether to check for updates at startup.</summary>
    [ObservableProperty]
    private bool _checkForUpdates = true;

    [ObservableProperty]
    private ProxyOption? _selectedProxy;

    [ObservableProperty]
    private ProtocolOption? _selectedProtocol;

    [ObservableProperty]
    private string _proxyHost = string.Empty;

    /// <summary>Port as a string: clearing the box must not turn into 0.</summary>
    [ObservableProperty]
    private string _proxyPort = string.Empty;

    /// <summary>Last check result, already a human-readable sentence.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdateStatus))]
    private string _updateStatusLabel = string.Empty;

    public bool HasUpdateStatus => UpdateStatusLabel.Length > 0;

    /// <summary>"Open release page" shows only when there is a page to open.</summary>
    [ObservableProperty]
    private bool _hasRelease;

    private ReleaseInfo? _release;

    /// <summary>Protocol/host/port fields apply only in custom mode.</summary>
    public bool CanEditProxy => SelectedProxy?.Mode == ProxyMode.Custom;

    /// <summary>Debug dump directory, shown as a path in the UI.</summary>
    public string ChatLogFolder => chatDump.Folder;

    /// <summary>Debug mode: dump raw chat lines to txt so other-language users can send back samples.</summary>
    [ObservableProperty]
    private bool _dumpChatLog;

    partial void OnDumpChatLogChanged(bool value)
    {
        // The runtime switch follows; also applied on load so the watch starts in the right state.
        chatDump.Enabled = value;

        if (_loadingUpdateOptions)
            return;

        _ = SaveDumpChatLogAsync(value);
    }

    private async Task SaveDumpChatLogAsync(bool value)
    {
        try
        {
            await settings.SetDumpChatLogAsync(value).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("settings.saveFailed", exception.Message);
        }
    }

    /// <summary>No write-back while loading, or merely opening the page writes the DB.</summary>
    private bool _loadingUpdateOptions;

    partial void OnCheckForUpdatesChanged(bool value)
    {
        if (!_loadingUpdateOptions)
            SaveUpdateOptions();
    }

    partial void OnSelectedProxyChanged(ProxyOption? value)
    {
        OnPropertyChanged(nameof(CanEditProxy));

        if (!_loadingUpdateOptions)
            SaveUpdateOptions();
    }

    /// <summary>On protocol change, fill the port with that protocol's default — no need to look it up.</summary>
    partial void OnSelectedProtocolChanged(ProtocolOption? value)
    {
        if (_loadingUpdateOptions || value is null)
            return;

        int current = ParsedPort();

        // Replace only when the port is empty or still another protocol's default; never overwrite a user-typed value.
        if (current == 0 || IsDefaultPortOfAnotherProtocol(current))
            ProxyPort = ProxySelector.DefaultPort(value.Protocol).ToString(CultureInfo.InvariantCulture);

        SaveUpdateOptions();
    }

    /// <summary>Load settings when the page becomes visible.</summary>
    public void EnsureUpdateOptionsLoaded()
    {
        if (SelectedProxy is not null)
            return;

        ThemeOptions = BuildThemeOptions();
        OnPropertyChanged(nameof(ThemeOptions));
        SelectedTheme = ThemeOptions.FirstOrDefault(x => x.Theme == ThemeManager.Current) ?? ThemeOptions[0];

        ProxyOptions = BuildProxyOptions();
        OnPropertyChanged(nameof(ProxyOptions));
        ProtocolOptions = BuildProtocolOptions();
        OnPropertyChanged(nameof(ProtocolOptions));

        // Settings are cached; this is a local SQLite read, fine to await synchronously.
        AppSettings current = settings.GetAsync().GetAwaiter().GetResult();

        _loadingUpdateOptions = true;
        try
        {
            CheckForUpdates = current.CheckForUpdates;
            ProtocolOptions = BuildProtocolOptions();
            SelectedProtocol = ProtocolOptions.FirstOrDefault(x => x.Protocol == current.ProxyProtocol)
                               ?? ProtocolOptions[0];
            ProxyHost = current.ProxyHost;
            ProxyPort = current.ProxyPort > 0
                ? current.ProxyPort.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            SelectedProxy = ProxyOptions.FirstOrDefault(x => x.Mode == current.ProxyMode) ?? ProxyOptions[0];
            DumpChatLog = current.DumpChatLog;
        }
        finally
        {
            _loadingUpdateOptions = false;
        }

        OnPropertyChanged(nameof(CanEditProxy));

        if (updates.Last is { } last)
            ShowResult(last);
    }

    /// <summary>Save update and proxy settings, called on lost focus to avoid a DB write per keystroke.</summary>
    public bool SaveUpdateOptions()
    {
        if (SelectedProxy is null)
            return true;

        int port = ParsedPort();

        if (SelectedProxy.Mode == ProxyMode.Custom)
        {
            string? problem = ProxySelector.Validate(
                SelectedProtocol?.Protocol ?? ProxyProtocol.Http, ProxyHost, port);

            if (problem is not null)
            {
                StatusMessage = Loc.Get(problem);
                return false;
            }
        }

        StatusMessage = string.Empty;
        _ = settings.SetUpdateOptionsAsync(
            CheckForUpdates,
            SelectedProxy.Mode,
            SelectedProtocol?.Protocol ?? ProxyProtocol.Http,
            ProxyHost,
            port);
        return true;
    }

    /// <summary>Parse the port field; non-numeric or empty counts as 0.</summary>
    private int ParsedPort() =>
        int.TryParse(ProxyPort, NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) ? port : 0;

    /// <summary>Whether the port is another protocol's default — if so it should follow the protocol change.</summary>
    private static bool IsDefaultPortOfAnotherProtocol(int port) =>
        Enum.GetValues<ProxyProtocol>().Any(x => ProxySelector.DefaultPort(x) == port);

    [RelayCommand]
    private async Task CheckNowAsync()
    {
        UpdateStatusLabel = Loc.Get("settings.checking");

        UpdateCheckResult result = await updates.CheckAsync().ConfigureAwait(true);
        ShowResult(result);
    }

    /// <summary>"Download and install" shows only with a new version AND a writable install directory.</summary>
    [ObservableProperty]
    private bool _canInstallUpdate;

    [ObservableProperty]
    private bool _installingUpdate;

    /// <summary>Download progress, e.g. "12.3 / 58.9 MB"; empty when not downloading.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInstallProgress))]
    private string _installProgress = string.Empty;

    public bool HasInstallProgress => InstallProgress.Length > 0;

    [RelayCommand]
    private async Task InstallUpdateAsync()
    {
        if (InstallingUpdate)
            return;

        InstallingUpdate = true;
        InstallProgress = Loc.Get("settings.updateDownloadStarting");

        try
        {
            // Download + verify + extract can take tens of seconds; progress tracks downloaded size.
            Progress<UpdateDownloadProgress> progress = new(x => InstallProgress = DescribeProgress(x));

            await updates.InstallAsync(progress).ConfigureAwait(true);

            UpdateStatusLabel = Loc.Get("settings.updateInstalling");
            InstallProgress = string.Empty;

            // The updater waits for this process to exit; a real exit is required or files cannot be replaced.
            if (ShutdownForUpdate is { } shutdown)
                shutdown();
            else
                Environment.Exit(0);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            UpdateStatusLabel = Loc.Format("settings.updateInstallFailed", exception.Message);
        }
        finally
        {
            InstallingUpdate = false;
            CanInstallUpdate = updates.CanInstall && HasRelease;
        }
    }

    /// <summary>Exit the app and hand over to the updater; injected by the window layer.</summary>
    public Action? ShutdownForUpdate { get; set; }

    private static string DescribeProgress(UpdateDownloadProgress progress) =>
        progress.Total is { } total && total > 0
            ? Loc.Format("settings.updateDownloadProgress", Megabytes(progress.Downloaded), Megabytes(total))
            : Loc.Format("settings.updateDownloaded", Megabytes(progress.Downloaded));

    private static string Megabytes(long bytes) =>
        (bytes / 1024.0 / 1024.0).ToString("0.0", CultureInfo.InvariantCulture);

    [RelayCommand]
    private void OpenRelease()
    {
        if (_release is { } release)
            WindowsShell.OpenUrl(release.HtmlUrl);
    }

    /// <summary>
    /// Available display languages come straight from the shipped resources: adding a language is
    /// one resource file, no code change. Language affects UI and item names only, never collection.
    /// </summary>
    public IReadOnlyList<LanguageChoice> Languages { get; } =
    [
        .. Loc.Available.Select(x => new LanguageChoice(x.Tag, x.Name)),
    ];

    [ObservableProperty]
    private LanguageChoice? _selectedLanguage = null;

    /// <summary>Sync the language dropdown on first show.</summary>
    public void EnsureLanguageSelected()
        => SelectedLanguage ??= Languages.FirstOrDefault(x => x.Tag == Loc.Instance.Language) ?? Languages[0];

    partial void OnSelectedLanguageChanged(LanguageChoice? value)
    {
        if (value is null || value.Tag == Loc.Instance.Language || !Loc.Instance.SetLanguage(value.Tag))
            return;

        _ = settings.SetUiLanguageAsync(value.Tag);
        StatusMessage = Loc.Get("settings.languageChanged");
    }

    public string DataDirectory { get; } = dataDirectory;

    public string DatabasePathLabel { get; } = databasePath;

    [ObservableProperty]
    private string _catalogLabel = string.Empty;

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

    /// <summary>Called on first show, avoiding file reads in the constructor.</summary>
    public void EnsureCatalogLoaded()
    {
        CatalogLabel = Loc.Get("settings.catalogLoading");
        LoadCatalogLabel();
    }

    /// <summary>Rebuild code-composed strings after a language switch.</summary>
    public void Relocalize()
    {
        EnsureLanguageSelected();
        LoadCatalogLabel();
        RelocalizeOptions();
        OnPropertyChanged(nameof(CurrentVersionLabel));

        if (updates.Last is { } last)
            ShowResult(last);
        else if (UpdateStatusLabel.Length > 0)
            UpdateStatusLabel = string.Empty;
    }

    /// <summary>Rebuild option labels while keeping the user's current choices without saving.</summary>
    private void RelocalizeOptions()
    {
        UiTheme selectedTheme = SelectedTheme?.Theme ?? ThemeManager.Current;
        ThemeOptions = BuildThemeOptions();
        OnPropertyChanged(nameof(ThemeOptions));
        SelectedTheme = ThemeOptions.FirstOrDefault(x => x.Theme == selectedTheme) ?? ThemeOptions[0];

        ProxyMode selectedProxy = SelectedProxy?.Mode ?? ProxyMode.System;
        ProxyProtocol selectedProtocol = SelectedProtocol?.Protocol ?? ProxyProtocol.Http;
        bool previousLoading = _loadingUpdateOptions;
        _loadingUpdateOptions = true;
        try
        {
            ProxyOptions = BuildProxyOptions();
            OnPropertyChanged(nameof(ProxyOptions));
            ProtocolOptions = BuildProtocolOptions();
            OnPropertyChanged(nameof(ProtocolOptions));
            SelectedProtocol = ProtocolOptions.FirstOrDefault(x => x.Protocol == selectedProtocol) ?? ProtocolOptions[0];
            SelectedProxy = ProxyOptions.FirstOrDefault(x => x.Mode == selectedProxy) ?? ProxyOptions[0];
        }
        finally
        {
            _loadingUpdateOptions = previousLoading;
        }

        OnPropertyChanged(nameof(CanEditProxy));
    }

    private void ShowResult(UpdateCheckResult result)
    {
        _release = result.Release;
        HasRelease = result.Status == UpdateStatus.Available && result.Release is not null;
        CanInstallUpdate = HasRelease && result.Release!.CanUpdate && updates.CanInstall;

        UpdateStatusLabel = result.Status switch
        {
            UpdateStatus.Available => Loc.Format("settings.updateAvailable", result.Release!.Version, AppVersion.Describe(result.Current)),
            UpdateStatus.UpToDate => Loc.Format("settings.upToDate", AppVersion.Describe(result.Current)),
            _ => DescribeFailure(result),
        };
    }

    private static string DescribeFailure(UpdateCheckResult result) => result.Failure switch
    {
        UpdateFailure.HttpStatus => Loc.Format("settings.updateFailedHttp", result.HttpStatus ?? 0),
        UpdateFailure.BadResponse => Loc.Get("settings.updateFailedBadResponse"),
        _ => Loc.Format("settings.updateFailedNetwork", result.Detail ?? string.Empty),
    };

    private static IReadOnlyList<ProtocolOption> BuildProtocolOptions() =>
    [
        new(ProxyProtocol.Http, "HTTP"),
        new(ProxyProtocol.Socks5, "SOCKS5"),
        new(ProxyProtocol.Socks4, "SOCKS4"),
        new(ProxyProtocol.Socks4a, "SOCKS4a"),
    ];

    private static IReadOnlyList<ThemeChoice> BuildThemeOptions() =>
    [
        new(UiTheme.Classic, Loc.Get("settings.themeClassic")),
        new(UiTheme.Paper, Loc.Get("settings.themePaper")),
    ];

    private static IReadOnlyList<ProxyOption> BuildProxyOptions() =>
    [
        new(ProxyMode.System, Loc.Get("settings.proxySystem")),
        new(ProxyMode.Direct, Loc.Get("settings.proxyDirect")),
        new(ProxyMode.Custom, Loc.Get("settings.proxyCustom")),
    ];

    private void LoadCatalogLabel()
    {
        try
        {
            CatalogLabel = Loc.Format("settings.catalog", catalog.Value.Entries.Count, ItemCatalog.DefaultPath);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or FileNotFoundException)
        {
            CatalogLabel = Loc.Format("settings.catalogFailed", exception.Message);
        }
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            WindowsShell.OpenFolder(DataDirectory);
            StatusMessage = Loc.Get("settings.opened");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("settings.openFailed", exception.Message);
        }
    }

    [RelayCommand]
    private void OpenChatLogFolder()
    {
        try
        {
            // The directory does not exist until the first dump; create it before opening so the user sees where files land.
            Directory.CreateDirectory(ChatLogFolder);
            WindowsShell.OpenFolder(ChatLogFolder);
            StatusMessage = Loc.Get("settings.openedChatLog");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("settings.openFailed", exception.Message);
        }
    }

    [RelayCommand]
    private async Task ExportBackupAsync()
    {
        if (topLevelProvider() is not { } topLevel)
        {
            StatusMessage = Loc.Get("settings.pickerUnavailable");
            return;
        }

        try
        {
            IStorageFile? file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.Get("settings.exportTitle"),
                SuggestedFileName = string.Create(
                    CultureInfo.InvariantCulture,
                    $"subledger-backup-{DateTime.Now:yyyyMMdd-HHmm}.json"),
                FileTypeChoices = [BackupFileType],
            }).ConfigureAwait(true);

            if (file is null)
                return;

            string path = file.Path.LocalPath;
            BackupSummary summary = await backup.ExportAsync(path).ConfigureAwait(true);

            StatusMessage = Loc.Format("settings.exported", path, summary.Characters, summary.Records, summary.Items);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("settings.exportFailed", exception.Message);
        }
    }

    /// <summary>
    /// Import replaces everything, so snapshot the current data into the data directory first —
    /// a wrong import can be rolled back.
    /// </summary>
    [RelayCommand]
    private async Task ImportBackupAsync()
    {
        if (topLevelProvider() is not { } topLevel)
        {
            StatusMessage = Loc.Get("settings.pickerUnavailable");
            return;
        }

        try
        {
            IReadOnlyList<IStorageFile> files = await topLevel.StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = Loc.Get("settings.importTitle"),
                    AllowMultiple = false,
                    FileTypeFilter = [BackupFileType],
                }).ConfigureAwait(true);

            if (files.Count == 0)
                return;

            string safetyPath = Path.Combine(
                DataDirectory,
                "backups",
                string.Create(CultureInfo.InvariantCulture, $"before-import-{DateTime.Now:yyyyMMdd-HHmmss}.json"));

            await backup.ExportAsync(safetyPath).ConfigureAwait(true);

            BackupSummary summary = await backup.ImportAsync(files[0].Path.LocalPath).ConfigureAwait(true);

            StatusMessage = Loc.Format("settings.imported", summary.Characters, summary.Records, safetyPath);
        }
        catch (ValidationException exception)
        {
            StatusMessage = Loc.Format("settings.importRejected", exception.Message);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("settings.importFailed", exception.Message);
        }
    }

    private static FilePickerFileType BackupFileType => new(Loc.Get("settings.backupFileType"))
    {
        Patterns = ["*.json"],
        MimeTypes = ["application/json"],
    };
}
