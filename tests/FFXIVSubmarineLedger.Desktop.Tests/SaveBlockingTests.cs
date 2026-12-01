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
/// Pre-save attribution blocking: a row whose submarine name was recognized but matches nothing
/// must not book — otherwise the loot lands in "unassigned" and per-submarine statistics never
/// reconcile.
/// </summary>
public sealed class SaveBlockingTests
{
    private sealed class NoIconSource : FFXIVSubmarineLedger.Desktop.Services.IItemIconSource
    {
        public Task<Avalonia.Media.Imaging.Bitmap?> GetAsync(uint itemId, CancellationToken ct = default) =>
            Task.FromResult<Avalonia.Media.Imaging.Bitmap?>(null);
    }

    private static async Task<RecordsPageViewModel> CreateViewModel()
    {
        RecordsPageViewModel viewModel = new(
            () => null,
            new CharacterManagerViewModel(
                Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null),
            Sample.Characters,
            Sample.RecordRepository,
            Sample.SubmarineRepository,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()),
            new NoIconSource(),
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

        // The name matches nothing under this character; only "unassigned" is available.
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

        // The sample submarine belongs to this character; attribution should match directly.
        LootRowViewModel row = MakeRow("Blackberry", owner, resolved: true);
        row.Quantity = 1;
        row.UnitPriceOverride = 10;
        viewModel.LootRows.Add(row);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Contains("已记入", viewModel.StatusMessage, StringComparison.Ordinal);
    }
}
