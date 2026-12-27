using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Domain.Settings;

namespace FFXIVSubmarineLedger.Application.Settings;

/// <summary>Settings read/write. Stored as one JSON row in the database, cached in-process.</summary>
public sealed class SettingsService(ISettingsStore store)
{
    private AppSettings? _cached;

    public async Task<AppSettings> GetAsync(CancellationToken ct = default)
        => _cached ??= await store.LoadAsync(ct).ConfigureAwait(false);

    public async Task SaveAsync(AppSettings settings, CancellationToken ct = default)
    {
        await store.SaveAsync(settings, ct).ConfigureAwait(false);
        _cached = settings;
    }

    /// <summary>Switch the UI language and persist it.</summary>
    public async Task SetUiLanguageAsync(string language, CancellationToken ct = default)
    {
        AppSettings settings = await GetAsync(ct).ConfigureAwait(false);
        settings.UiLanguage = language;
        await SaveAsync(settings, ct).ConfigureAwait(false);
    }

    /// <summary>Switch the colour palette and persist it.</summary>
    public async Task SetUiThemeAsync(UiTheme theme, CancellationToken ct = default)
    {
        AppSettings settings = await GetAsync(ct).ConfigureAwait(false);
        settings.UiTheme = theme;
        await SaveAsync(settings, ct).ConfigureAwait(false);
    }

    /// <summary>Store update-check and proxy settings together.</summary>
    public async Task SetUpdateOptionsAsync(
        bool checkForUpdates,
        ProxyMode proxyMode,
        ProxyProtocol proxyProtocol,
        string proxyHost,
        int proxyPort,
        CancellationToken ct = default)
    {
        AppSettings settings = await GetAsync(ct).ConfigureAwait(false);
        settings.CheckForUpdates = checkForUpdates;
        settings.ProxyMode = proxyMode;
        settings.ProxyProtocol = proxyProtocol;
        settings.ProxyHost = proxyHost ?? string.Empty;
        settings.ProxyPort = proxyPort;
        await SaveAsync(settings, ct).ConfigureAwait(false);
    }

    /// <summary>Debug mode: whether raw chat lines are dumped to a txt file.</summary>
    public async Task SetDumpChatLogAsync(bool dump, CancellationToken ct = default)
    {
        AppSettings settings = await GetAsync(ct).ConfigureAwait(false);
        settings.DumpChatLog = dump;
        await SaveAsync(settings, ct).ConfigureAwait(false);
    }
}
