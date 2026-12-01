using FFXIVSubmarineLedger.Application.Settings;
using FFXIVSubmarineLedger.Domain.Settings;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <remarks>
/// One check, one cached result: the startup check and the button on the settings page share it.
/// </remarks>
public sealed class UpdateService(
    UpdateChecker checker,
    SettingsService settings,
    Version current,
    IUpdateInstaller? installer = null,
    Func<ProxyMode, ProxyProtocol, string?, int, HttpClient>? clientFactory = null)
{
    /// <summary>Without a platform implementation (tests, other platforms) checking works but installing does not.</summary>
    private static readonly IUpdateInstaller NoInstaller = new NoUpdateInstaller();

    /// <summary>Last check result; null before the first check.</summary>
    public UpdateCheckResult? Last { get; private set; }

    /// <summary>Whether this install can self-update; false for dev builds and read-only directories.</summary>
    public bool CanInstall => Installer.CanInstall && Installer.CanWriteInstallDirectory;

    private IUpdateInstaller Installer => installer ?? NoInstaller;

    /// <summary>Download, verify, extract, then start the updater. The caller should exit afterwards.</summary>
    public async Task<PreparedUpdate> InstallAsync(
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        UpdateCheckResult result = Last ?? await CheckAsync(ct).ConfigureAwait(false);

        if (result.Status != UpdateStatus.Available || result.Release is not { } release)
            throw new InvalidOperationException("没有可安装的新版本。");

        if (!CanInstall)
            throw new InvalidOperationException("当前目录不能自动更新。");

        AppSettings options = await settings.GetAsync(ct).ConfigureAwait(false);

        Func<ProxyMode, ProxyProtocol, string?, int, HttpClient> factory = clientFactory
            ?? throw new InvalidOperationException("没有配置网络客户端，不能下载更新。");

        using HttpClient client = factory(
            options.ProxyMode,
            options.ProxyProtocol,
            options.ProxyHost,
            options.ProxyPort);

        // The package is ~60MB; the default 100s timeout cuts off slow networks mid-download.
        client.Timeout = TimeSpan.FromMinutes(30);

        string staging = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FFXIVSubmarineLedger",
            "updates",
            Guid.NewGuid().ToString("N"));

        PreparedUpdate prepared;
        try
        {
            // Extracting 60MB is synchronous; keep it off the UI thread.
            prepared = await Task.Run(
                () => UpdatePackage.PrepareAsync(client, release, staging, progress, ct),
                ct).ConfigureAwait(false);

            Installer.Launch(prepared);
        }
        catch (Exception)
        {
            // A failed install must not leave 60MB staging dirs piling up in LocalAppData forever.
            // If the updater already started, its exe is locked and deletion fails — leave it for next
            // time rather than swallowing the original exception.
            TryDeleteStaging(staging);
            throw;
        }

        return prepared;
    }

    private static void TryDeleteStaging(string staging)
    {
        try
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
        catch (IOException)
        {
            // Locked files stay; a missing cleanup path would be the real problem.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public Version Current { get; } = current;

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
    {
        AppSettings options = await settings.GetAsync(ct).ConfigureAwait(false);

        Last = await checker
            .CheckAsync(
                Current,
                options.ProxyMode,
                options.ProxyProtocol,
                options.ProxyHost,
                options.ProxyPort,
                ct)
            .ConfigureAwait(false);

        return Last;
    }
}

/// <summary>Stub: with no platform updater wired in, every install action is unavailable.</summary>
file sealed class NoUpdateInstaller : IUpdateInstaller
{
    public string InstallDirectory => AppContext.BaseDirectory;

    public bool CanInstall => false;

    public bool CanWriteInstallDirectory => false;

    public void Launch(PreparedUpdate update) =>
        throw new InvalidOperationException("当前版本不支持自动更新。");
}
