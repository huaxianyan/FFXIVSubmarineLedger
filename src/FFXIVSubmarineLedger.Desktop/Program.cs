using Avalonia;
using Avalonia.Win32;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Platform.Windows;
using FFXIVSubmarineLedger.Platform.Windows.Updates;

namespace FFXIVSubmarineLedger.Desktop;

internal static class Program
{
    /// <summary>
    /// Whether THIS process's main window is up. The watchdog trusts only this flag, never a
    /// window-title search: with two instances running, a title search mistakes the OTHER
    /// instance's window for ours and the watchdog wrongly reports all-clear.
    /// </summary>
    internal static volatile bool MainWindowVisible;

    [STAThread]
    public static void Main(string[] args)
    {
        // The updater goes first: it must finish before any UI, single-instance lock or log init,
        // because at that point the main program has exited and the install directory is being replaced.
        if (WindowsDirectoryUpdate.TryRun(args, out int updateExitCode))
        {
            Environment.ExitCode = updateExitCode;
            return;
        }

        // Dev commands come next; a match never enters the UI loop.
        if (DumpLinesCommand.TryParse(args, out string imagePath, out string outputPath))
        {
            DumpLinesCommand.Run(imagePath, outputPath);
            return;
        }

        if (DumpOcrCommand.TryParse(args, out string ocrImage, out string ocrOutput, out string tessdata))
        {
            DumpOcrCommand.Run(ocrImage, ocrOutput, tessdata);
            return;
        }

        if (DumpChatDiagCommand.TryParse(args, out string diagOutput))
        {
            DumpChatDiagCommand.Run(diagOutput);
            return;
        }

        if (DumpChatCommand.TryParse(args, out string chatOutput))
        {
            DumpChatCommand.Run(chatOutput);
            return;
        }

        // An existing instance gets brought forward instead of a second process on the same database.
        using var instance = new SingleInstance();
        if (!instance.TryAcquire())
        {
            if (WaitForExistingWindow())
                return;

            // Lock held but no window ever appears: the other instance is stuck.
            // This used to start a second instance against the same database, and the watchdog mistook the
            // old instance's window for ours — the design itself was an oversight. Now we say exactly what
            // is stuck instead.
            IReadOnlyList<int> others = SingleInstance.OtherProcessIds("FFXIVSubmarineLedger");
            string processList = others.Count > 0
                ? string.Join("、", others.Select(x => $"PID {x}"))
                : "（没找到别的进程，可能刚退出）";
            StartupDiagnostics.Record($"锁被占但等不到窗口，退出。占用进程：{processList}");
            StartupDiagnostics.ShowError(
                "FFXIV Submarine Ledger",
                $"The app is already running but its window never appeared; it may be stuck.\n\n"
                + $"Processes: {processList}\n\n"
                + $"End those in Task Manager, then reopen. Log: {StartupDiagnostics.LogPath}");
            return;
        }

        StartupDiagnostics.Record($"main process pid={Environment.ProcessId}, args: {string.Join(' ', args)}");

        // Watchdog: if the window never shows, the user gets a message instead of "double-click did nothing".
        StartWindowWatchdog();

        try
        {
            StartupDiagnostics.Record("开始构建 AppBuilder");
            AppBuilder builder = BuildAvaloniaApp();
            StartupDiagnostics.Record($"AppBuilder 已构建（渲染={DescribeRendering()}）");

            builder.StartWithClassicDesktopLifetime(args);
            StartupDiagnostics.Record("UI 循环结束");
        }
        catch (Exception exception)
        {
            StartupDiagnostics.RecordException("界面启动", exception);
            StartupDiagnostics.ShowError(
                "FFXIV Submarine Ledger",
                $"程序出错了，需要重新打开。\n\n{exception.Message}\n\n日志：{StartupDiagnostics.LogPath}");
            throw;
        }
    }

    /// <summary>
    // Wait for the existing instance's window. Slow starts (antivirus scanning) deserve some time:
    // not found once is not a verdict, hence the 8-second wait.
    /// </summary>
    private static bool WaitForExistingWindow()
    {
        for (int waited = 0; waited < 8; waited++)
        {
            if (SingleInstance.ActivateExistingWindow("FFXIV Submarine Ledger"))
            {
                StartupDiagnostics.Record("已有实例在运行，把它的窗口叫到前台");
                return true;
            }

            Thread.Sleep(1000);
        }

        return false;
    }

    /// <summary>
    /// Start the watchdog. A healthy startup shows the window within seconds and the watchdog exits;
    /// past the deadline it explains the hang in a dialog and points at the log.
    /// </summary>
    private static void StartWindowWatchdog()
    {
        var watchdog = new Thread(() =>
        {
            for (int waited = 0; waited < 20; waited++)
            {
                Thread.Sleep(1000);

                if (MainWindowVisible)
                {
                    // Our own window is up; the watchdog stands down.
                    return;
                }
            }

            StartupDiagnostics.Record("watchdog: no main window within 20 seconds");
            StartupDiagnostics.ShowError(
                "FFXIV Submarine Ledger",
                $"程序启动了，但 20 秒内没有出现主窗口。\n\n"
                + $"日志：{StartupDiagnostics.LogPath}\n\n"
                + "可以把这个日志文件发给我，里面记录了启动走到了哪一步。");
        })
        {
            IsBackground = true,
            Name = "startup-watchdog",
        };

        watchdog.Start();
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                // Hardware rendering first, software as fallback. When a GPU driver initialization HANGS
                // (instead of erroring), Avalonia does not fall back by itself — "process running, no window" —
                // hence the switch.
                RenderingMode = UseSoftwareRendering()
                    ? [Win32RenderingMode.Software]
                    : [Win32RenderingMode.AngleEgl, Win32RenderingMode.Software],
            })
            .WithInterFont()
            .LogToTrace();

    /// <summary>
    /// Force software rendering. Hardware is the default; this bypass exists for GPU drivers or font
    /// replacers (MacType and friends) misbehaving: pass <c>--software-render</c> or set
    /// <c>FFXIVSUB_SOFTWARE_RENDER=1</c>.
    /// </summary>
    private static bool UseSoftwareRendering()
    {
        if (Environment.GetEnvironmentVariable("FFXIVSUB_SOFTWARE_RENDER") is "1" or "true")
            return true;

        return Environment.GetCommandLineArgs().Contains("--software-render", StringComparer.OrdinalIgnoreCase);
    }

    private static string DescribeRendering() => UseSoftwareRendering() ? "software" : "hardware";
}
