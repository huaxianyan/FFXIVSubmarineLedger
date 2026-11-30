using FFXIVSubmarineLedger.Application.Settings;
using FFXIVSubmarineLedger.Domain.Settings;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <summary>
/// 更新检查的门面：读设置里的代理、只查一次、留住上次结果。
///
/// 启动时自动查一次，设置页手动查也走这里，两边拿到的是同一份结果。
/// </summary>
public sealed class UpdateService(
    UpdateChecker checker,
    SettingsService settings,
    Version current,
    IUpdateInstaller? installer = null,
    Func<ProxyMode, ProxyProtocol, string?, int, HttpClient>? clientFactory = null)
{
    /// <summary>没有平台实现时（测试、其他平台）只能检查，不能装。</summary>
    private static readonly IUpdateInstaller NoInstaller = new NoUpdateInstaller();

    /// <summary>上次检查的结果。没查过时为 null。</summary>
    public UpdateCheckResult? Last { get; private set; }

    /// <summary>能不能在这个目录上自动更新。开发构建或只读目录都是 false。</summary>
    public bool CanInstall => Installer.CanInstall && Installer.CanWriteInstallDirectory;

    private IUpdateInstaller Installer => installer ?? NoInstaller;

    /// <summary>下载、校验、解压，然后把更新器拉起来。返回后调用方应退出程序。</summary>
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

        // 更新包有 60MB 上下，默认 100 秒的超时会在慢网络上刚好卡住。
        client.Timeout = TimeSpan.FromMinutes(30);

        string staging = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FFXIVSubmarineLedger",
            "updates",
            Guid.NewGuid().ToString("N"));

        PreparedUpdate prepared;
        try
        {
            // 解压 60MB 是同步的，别占着界面线程。
            prepared = await Task.Run(
                () => UpdatePackage.PrepareAsync(client, release, staging, progress, ct),
                ct).ConfigureAwait(false);

            Installer.Launch(prepared);
        }
        catch (Exception)
        {
            // 失败的安装不能留下一层 60MB 的暂存目录在 LocalAppData 里无限堆积。
            // 更新器进程若已拉起来就删不掉（exe 被占），删不掉留着下次再说，不掩盖原始异常。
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
            // 文件被占用就留着；没有回收路径才是真正的问题。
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

/// <summary>占位实现：没接平台更新器时一切「安装」动作都不可用。</summary>
file sealed class NoUpdateInstaller : IUpdateInstaller
{
    public string InstallDirectory => AppContext.BaseDirectory;

    public bool CanInstall => false;

    public bool CanWriteInstallDirectory => false;

    public void Launch(PreparedUpdate update) =>
        throw new InvalidOperationException("当前版本不支持自动更新。");
}
