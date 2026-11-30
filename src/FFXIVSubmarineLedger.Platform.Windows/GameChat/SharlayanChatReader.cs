using System.Diagnostics;
using System.Globalization;
using Sharlayan;
using Sharlayan.Core;
using Sharlayan.Models;
using Sharlayan.Models.ReadResults;

namespace FFXIVSubmarineLedger.Platform.Windows.GameChat;

/// <summary>
/// Reads the game client's chat log directly, skipping screenshots and OCR.
/// Uses Sharlayan (MIT) out-of-process memory reading, no injection. Lines come out of
/// the chat buffer in chronological order as the game itself rendered them, so OCR
/// misreads are impossible.
///
/// Privilege level must match the game's: FFXIV's anti-tamper blocks cross-integrity-level
/// PROCESS_VM_READ. A normal-privilege game is readable by a normal-privilege process
/// (verified); only an elevated game requires elevation here too.
/// </summary>
public sealed class SharlayanChatReader : IDisposable
{
    private const string ProcessName = "ffxiv_dx11";

    // First attach needs a while until read pointers are ready; retry a few rounds.
    private const int ReadAttempts = 8;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);

    private readonly object _gate = new();
    private MemoryHandler? _handler;

    public bool IsAttached
    {
        get
        {
            lock (_gate)
                return _handler is not null;
        }
    }

    /// <summary>Attach to the running game process; false comes with a user-readable reason.</summary>
    public bool TryAttach(out string message)
    {
        lock (_gate)
        {
            if (_handler is not null)
            {
                message = "已连接。";
                return true;
            }

            Process? game = Process.GetProcessesByName(ProcessName).FirstOrDefault();
            if (game is null)
            {
                message = "没找到正在运行的 FFXIV 客户端（窗口模式或全屏都行，但游戏要在运行）。";
                return false;
            }

            try
            {
                SharlayanConfiguration configuration = new()
                {
                    ProcessModel = new ProcessModel { Process = game },

                    // First read must include the backlog, otherwise reading after a completed
                    // voyage returns nothing.
                    ChatLogFirstRunReadsBacklog = true,
                };

                _handler = SharlayanMemoryManager.Instance.AddHandler(configuration);

                // Do NOT pre-call GetChatLog() here: with backlog-on-first-read enabled,
                // an extra read would consume the existing lines. The first ReadNewLines
                // call picks them up.
                message = "已连接游戏聊天框。";
                return true;
            }
            catch (Exception exception)
            {
                _handler = null;
                message = $"连不上游戏聊天框：{exception.Message}。"
                    + "游戏以管理员身份运行时，本程序也要以管理员身份运行才能读。";
                return false;
            }
        }
    }

    /// <summary>
    /// Read chat lines newer than the last call; the first call includes the backlog.
    /// Right after attach the read pointers may not be ready — an empty result does not
    /// mean there is nothing there, hence the retries (first history takes ~500ms, verified).
    /// </summary>
    public IReadOnlyList<string> ReadNewLines() => ReadNewLines(CancellationToken.None);

    /// <summary>
    /// Cancellable read. The watch loop needs it: "stop watching" must take effect within
    /// half a second instead of sleeping out 8 x 500ms.
    /// </summary>
    public IReadOnlyList<string> ReadNewLines(CancellationToken ct)
    {
        for (int attempt = 0; attempt < ReadAttempts; attempt++)
        {
            if (ct.IsCancellationRequested)
                return [];

            IReadOnlyList<string> lines = ReadOnce();
            if (lines.Count > 0)
                return lines;

            if (attempt < ReadAttempts - 1)
                Thread.Sleep(RetryDelay);
        }

        return [];
    }

    private IReadOnlyList<string> ReadOnce()
    {
        lock (_gate)
        {
            if (_handler is null)
                return [];

            ChatLogResult result = _handler.Reader.GetChatLog();
            var lines = new List<string>();

            foreach (ChatLogItem item in result.ChatLogItems)
            {
                // Line is "(player name )message", matching the in-game log format. Prepend the
                // timestamp the same way screenshots show it so the parser needs one code path.
                string text = item.TimeStamp == default
                    ? item.Line
                    : $"[{item.TimeStamp.ToString("HH:mm", CultureInfo.InvariantCulture)}] {item.Line}";

                if (!string.IsNullOrWhiteSpace(text))
                    lines.Add(text.Trim());
            }

            return lines;
        }
    }

    /// <summary>
    /// Remove the handler from Sharlayan's global singleton on exit. Skipping that leaks
    /// a background reader thread per attach/detach cycle, scanning memory of a dead game.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_handler is not null)
            {
                try
                {
                    _ = SharlayanMemoryManager.Instance.RemoveHandler(
                        _handler.Configuration.ProcessModel.ProcessID);
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    // Removal can fail when the game exits first; the process is closing anyway.
                }
            }

            _handler = null;
        }
    }
}
