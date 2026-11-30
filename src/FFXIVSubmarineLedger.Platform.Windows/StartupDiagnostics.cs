using System.Runtime.InteropServices;

namespace FFXIVSubmarineLedger.Platform.Windows;

/// <summary>
/// Startup self-checks and logging. When double-click shows no window, "process is
/// running" is the only clue the user has — every startup step must leave a trace,
/// and failures must surface in a dialog instead of dying silently.
/// </summary>
public static class StartupDiagnostics
{
    /// <summary>Startup log lives next to the database so both can be bundled for a bug report.</summary>
    public static string LogPath => Path.Combine(WindowsPaths.DefaultDataDirectory(), "logs", "startup.log");

    public static void Record(string message)
    {
        string line = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");

        // Two instances log concurrently (the second instance leaves traces too), so share
        // the file and retry: the line lost to a file lock is usually the one from the crash.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                string path = LogPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);

                using var stream = new FileStream(
                    path,
                    FileMode.Append,
                    FileAccess.Write,
                    FileShare.ReadWrite | FileShare.Delete);

                using var writer = new StreamWriter(stream);
                writer.Write(line);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(50);
            }
        }
    }

    public static void RecordException(string stage, Exception exception) =>
        Record($"{stage} failed: {exception}");

    /// <summary>Native message box; Win32 only, Avalonia may not be up yet at this point.</summary>
    public static void ShowError(string title, string message)
    {
        int result = MessageBoxW(nint.Zero, message, title, MbIconError | MbSetForeground);
        Record($"消息框返回 {result}");
    }

    private const uint MbIconError = 0x00000010;
    private const uint MbSetForeground = 0x00010000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint type);
}
