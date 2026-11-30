using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>One line on the ledger page.</summary>
public sealed partial class RecordRowViewModel(
    LootRecord model,
    string characterLabel,
    string submarineLabel,
    LedgerPageViewModel owner,
    Func<uint, string, string> resolveItemName) : ObservableObject
{
    internal Guid Id => model.Id;

    public string DateLabel { get; } = model.Date.ToString("yyyy-MM-dd");

    /// <summary>Submarine name. Which submarine earned loot is asked more often than which character.</summary>
    public string SubmarineLabel { get; } = submarineLabel;

    /// <summary>"Name @ World".</summary>
    public string CharacterLabel { get; } = characterLabel;

    /// <summary>Primary: rounded magnitude with a unit.</summary>
    public string TotalLabel { get; } = GilFormat.Compact(model.TotalValue);

    /// <summary>Secondary: exact value ("190,177 Gil").</summary>
    public string DetailTotalLabel { get; } = GilFormat.Full(model.TotalValue);

    public bool HasDetailTotal => GilFormat.HasDetail(model.TotalValue);

    public string DetailLabel { get; } = string.Join(
        "、",
        model.Items.Select(x => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{resolveItemName(x.ItemId, x.ItemName)}{(x.IsHighQuality ? "(HQ)" : string.Empty)}×{x.Quantity}")));

    [RelayCommand]
    private Task Delete() => owner.DeleteAsync(this);
}
