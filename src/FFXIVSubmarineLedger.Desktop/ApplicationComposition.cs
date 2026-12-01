using FFXIVSubmarineLedger.Application.Updates;
using System.Reflection;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Backup;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Settings;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Domain.Settings;
using FFXIVSubmarineLedger.Infrastructure.Persistence;
using FFXIVSubmarineLedger.Platform.Windows;
using FFXIVSubmarineLedger.Platform.Windows.Updates;

namespace FFXIVSubmarineLedger.Desktop;

/// <summary>Composition root: manual wiring, no DI container.</summary>
public sealed class ApplicationComposition
{
    /// <summary>Repository for update checks (the GitHub API path).</summary>
    private const string RepositorySlug = "huaxianyan/FFXIVSubmarineLedger";

    private ApplicationComposition(SqliteDatabase database, string dataDirectory)
    {
        Database = database;
        DataDirectory = dataDirectory;

        // Schema must exist before the settings read below: settings live in the settings table, which a
        // fresh install does not have yet — reading first failed with "no such table" on every release
        // before v0.1.2.
        database.Initialize();

        ICharacterRepository characterRepository = new SqliteCharacterRepository(database);
        ISettingsStore settingsStore = new SqliteSettingsStore(database);

        Characters = new CharacterService(characterRepository);
        Settings = new SettingsService(settingsStore);
        Records = new SqliteLootRecordRepository(database);
        Submarines = new SqliteSubmarineRepository(database);
        Roster = new RosterEditor(characterRepository, Submarines, Records);
        Backup = new BackupService(new SqliteBackupStore(database));

        Version currentVersion = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 1, 0);
        HttpClient BuildClient(ProxyMode mode, ProxyProtocol protocol, string? host, int port) =>
            new(ProxySelector.CreateHandler(mode, protocol, host, port));

        Updates = new UpdateService(
            new UpdateChecker(RepositorySlug, BuildClient),
            Settings,
            currentVersion,
            new WindowsUpdateInstaller(),
            BuildClient);

        // The UI language must be decided before the window opens, or the first paint flashes the default language.
        AppSettings settings = Settings.GetAsync().GetAwaiter().GetResult();
        Loc.Instance.SetLanguage(settings.UiLanguage);

        // The catalog loads lazily; a missing catalog must not prevent the app from starting.
        CatalogSource = new Lazy<ItemCatalog>(() => ItemCatalog.Load());

        ItemIcons = new ItemIconCache(
            () => BuildClient(settings.ProxyMode, settings.ProxyProtocol, settings.ProxyHost, settings.ProxyPort),
            DataDirectory);
    }

    public Lazy<ItemCatalog> CatalogSource { get; }

    /// <summary>Downloads item icons on first use and caches them under the data directory.</summary>
    public ItemIconCache ItemIcons { get; }

    public SqliteDatabase Database { get; }

    public string DataDirectory { get; }

    public CharacterService Characters { get; }

    /// <summary>Whole-roster save (name + world + every submarine name validated and written together).</summary>
    public RosterEditor Roster { get; }

    public SettingsService Settings { get; }

    public ILootRecordRepository Records { get; }

    public ISubmarineRepository Submarines { get; }

    /// <summary>Current app version, used by the UI and the user agent.</summary>
    public UpdateService Updates { get; }

    public BackupService Backup { get; }

    public ItemCatalog Catalog => CatalogSource.Value;

    public static ApplicationComposition Create()
    {
        // The app was renamed: migrate the ledger from the old directory, or users will think data was lost.
        WindowsPaths.MigrateLegacyDataDirectory();

        return Create(WindowsPaths.DefaultDataDirectory());
    }

    /// <summary>Compose with an explicit data directory (tests; production uses <see cref="Create()"/>).</summary>
    public static ApplicationComposition Create(string dataDirectory)
    {
        SqliteDatabase database = new(WindowsPaths.DatabasePath(dataDirectory));
        return new ApplicationComposition(database, dataDirectory);
    }
}
