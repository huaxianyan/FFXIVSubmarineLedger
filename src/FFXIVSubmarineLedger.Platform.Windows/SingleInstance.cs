using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FFXIVSubmarineLedger.Platform.Windows;

/// <summary>
/// Single instance. Two double-clicks mean two processes on the same database:
/// at best wasted waiting, at worst mutual lock timeouts ("process runs, no window").
/// The second instance brings the existing window forward and exits.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\FFXIVSubmarineLedger.SingleInstance";

    private Mutex? _mutex;

    /// <summary>true if the mutex was acquired; false if another instance is running.</summary>
    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool created);

        if (created)
            return true;

        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    /// <summary>
    /// Bring the existing instance's window forward. false means the window is gone or
    /// the other instance is stuck — never exit silently in that case, the user would
    /// think the double-click did nothing.
    /// </summary>
    public static bool ActivateExistingWindow(string title)
    {
        nint handle = FindWindowW(null, title);
        if (handle == nint.Zero)
            return false;

        ShowWindow(handle, SwRestore);
        SetForegroundWindow(handle);
        return true;
    }

    /// <summary>
    /// IDs of all processes with that name, for the "end these in Task Manager" hint.
    /// Excludes self: the hint is about the *other* stuck instance.
    /// </summary>
    public static IReadOnlyList<int> OtherProcessIds(string processName)
    {
        int self = Environment.ProcessId;

        return [.. Process.GetProcessesByName(processName).Select(x => x.Id).Where(x => x != self).Order()];
    }

    /// <summary>Debug helper: how many processes currently use that name.</summary>
    public static int CountProcesses(string processName) =>
        Process.GetProcessesByName(processName).Length;

    public void Dispose()
    {
        if (_mutex is null)
            return;

        _mutex.ReleaseMutex();
        _mutex.Dispose();
        _mutex = null;
    }

    private const int SwRestore = 9;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowW(string? className, string windowName);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint handle, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint handle);
}
