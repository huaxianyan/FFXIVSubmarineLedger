namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>Pages behind the main window's left navigation.</summary>
public enum NavigationPage
{
    /// <summary>Voyage bookkeeping: the screenshot recognition entry.</summary>
    Records,

    /// <summary>Statistics: day/month/year trends.</summary>
    Statistics,

    /// <summary>Ledger: line-by-line records.</summary>
    Ledger,

    /// <summary>Character management: who loot belongs to.</summary>
    Characters,

    /// <summary>Settings.</summary>
    Settings,
}
