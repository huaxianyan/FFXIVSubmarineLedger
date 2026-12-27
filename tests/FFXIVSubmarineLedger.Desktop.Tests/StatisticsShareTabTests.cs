using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// 角色 1 对 4 艘艇，并排两张卡高度对不齐，所以三个占比维度收进一张卡用页签切换：
/// 默认显示角色，任意时刻只有一页亮着，切换页签不改动底层数据。
/// </summary>
public sealed class StatisticsShareTabTests
{
    private static async Task<StatisticsPageViewModel> LoadedAsync()
    {
        StatisticsPageViewModel viewModel = new(
            Sample.RecordRepository,
            Sample.SubmarineRepository,
            Sample.Characters,
            () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));
        await viewModel.LoadAsync();
        return viewModel;
    }

    [Fact]
    public async Task SwitchingShareTabs_LeavesExactlyOneTabActive()
    {
        StatisticsPageViewModel viewModel = await LoadedAsync();

        Assert.True(viewModel.IsCharacterShareTab);
        Assert.False(viewModel.IsSubmarineShareTab);
        Assert.False(viewModel.IsItemShareTab);

        viewModel.ShowSubmarineShareCommand.Execute(null);
        Assert.False(viewModel.IsCharacterShareTab);
        Assert.True(viewModel.IsSubmarineShareTab);
        Assert.False(viewModel.IsItemShareTab);

        viewModel.ShowItemShareCommand.Execute(null);
        Assert.False(viewModel.IsCharacterShareTab);
        Assert.False(viewModel.IsSubmarineShareTab);
        Assert.True(viewModel.IsItemShareTab);

        viewModel.ShowCharacterShareCommand.Execute(null);
        Assert.True(viewModel.IsCharacterShareTab);
        Assert.False(viewModel.IsSubmarineShareTab);
        Assert.False(viewModel.IsItemShareTab);

        Assert.NotEmpty(viewModel.Characters);
        Assert.NotEmpty(viewModel.SubmarineShares);
        Assert.NotEmpty(viewModel.Items);
    }

    [Fact]
    public async Task TrendGranularityButtons_ShowWhichOneIsActive()
    {
        StatisticsPageViewModel viewModel = await LoadedAsync();

        Assert.True(viewModel.IsDaily);
        Assert.False(viewModel.IsMonthly);

        viewModel.ShowMonthlyCommand.Execute(null);
        Assert.False(viewModel.IsDaily);
        Assert.True(viewModel.IsMonthly);

        viewModel.ShowDailyCommand.Execute(null);
        Assert.True(viewModel.IsDaily);
        Assert.False(viewModel.IsMonthly);
    }

    [Fact]
    public async Task ModeButtons_ToggleExpectedAndActual()
    {
        StatisticsPageViewModel viewModel = await LoadedAsync();

        Assert.True(viewModel.IsExpectedMode);
        Assert.False(viewModel.IsActualMode);

        viewModel.ShowActualCommand.Execute(null);
        Assert.False(viewModel.IsExpectedMode);
        Assert.True(viewModel.IsActualMode);

        viewModel.ShowExpectedCommand.Execute(null);
        Assert.True(viewModel.IsExpectedMode);
        Assert.False(viewModel.IsActualMode);
    }
}
