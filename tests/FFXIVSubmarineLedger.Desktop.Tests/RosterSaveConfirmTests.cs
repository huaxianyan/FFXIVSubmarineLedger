using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Clearing an existing submarine's name means deleting it: when a save would remove something,
/// the first "save" click only confirms and the second writes. Same idea as character deletion —
/// irreversible actions never complete in one click.
/// </summary>
public sealed class RosterSaveConfirmTests
{
    [Fact]
    public async Task SaveThatDeletesSubmarinesRequiresConfirmation()
    {
        CharacterManagerViewModel viewModel = new(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await viewModel.LoadAsync();

        CharacterRowViewModel row = viewModel.Rows.Single();
        row.StartEditCommand.Execute(null);
        row.Slots.First().EditName = string.Empty;

        await viewModel.SaveAsync(row);

        Assert.True(row.IsPendingSaveConfirm);
        Assert.Equal("确认保存", row.SaveLabel);
        Assert.Contains("无法恢复", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecondClickCommitsTheSave()
    {
        CharacterManagerViewModel viewModel = new(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await viewModel.LoadAsync();

        CharacterRowViewModel row = viewModel.Rows.Single();
        row.StartEditCommand.Execute(null);
        row.Slots.First().EditName = string.Empty;
        await viewModel.SaveAsync(row);
        await viewModel.SaveAsync(row);

        Assert.False(row.IsPendingSaveConfirm);
        Assert.Contains("已保存", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveWithoutDeletionsDoesNotAsk()
    {
        CharacterManagerViewModel viewModel = new(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await viewModel.LoadAsync();

        CharacterRowViewModel row = viewModel.Rows.Single();
        row.StartEditCommand.Execute(null);
        row.EditName = "Renamed";

        await viewModel.SaveAsync(row);

        Assert.False(row.IsPendingSaveConfirm);
        Assert.Contains("已保存", viewModel.StatusMessage, StringComparison.Ordinal);
    }
}
