using System.Text;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Debug: append raw chat lines read from the game to a txt file.
///
/// The point is collecting samples from other-language clients to add parsing rules for them.
/// The reader returns the whole accumulated history per call, so dedup counts occurrences of
/// identical lines: only the delta over previous rounds is written, never the full buffer again.
/// </summary>
public sealed class ChatLogDump(string dataDirectory)
{
    private readonly object _gate = new();

    /// <summary>Times each raw line has been written. The buffer is a ring (old lines get pushed out); counts only grow.</summary>
    private readonly Dictionary<string, int> _written = new(StringComparer.Ordinal);

    private string? _path;
    private int _total;

    /// <summary>Controlled from the settings page; when off, <see cref="Write"/> returns without touching disk.</summary>
    public bool Enabled { get; set; }

    public string Folder { get; } = Path.Combine(dataDirectory, "chatlog");

    public string? CurrentPath
    {
        get
        {
            lock (_gate)
            {
                return _path;
            }
        }
    }

    public int TotalLines
    {
        get
        {
            lock (_gate)
            {
                return _total;
            }
        }
    }

    /// <summary>Number of lines actually written this round.</summary>
    public int Write(IReadOnlyList<string> lines)
    {
        if (!Enabled || lines.Count == 0)
        {
            return 0;
        }

        lock (_gate)
        {
            var fresh = new List<string>();
            var counted = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                counted.TryGetValue(line, out int seen);
                counted[line] = seen + 1;

                _written.TryGetValue(line, out int already);
                if (seen + 1 > already)
                {
                    fresh.Add(line);
                }
            }

            foreach ((string line, int count) in counted)
            {
                _written.TryGetValue(line, out int already);
                if (count > already)
                {
                    _written[line] = count;
                }
            }

            if (fresh.Count == 0)
            {
                return 0;
            }

            try
            {
                _path ??= CreateFile();
                string stamp = DateTime.Now.ToString("HH:mm:ss");
                File.AppendAllLines(
                    _path,
                    fresh.Select(line => $"[{stamp}] {line}"),
                    new UTF8Encoding(false));
                _total += fresh.Count;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A full disk or bad permissions must not interrupt bookkeeping; switch off so the settings page shows the state.
                Enabled = false;
                return 0;
            }

            return fresh.Count;
        }
    }

    private string CreateFile()
    {
        Directory.CreateDirectory(Folder);

        string path = Path.Combine(Folder, $"chatlog-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        File.WriteAllLines(
            path,
            [
                "# FFXIV Submarine Ledger — 聊天记录样本",
                $"# 开始记录：{DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                "# 下面是程序从游戏聊天框读到的原文，用来适配其它语言的客户端。",
                "# 每行的格式是 [记录时刻] 原文；记录时刻是程序读到的时刻，不是游戏内时间。",
                string.Empty,
            ],
            new UTF8Encoding(false));

        return path;
    }
}
