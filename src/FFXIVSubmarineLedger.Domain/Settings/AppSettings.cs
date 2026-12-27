namespace FFXIVSubmarineLedger.Domain.Settings;

/// <summary>App-level settings, stored as one JSON row in the settings table.</summary>
public sealed class AppSettings
{
    /// <summary>
    /// UI and item-name display language, as a tag (<c>zh-Hans</c>, <c>ja</c>).
    /// Does not affect collection: the log language is whatever the parser sees.
    /// </summary>
    public string UiLanguage { get; set; } = ItemDisplayLanguage.Fallback;

    /// <summary>Colour palette: the default original white grey blue scheme or the warm paper ledger.</summary>
    public UiTheme UiTheme { get; set; } = UiTheme.Classic;

    /// <summary>Check for updates on startup. Off means manual checks only.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>How update checks reach the network.</summary>
    public ProxyMode ProxyMode { get; set; } = ProxyMode.System;

    /// <summary>Protocol/host/port for <see cref="ProxyMode.Custom" />, stored separately so the UI fields stay separate.</summary>
    public ProxyProtocol ProxyProtocol { get; set; } = ProxyProtocol.Http;

    /// <summary>Proxy host, e.g. <c>127.0.0.1</c>. No scheme, no port.</summary>
    public string ProxyHost { get; set; } = string.Empty;

    /// <summary>Proxy port, e.g. <c>7890</c>.</summary>
    public int ProxyPort { get; set; }

    /// <summary>Cells smaller than this many pixels skip quantity OCR; the user types it in.</summary>
    public int MinCellSizeForQuantityOcr { get; set; } = 40;

    /// <summary>
    /// Debug mode: dump raw chat log lines to a txt file so users of other-language
    /// clients can send samples back to add parsing rules for their language.
    /// </summary>
    public bool DumpChatLog { get; set; }
}
