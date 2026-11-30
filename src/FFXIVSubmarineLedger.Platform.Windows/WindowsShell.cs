using System.Diagnostics;

namespace FFXIVSubmarineLedger.Platform.Windows;

/// <summary>Actions handed to the OS shell (open folder, open URL).</summary>
public static class WindowsShell
{
    /// <summary>Open a folder in Explorer, creating it first when missing.</summary>
    public static void OpenFolder(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);

        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    /// <summary>Open a URL in the default browser (release page and friends).</summary>
    public static void OpenUrl(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
