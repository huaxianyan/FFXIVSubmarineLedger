using System.Globalization;
using FFXIVSubmarineLedger.Application.Records;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// One per-item share row on the statistics page. Formatting lives here; the UI binds strings only —
/// a broken StringFormat in XAML does not fail the build, it silently does nothing at runtime.
/// </summary>
public sealed class ItemShareRowViewModel(LootStatisticsItem item, string displayName)
{
    public string ItemName { get; } = displayName;

    public double SharePercent { get; } = item.SharePercent;

    public string QuantityLabel { get; } = string.Create(CultureInfo.InvariantCulture, $"{item.Quantity:N0}");

    /// <summary>Primary: rounded magnitude with a unit, readable at a glance.</summary>
    public string ValueLabel { get; } = GilFormat.Compact(item.TotalValue);

    /// <summary>Secondary: exact value for checking ("995,392 Gil").</summary>
    public string DetailValueLabel { get; } = GilFormat.Full(item.TotalValue);

    public bool HasDetailValue => GilFormat.HasDetail(item.TotalValue);
}
