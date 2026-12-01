using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using FFXIVSubmarineLedger.Application.Updates;

namespace FFXIVSubmarineLedger.Platform.Windows.Updates;

/// <summary>
/// Directory-level self replacement. Windows refuses to overwrite a running EXE, so the
/// main program extracts the new version, writes a plan, and relaunches itself as the
/// updater; file operations happen only after the main program has exited.
///
/// Unlike the single-file variant, the whole install directory is replaced, so the old
/// directory is backed up first to allow in-place rollback on failure.
/// </summary>
public static class WindowsDirectoryUpdate
{
    private const string ApplySwitch = "--apply-update";
    private const string CleanupSwitch = "--cleanup-update";
    private const string BackupSuffix = ".update-backup";

    // Longer than 2 minutes does not look like "still closing".
    private static readonly TimeSpan ParentExitTimeout = TimeSpan.FromSeconds(120);

    // The new version must stay alive this long before the update counts as successful.
    private static readonly TimeSpan StartupProbe = TimeSpan.FromSeconds(5);

    // Even a cold start on a slow machine must reach Main within this window.
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);

    private const uint MessageBoxIconError = 0x00000010;

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    /// <summary>
    /// <remarks>Called at the top of <c>Program.Main</c>; true means this process took over.</remarks>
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
            // return false, not true: this process IS the updated version and must open the UI
            // after cleanup. Returning true here once meant "update finished, app closed itself".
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

                // The new version cleans the staging directory itself, after our handles are released.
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

                // A live process proves nothing: a failed .NET host can sit on an error dialog with
                // no window. The new version writes a confirmation file on entry; only that counts.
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
    /// The old backup bug left .update-backup trees nested INSIDE the install directory.
    /// Updates work (backup skips it), but clean up the junk best-effort: failing to delete
    /// it does not affect operation.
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

    // Full paths can fill the screen; head+tail is enough to locate the problem.
    private static string Shorten(string text, int keep = 200)
    {
        if (text.Length <= keep * 2)
            return text;

        return text[..keep] + $" ……（共 {text.Length} 字符）…… " + text[^keep..];
    }

    /// <summary>
    /// The updater runs after the main program exits; on failure the user sees nothing, and
    /// silence reads as "clicked install and the app vanished". Relaunch the old version and
    /// show a native dialog so the user always learns what happened and where the log is.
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

        // Automated tests run this failure path; a modal dialog would hang the process.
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
    /// Staging directory = parent of the extracted package, the level holding update-plan.json
    /// and started.txt. One level up only: any further is the whole updates directory and
    /// cleanup would take out other versions' staging too.
    /// </summary>
    public static string StagingDirectoryFor(string packageDirectory) =>
        Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(packageDirectory)))
        ?? throw new InvalidOperationException($"解压目录没有父目录：{packageDirectory}");

    /// <summary>
    /// Backup sits NEXT TO the install directory. The install path comes from
    /// <c>AppContext.BaseDirectory</c> with a trailing separator; concatenating the suffix
    /// directly yields a nested "install.update-backup" inside itself, deadlocking the backup.
    /// </summary>
    public static string BackupPathFor(string installDirectory) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory)) + BackupSuffix;

    /// <summary>Copy the backup back over the install. If rollback itself fails, logging is all that is left.</summary>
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
    /// Post-update staging cleanup. Only writing the startup marker is synchronous — the updater
    /// judges success solely by it, so it must happen before any UI init (and never runs if the
    /// .NET host fails to start). Waiting for the updater and deleting the staging directory go
    /// to a background thread: the updater needs us alive for a few seconds, and blocking the
    /// main thread here would show the user "app closed, no window for ages".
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

                // The freshly started process may still hold files; give up and let the next update recreate the directory.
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
                // Background cleanup failure must not take down the started app; staging is recreated next update.
                Debug.WriteLine($"Staging cleanup failed: {exception}");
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
            // Process gone: exactly the state we wait for.
        }
        catch (TimeoutException) when (IsReusedPid(pid, expectedName))
        {
            // Name mismatch at timeout: the parent exited long ago and the OS reused the PID.
            // Treat as exited and continue rather than rolling back.
        }
    }

    /// <summary>Whether the PID now belongs to a different process name (reused by the OS).</summary>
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
            // It exited during the wait; same as "parent has exited".
            return true;
        }
    }

    /// <summary>Wait for the startup marker, then confirm the new version did not die immediately.</summary>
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
            // No marker reads as "did not start"; the updater rolls back. Exactly the desired outcome.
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
            // Failure to delete does not affect the update outcome.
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
            // Logging must never break the update itself.
        }
    }
}

/// <summary>Hand the downloaded update to the updater. Refuses plainly when the directory is not writable.</summary>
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
    /// Write the plan, start the updater, and confirm it is actually alive before returning —
    /// the caller exits immediately after, so a failure here means nobody replaces the files
    /// and the app has vanished.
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

        // Give it time to get past reading the plan: if it cannot even read the plan, the main program must not exit.
        Thread.Sleep(1500);

        if (updater.HasExited)
            throw new InvalidOperationException($"更新器启动后立刻退出了（退出码 {updater.ExitCode}）。");
    }
}
