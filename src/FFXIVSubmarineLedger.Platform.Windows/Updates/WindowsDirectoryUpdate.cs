using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using FFXIVSubmarineLedger.Application.Updates;

namespace FFXIVSubmarineLedger.Platform.Windows.Updates;

/// <summary>
/// 目录级自替换。Windows 不允许覆盖正在运行的 EXE，所以主程序把「新版本目录」
/// 解压好、写一份计划，再让新版本自己以更新器身份跑起来；主程序退出后它才动文件。
///
/// 和单文件版（FFXIVConfigManager）的差别只有一处：这里换的是整个程序目录，
/// 所以要先把旧目录整份备份，失败时才能原地还原。
/// </summary>
public static class WindowsDirectoryUpdate
{
    private const string ApplySwitch = "--apply-update";
    private const string CleanupSwitch = "--cleanup-update";
    private const string BackupSuffix = ".update-backup";

    /// <summary>等主程序退出最多 2 分钟；再久就不像是「正在关闭」了。</summary>
    private static readonly TimeSpan ParentExitTimeout = TimeSpan.FromSeconds(120);

    /// <summary>新版本启动后要活过这段时间才算更新成功，否则回滚。</summary>
    private static readonly TimeSpan StartupProbe = TimeSpan.FromSeconds(5);

    /// <summary>等新版本写出启动确认的上限。慢机器冷启动也要在这个时间内进到 Main。</summary>
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);

    private const uint MessageBoxIconError = 0x00000010;

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    /// <summary>
    /// 在 <c>Program.Main</c> 最前面调用。是更新器相关参数就整个接手，返回 true 表示别再往下走。
    /// </summary>
    public static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;

        if (args.Length >= 2 && args[0].Equals(ApplySwitch, StringComparison.Ordinal))
        {
            exitCode = Apply(args[1]);
            return true;
        }

        if (args.Length >= 3 && args[0].Equals(CleanupSwitch, StringComparison.Ordinal))
        {
            // 返回 false 而不是 true：这个进程就是更新后的新版本，清理完要接着把界面打开。
            // 之前这里 return true，等于「更新完程序自己关掉」，用户会以为出事了。
            CleanupInBackground(args[1], args[2]);
            return false;
        }

        return false;
    }

    private static int Apply(string planPath)
    {
        string logPath = Path.Combine(Path.GetTempPath(), "FFXIVSubmarineLedger-update-error.log");
        string? install = null;

        try
        {
            UpdatePackage.Plan plan = UpdatePackage.Plan.Read(planPath);
            logPath = plan.LogPath;
            Log(logPath, $"更新器启动，pid={Environment.ProcessId}，等父进程 {plan.ParentProcessId} 退出");

            WaitForExit(plan.ParentProcessId, ParentExitTimeout);

            install = Path.TrimEndingDirectorySeparator(Path.GetFullPath(plan.InstallDirectory));
            string package = Path.TrimEndingDirectorySeparator(Path.GetFullPath(plan.PackageDirectory));
            string backup = BackupPathFor(install);

            if (!Directory.Exists(install))
                throw new DirectoryNotFoundException($"安装目录不存在：{install}");

            if (!Directory.Exists(package))
                throw new DirectoryNotFoundException($"解压目录不存在：{package}");

            Log(logPath, $"备份 {install} -> {backup}");
            DirectoryMirror.Delete(backup);
            DirectoryMirror.Copy(install, backup, skipDirectoryNames: [BackupSuffix]);

            try
            {
                Log(logPath, "覆盖程序目录");
                DirectoryMirror.Copy(package, install, overwrite: true);

                string executable = Path.Combine(install, UpdatePackage.ExecutableName);
                if (!File.Exists(executable))
                    throw new InvalidDataException("覆盖之后找不到主程序。");

                // 新版本自己负责清理暂存目录：它退出后我们才释放文件句柄。
                string staging = StagingDirectoryFor(package);
                Log(logPath, $"启动新版本 {executable}");
                using Process started = Process.Start(new ProcessStartInfo(executable)
                {
                    UseShellExecute = false,
                    WorkingDirectory = install,
                    Arguments = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{CleanupSwitch} \"{staging}\" {Environment.ProcessId}"),
                }) ?? throw new InvalidOperationException("新版本没能启动。");

                // 光看进程活着不够：.NET 起不来时会弹个错误框挂着，进程一直在但界面没有。
                // 让新版本自己在 Main 一进来就写个确认文件，写了才算真的起来了。
                if (!WaitForStartup(staging, started, StartupTimeout))
                    throw new InvalidOperationException("新版本没有完成启动。");

                Log(logPath, "更新成功，删除备份");
                DirectoryMirror.Delete(backup);
                DropStaleBackupLeftover(install, logPath);
                TryDelete(planPath);
                return 0;
            }
            catch (Exception exception)
            {
                Log(logPath, "覆盖失败，开始回滚：" + exception);
                Rollback(install, backup, logPath);
                ReportFailure(install, exception.Message, logPath);
                return 1;
            }
        }
        catch (Exception exception)
        {
            Log(logPath, "更新失败：" + exception);
            Log(Path.Combine(Path.GetTempPath(), "FFXIVSubmarineLedger-update-error.log"), exception.ToString());
            ReportFailure(install, exception.Message, logPath);
            return 1;
        }
    }

    /// <summary>
    /// 旧版本的备份 bug 会在安装目录**内部**留下一层层 `.update-backup`。
    /// 更新能过（备份时跳过它），但这堆垃圾该顺手清掉：删不掉也不影响使用。
    /// </summary>
    private static void DropStaleBackupLeftover(string install, string logPath)
    {
        string stale = Path.Combine(install, BackupSuffix);
        if (!Directory.Exists(stale))
            return;

        try
        {
            DirectoryMirror.Delete(stale);
            Log(logPath, $"清掉旧版本残留的 {stale}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log(logPath, $"旧版本残留清理失败（不影响使用）：{exception.Message}");
        }
    }

    /// <summary>超长路径能占满整屏，提示里只留首尾，够定位就行。</summary>
    private static string Shorten(string text, int keep = 200)
    {
        if (text.Length <= keep * 2)
            return text;

        return text[..keep] + $" ……（共 {text.Length} 字符）…… " + text[^keep..];
    }

    /// <summary>
    /// 更新器是主程序退出后才跑的，失败时用户面前什么都没有——不吭声就等于「点了安装，程序没了」。
    /// 所以这里先把它拉起来，再弹一个原生提示：哪怕自动更新不成，人也要知道发生了什么、日志在哪。
    /// </summary>
    private static void ReportFailure(string? install, string reason, string logPath)
    {
        if (install is not null)
        {
            string executable = Path.Combine(install, UpdatePackage.ExecutableName);
            if (File.Exists(executable))
            {
                try
                {
                    Log(logPath, "重新启动原来的版本");
                    Process.Start(new ProcessStartInfo(executable)
                    {
                        UseShellExecute = false,
                        WorkingDirectory = install,
                    });
                }
                catch (Exception exception) when (exception is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    Log(logPath, "重新启动原来的版本失败：" + exception.Message);
                }
            }
        }

        // 自动化测试要跑失败分支，弹模态框会把进程挂住。
        if (Environment.GetEnvironmentVariable("FFXIVSUBLEDGER_UPDATE_NO_DIALOG") == "1")
            return;

        try
        {
            _ = MessageBoxW(
                IntPtr.Zero,
                $"这次更新没有完成，程序已回到原来的版本。{Environment.NewLine}{Environment.NewLine}"
                + $"原因：{Shorten(reason)}{Environment.NewLine}{Environment.NewLine}"
                + $"日志：{logPath}{Environment.NewLine}"
                + "也可以到 GitHub 发布页手动下载新版本。",
                "FFXIV 潜艇记账 · 更新未完成",
                MessageBoxIconError);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            Log(logPath, "弹失败提示失败：" + exception.Message);
        }
    }

    /// <summary>
    /// 暂存目录 = 解压目录的父目录，也就是放 update-plan.json 和 started.txt 的那一层。
    /// 只上溯一层：再往上就是整个 updates 目录，清理时会连别的暂存一起删掉。
    /// </summary>
    public static string StagingDirectoryFor(string packageDirectory) =>
        Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(packageDirectory)))
        ?? throw new InvalidOperationException($"解压目录没有父目录：{packageDirectory}");

    /// <summary>
    /// 备份目录放在安装目录**旁边**。安装目录来自 <c>AppContext.BaseDirectory</c>，末尾带分隔符，
    /// 直接把后缀拼上去会得到「安装目录\.update-backup」——复制时自己套自己，卡死在备份这一步。
    /// </summary>
    public static string BackupPathFor(string installDirectory) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory)) + BackupSuffix;

    /// <summary>把备份整份盖回去。回滚本身失败只能留日志了。</summary>
    private static void Rollback(string install, string backup, string logPath)
    {
        try
        {
            if (!Directory.Exists(backup))
            {
                Log(logPath, "没有备份可用，回滚跳过");
                return;
            }

            DirectoryMirror.Copy(backup, install, overwrite: true);
            Log(logPath, "已回滚");
        }
        catch (Exception exception)
        {
            Log(logPath, "回滚失败：" + exception);
        }
    }

    /// <summary>
    /// 新版本启动后清理暂存目录。只有写启动确认这一步是同步的——更新器全靠它判断更新成没成，
    /// 所以必须放在 UI 初始化之前，.NET host 起不来时这里根本不会执行。
    /// 等更新器退出、删目录都丢到后台：更新器要等我们「活着」几秒才算成功，
    /// 主线程在这儿干等的话，用户看到的是「程序关了，半天不出窗口」。
    /// </summary>
    private static void CleanupInBackground(string stagingDirectory, string updaterPid)
    {
        TryWriteMarker(Path.Combine(stagingDirectory, "started.txt"));

        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                if (int.TryParse(updaterPid, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid))
                    WaitForExit(pid, TimeSpan.FromSeconds(60));

                // 刚启动的进程可能还占着文件，删不掉就算了，下次更新会重新建目录。
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    try
                    {
                        DirectoryMirror.Delete(stagingDirectory);
                        return;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        Thread.Sleep(200);
                    }
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // 后台清理失败不能把正常启动的程序带下去；残留的暂存目录下次更新时会重建。
                Debug.WriteLine($"清理暂存目录失败：{exception}");
            }
        });
    }

    private static void WaitForExit(int pid, TimeSpan timeout)
    {
        string? expectedName = null;
        try
        {
            using Process process = Process.GetProcessById(pid);
            expectedName = process.ProcessName;
            if (!process.WaitForExit((int)timeout.TotalMilliseconds))
                throw new TimeoutException($"进程 {pid} 在 {timeout.TotalSeconds:0} 秒内没有退出。");
        }
        catch (ArgumentException)
        {
            // 进程已经没了，正是我们要的状态。
        }
        catch (TimeoutException) when (IsReusedPid(pid, expectedName))
        {
            // 超时时那个 PID 名字对不上：父进程早已退出，PID 被别的程序复用了。
            // 当作已退出继续更新，而不是回滚报错。
        }
    }

    /// <summary>这个 PID 现在的进程名是否已经不是父进程的名字（被系统复用）。</summary>
    private static bool IsReusedPid(int pid, string? expectedName)
    {
        if (string.IsNullOrEmpty(expectedName))
            return false;

        try
        {
            using Process current = Process.GetProcessById(pid);
            return !string.Equals(current.ProcessName, expectedName, StringComparison.Ordinal);
        }
        catch (ArgumentException)
        {
            // 等待期间那个进程又退出了：同样算「父进程已退出」。
            return true;
        }
    }

    /// <summary>等新版本写出启动确认，再确认它没有马上退出。</summary>
    private static bool WaitForStartup(string staging, Process process, TimeSpan timeout)
    {
        string marker = Path.Combine(staging, "started.txt");
        DateTime deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(marker))
                return Alive(process, StartupProbe);

            if (process.HasExited)
                return false;

            Thread.Sleep(200);
        }

        return false;
    }

    private static void TryWriteMarker(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 写不出来就是「没启动成功」，更新器会回滚，这正是想要的结果。
        }
    }

    private static bool Alive(Process process, TimeSpan probe)
    {
        try
        {
            if (process.WaitForExit((int)probe.TotalMilliseconds))
                return false;

            return !process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 删不掉不影响更新结果。
        }
    }

    private static void Log(string path, string message)
    {
        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (directory is not null)
                Directory.CreateDirectory(directory);

            File.AppendAllText(
                path,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}"),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 日志写不进去也不能影响更新本身。
        }
    }
}

/// <summary>把「下载好的新版本」交给更新器。目录不可写时明确说不能装，不硬来。</summary>
public sealed class WindowsUpdateInstaller : IUpdateInstaller
{
    private readonly string _installDirectory;

    public WindowsUpdateInstaller(string? installDirectory = null)
    {
        _installDirectory = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(installDirectory ?? AppContext.BaseDirectory));
    }

    public string InstallDirectory => _installDirectory;

    public bool CanInstall =>
        File.Exists(Path.Combine(_installDirectory, UpdatePackage.ExecutableName))
        && File.Exists(Path.Combine(_installDirectory, UpdatePackage.CoreAssemblyName));

    public bool CanWriteInstallDirectory
    {
        get
        {
            if (!CanInstall)
                return false;

            try
            {
                string probe = Path.Combine(_installDirectory, $".write-probe-{Guid.NewGuid():N}");
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// 写计划、拉起更新器，并确认它真的活着再返回——调用方紧接着就会退出，
    /// 这一步失败就没人替换文件了，程序会凭空消失。
    /// </summary>
    public void Launch(PreparedUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        string staging = Path.GetDirectoryName(update.PackageDirectory)
            ?? throw new InvalidOperationException("暂存目录不对。");

        string planPath = Path.Combine(staging, "update-plan.json");
        string logPath = Path.Combine(staging, "update.log");

        new UpdatePackage.Plan(Environment.ProcessId, _installDirectory, update.PackageDirectory, logPath)
            .Write(planPath);

        using Process updater = Process.Start(new ProcessStartInfo(update.ExecutablePath)
        {
            UseShellExecute = false,
            WorkingDirectory = update.PackageDirectory,
            Arguments = $"--apply-update \"{planPath}\"",
        }) ?? throw new InvalidOperationException("更新器没能启动。");

        // 等它过完「读计划」这一步：连计划都读不出来的话，主程序不能退出。
        Thread.Sleep(1500);

        if (updater.HasExited)
            throw new InvalidOperationException($"更新器启动后立刻退出了（退出码 {updater.ExitCode}）。");
    }
}
