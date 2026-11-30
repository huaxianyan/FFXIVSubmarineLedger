using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Character deletion is a two-step confirmation: the first click only swaps the button to
/// "confirm delete", the second actually deletes. Deletion is one of the few irreversible actions;
/// a single accidental click must not take a character and its whole ledger.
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
