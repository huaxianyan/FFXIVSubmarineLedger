using FFXIVSubmarineLedger.Domain.Settings;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Records;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>One per-submarine share row. Formatting lives here; the UI binds strings only.</summary>
public sealed class SubmarineShareRowViewModel(LootStatisticsSubmarine item, string name)
{
    public string SubmarineName { get; } = name;

    public double SharePercent { get; } = item.SharePercent;

    public string RecordCountLabel { get; } = Loc.Format("stats.times", item.RecordCount);

    /// <summary>Primary: rounded magnitude with a unit, readable at a glance.</summary>
    public string ValueLabel { get; } = GilFormat.Compact(item.TotalValue);

    /// <summary>Secondary: exact value for checking ("995,392 Gil").</summary>
    public string DetailValueLabel { get; } = GilFormat.Full(item.TotalValue);

    public bool HasDetailValue => GilFormat.HasDetail(item.TotalValue);
}

/// <summary>
/// "Which submarine" option in the confirm UI. The "unassigned" entry follows the language,
/// so this is observable and one instance is shared across rows.
/// </summary>
public sealed partial class SubmarineChoice(string name) : ObservableObject
{
    /// <summary>Submarine name; empty string means unassigned.</summary>
    public string Name { get; } = name;

    /// <summary>Dropdown text. Submarine names are never translated; only the "unassigned" entry follows the language.</summary>
    public string Label => Name.Length > 0 ? Name : Loc.Get("records.subUnmarked");

    public void Relocalize() => OnPropertyChanged(nameof(Label));
}

/// <summary>One display-language option. Names are written in their own language, independent of the UI language.</summary>
/// <param name="Tag">Language tag, e.g. zh-Hans.</param>
/// <param name="Label">The language's own name, e.g. Nihongo.</param>
public sealed record LanguageChoice(string Tag, string Label);

/// <summary>One colour theme option.</summary>
public sealed record ThemeChoice(UiTheme Theme, string Label);

/// <summary>One proxy-mode option.</summary>
public sealed record ProxyOption(ProxyMode Mode, string Label);

/// <summary>Proxy protocol options; text follows the language and is rebuilt on switch.</summary>
public sealed record ProtocolOption(ProxyProtocol Protocol, string Label);

/// <summary>One filter dropdown option.</summary>
/// <param name="Id">Entity id; null means "all".</param>
/// <param name="Label">Dropdown text.</param>
public sealed record FilterOption(Guid? Id, string Label);
