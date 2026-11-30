using System.Globalization;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Records;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>One per-character share row on the statistics page. Formatting lives here; the UI binds strings only.</summary>
public sealed class CharacterShareRowViewModel(LootStatisticsCharacter item, string name)
{
    public string CharacterName { get; } = name;

    public double SharePercent { get; } = item.SharePercent;

    public string RecordCountLabel { get; } = Loc.Format("stats.times", item.RecordCount);

    /// <summary>Primary: rounded magnitude with a unit, readable at a glance.</summary>
    public string ValueLabel { get; } = GilFormat.Compact(item.TotalValue);

    /// <summary>Secondary: exact value for checking ("995,392 Gil").</summary>
    public string DetailValueLabel { get; } = GilFormat.Full(item.TotalValue);

    public bool HasDetailValue => GilFormat.HasDetail(item.TotalValue);
}
