using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// 删除角色是两步确认：第一下只把按钮变成「确认删除」，第二下才真删。
/// 删除是少数不可恢复的操作，误触一下不该把角色连着一整本账送走。
/// </summary>
public sealed class CharacterDeleteTests
{
    [Fact]
    public async Task FirstClickOnlyArmsTheConfirmation()
    {
        CharacterManagerViewModel viewModel = new(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await viewModel.LoadAsync();

        CharacterRowViewModel row = viewModel.Rows.Single();

        await viewModel.DeleteAsync(row);

        Assert.True(row.IsPendingDelete);
        Assert.Equal("确认删除", row.DeleteLabel);
        Assert.Contains("无法恢复", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecondClickDeletesAndClearsThePendingState()
    {
        CharacterManagerViewModel viewModel = new(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await viewModel.LoadAsync();

        CharacterRowViewModel row = viewModel.Rows.Single();
        await viewModel.DeleteAsync(row);
        await viewModel.DeleteAsync(row);

        Assert.Contains("已删除", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.False(row.IsPendingDelete);
    }
}
