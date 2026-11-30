using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// 清空已有艇的名字等于删艇：本次保存会删东西时，第一遍点「保存」只确认，
/// 第二遍才真写库。和删除角色是同一个思路——不可恢复的操作不能一步完成。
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
