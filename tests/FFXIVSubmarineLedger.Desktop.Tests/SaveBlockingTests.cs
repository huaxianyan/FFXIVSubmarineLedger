using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// 保存前的归属阻断：日志里认出了艇名、却对不上号的行不许入账，
/// 否则这行收益落在「未标明艇」上，按艇分组的统计永远对不回来。
/// </summary>
public sealed class SaveBlockingTests
{
    private static async Task<RecordsPageViewModel> CreateViewModel()
    {
        RecordsPageViewModel viewModel = new(
            () => null,
            new CharacterManagerViewModel(
                Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null),
            Sample.RecordRepository,
            Sample.SubmarineRepository,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()),
            new ChatLogDump(Path.Combine(Path.GetTempPath(), "subledger-tests-" + Guid.NewGuid().ToString("N"))));

        await viewModel.Characters.LoadAsync();
        return viewModel;
    }

    private static RecognizedLoot Recognized(string submarineName) =>
        new(
            1,
            "引き上げられた古銭",
            null,
            [],
            "引き上げられた古銭",
            20,
            10,
            false,
            10,
            "Tiina Branford",
            submarineName,
            "raw line");

    private static LootRowViewModel MakeRow(string submarineName, CharacterRef owner, bool resolved)
    {
        SubmarineChoice[] choices = resolved
            ? [new SubmarineChoice(submarineName)]
            : [new SubmarineChoice("")];

        return new LootRowViewModel(
            Recognized(submarineName),
            [owner],
            owner,
            choices);
    }

    [Fact]
    public async Task UnresolvedSubmarineNameBlocksTheSave()
    {
        RecordsPageViewModel viewModel = await CreateViewModel();
        CharacterRef owner = new(Sample.Character.Id, Sample.Character.Name, Sample.Character.World);

        // 艇名「Nomatch」是这个角色名下没有的，下拉里只有「未标明」可选。
        LootRowViewModel row = MakeRow("Nomatch", owner, resolved: false);
        row.Quantity = 1;
        row.UnitPriceOverride = 10;
        viewModel.LootRows.Add(row);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Contains("没对上号", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolvedSubmarineSavesFine()
    {
        RecordsPageViewModel viewModel = await CreateViewModel();
        CharacterRef owner = new(Sample.Character.Id, Sample.Character.Name, Sample.Character.World);

        // Sample 里的艇（Blackberry）就在这个角色名下，归属应能直接对上。
        LootRowViewModel row = MakeRow("Blackberry", owner, resolved: true);
        row.Quantity = 1;
        row.UnitPriceOverride = 10;
        viewModel.LootRows.Add(row);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Contains("已记入", viewModel.StatusMessage, StringComparison.Ordinal);
    }
}
