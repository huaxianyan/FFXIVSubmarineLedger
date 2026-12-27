using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Desktop.Controls;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Renders real views to PNG files for manual layout review.
/// Headless rendering opens no window and steals no focus, never interrupting whatever the user is doing.
///
/// Active only when <c>PROBE_OUT</c> is set: ordinary test runs write no files.
/// </summary>
public sealed class RenderProbe
{
    [AvaloniaFact]
    public async Task RenderPages()
    {
        string? output = Environment.GetEnvironmentVariable("PROBE_OUT");
        if (string.IsNullOrWhiteSpace(output))
            return;

        string stem = Path.GetFileNameWithoutExtension(output);
        string directory = Path.GetDirectoryName(output)!;

        LedgerPageViewModel ledger = new(
            Sample.RecordRepository, Sample.SubmarineRepository, Sample.Characters, () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));
        await ledger.LoadAsync();
        Render(new Views.LedgerPageView { DataContext = ledger }, 1200, 700,
            Path.Combine(directory, $"{stem}-ledger.png"));

        StatisticsPageViewModel statistics = new(
            Sample.RecordRepository, Sample.SubmarineRepository, Sample.Characters, () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));
        await statistics.LoadAsync();
        Render(new Views.StatisticsPageView { DataContext = statistics }, 1200, 1400,
            Path.Combine(directory, $"{stem}-statistics.png"));

        // The two average modes differ only when the range has a complete month with its own loot.
        var span = new MonthSpanRecords();
        var expected = new StatisticsPageViewModel(
            span, Sample.SubmarineRepository, Sample.Characters, () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));
        await expected.LoadAsync();
        Render(new Views.StatisticsPageView { DataContext = expected }, 1200, 760,
            Path.Combine(directory, $"{stem}-statistics-expected.png"));

        var actual = new StatisticsPageViewModel(
            span, Sample.SubmarineRepository, Sample.Characters, () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));
        await actual.LoadAsync();
        actual.IsExpectedMode = false;
        Render(new Views.StatisticsPageView { DataContext = actual }, 1200, 760,
            Path.Combine(directory, $"{stem}-statistics-actual.png"));

        // Full window title bar: at 960 minimum width, do the character/submarine/date buttons fit?
        var shell = new MainWindowViewModel(ApplicationComposition.Create(), () => null);
        shell.ShowStatisticsCommand.Execute(null);
        shell.IsLoading = false;
        var main = new Views.MainWindow { DataContext = shell, Width = 1040, Height = 640 };
        main.Show();
        Dispatcher.UIThread.RunJobs();
        var shellFrame = main.CaptureRenderedFrame();
        Assert.NotNull(shellFrame);
        using (var stream = File.Create(Path.Combine(directory, $"{stem}-shell-1040.png")))
            shellFrame.Save(stream, new PngBitmapEncoderOptions());
        // Highlight state: with a date selected, the calendar icon takes the active style.
        shell.Statistics.Filter.RangeStart = new DateTime(2026, 11, 1);
        shell.Statistics.Filter.RangeEnd = new DateTime(2026, 11, 29);
        Dispatcher.UIThread.RunJobs();
        var activeFrame = main.CaptureRenderedFrame();
        Assert.NotNull(activeFrame);
        using (var stream = File.Create(Path.Combine(directory, $"{stem}-shell-range.png")))
            activeFrame.Save(stream, new PngBitmapEncoderOptions());

        main.Close();

        // Trend hover: pointing at a point must read out that day's exact value.
        TrendChart chart = new()
        {
            Series = new TrendSeries(TrendGranularity.Day, [
                new TrendPoint(new DateOnly(2026, 11, 1), 120_000),
                new TrendPoint(new DateOnly(2026, 11, 2), 0),
                new TrendPoint(new DateOnly(2026, 11, 3), 480_000),
                new TrendPoint(new DateOnly(2026, 11, 4), 1_730_883),
                new TrendPoint(new DateOnly(2026, 11, 5), 950_000),
                new TrendPoint(new DateOnly(2026, 11, 6), 0),
                new TrendPoint(new DateOnly(2026, 11, 7), 640_000),
            ]),
        };
        chart.Measure(new Size(700, 170));
        chart.Arrange(new Rect(0, 0, 700, 170));
        chart.HoverAt(430);
        Render(chart, 700, 170, Path.Combine(directory, $"{stem}-trend-hover.png"));

        // Settings proxy form: protocol, host and port must be separate fields.
        SettingsPageViewModel settings = SettingsForm.Build();
        settings.SelectedProxy = settings.ProxyOptions.First(x => x.Mode == Domain.Settings.ProxyMode.Custom);
        Render(new Views.SettingsPageView { DataContext = settings }, 1100, 950,
            Path.Combine(directory, $"{stem}-settings.png"));

        // Character page: submarine names in a row; editing changes and saves character and submarines together.
        // One submarine is switched off so the dimmed state shows up next to the counting ones.
        var rosterSubmarines = new FourSubmarines(Sample.Character.Id);
        await rosterSubmarines.SetCountedAsync(rosterSubmarines.All[1].Id, counted: false);

        CharacterManagerViewModel roster = new(
            Sample.Characters, Sample.Roster, rosterSubmarines, Sample.RecordRepository, () => null);
        await roster.LoadAsync();

        Render(new Views.CharacterManagerView { DataContext = roster }, 1100, 700,
            Path.Combine(directory, $"{stem}-characters.png"));

        roster.Rows.FirstOrDefault()?.BeginEdit();
        Render(new Views.CharacterManagerView { DataContext = roster }, 1100, 700,
            Path.Combine(directory, $"{stem}-characters-edit.png"));

        // Status feedback floats over the page instead of shifting it.
        roster.StatusMessage = "已保存";
        Render(new Views.CharacterManagerView { DataContext = roster }, 1100, 700,
            Path.Combine(directory, $"{stem}-characters-status.png"));

        // Bookkeeping confirm rows: attribution dropdowns and name hints must fit without being squeezed out.
        ItemCatalog catalog = ItemCatalog.Load();
        CharacterManagerViewModel characters = new(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await characters.LoadAsync();

        RecordsPageViewModel records = new(
            () => null,
            characters,
            Sample.Characters,
            Sample.RecordRepository,
            Sample.SubmarineRepository,
            new Lazy<ItemCatalog>(() => catalog),
            new NoIconSource(),
            new ChatLogDump(Path.GetTempPath()));

        List<SubmarineChoice> choices = [new(string.Empty), new("Blackberry"), new("Blueberry")];
        records.LootRows.Add(LootRow(1, catalog, "沈没船の高級耳飾り", 5, "Blackberry", choices, string.Empty));
        records.LootRows.Add(LootRow(2, catalog, "ダイヤモンド", 27, "Blackberry", choices,
            "艇名读成「Blackberrvy」，已按「Blackberry」记。"));
        records.LootRows.Add(LootRow(3, catalog, "ルビー", 26, "Blackberry", choices,
            "艇名读成「Blug5erry」，可能是「Blueberry」，请选一下。"));

        Render(new Views.RecordsPageView { DataContext = records }, 1200, 900,
            Path.Combine(directory, $"{stem}-records.png"));

        // One row without a character: the save button must read as unavailable, not as a suggestion.
        var savedOwner = records.LootRows[2].SelectedCharacter;
        records.LootRows[2].SelectedCharacter = null;
        Refresh(records);
        Render(new Views.RecordsPageView { DataContext = records }, 1200, 900,
            Path.Combine(directory, $"{stem}-records-pending.png"));
        records.LootRows[2].SelectedCharacter = savedOwner;
        Refresh(records);

        // Everything unchecked: nothing to book, so the ownership banner has no state to report.
        // Rows added here bypass the view model's own subscriptions, so ask it to refresh once.
        foreach (var row in records.LootRows)
            row.IsIncluded = false;
        Refresh(records);
        Render(new Views.RecordsPageView { DataContext = records }, 1200, 900,
            Path.Combine(directory, $"{stem}-records-unchecked.png"));
        foreach (var row in records.LootRows)
            row.IsIncluded = true;
        Refresh(records);

        // No character registered: the ownership banner must read as a hint, not as a value for its label.
        var emptyService = new FFXIVSubmarineLedger.Application.Characters.CharacterService(new NoCharacters());
        CharacterManagerViewModel noCharacters = new(
            emptyService, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await noCharacters.LoadAsync();

        RecordsPageViewModel emptyRecords = new(
            () => null,
            noCharacters,
            emptyService,
            Sample.RecordRepository,
            Sample.SubmarineRepository,
            new Lazy<ItemCatalog>(() => catalog),
            new NoIconSource(),
            new ChatLogDump(Path.GetTempPath()));

        Render(new Views.RecordsPageView { DataContext = emptyRecords }, 1200, 500,
            Path.Combine(directory, $"{stem}-records-empty.png"));

        // An error status with nothing to book: the status line has to stay visible on its own.
        emptyRecords.StatusMessage = Loc.Get("records.clipboardNoImage");
        Refresh(emptyRecords);
        Render(new Views.RecordsPageView { DataContext = emptyRecords }, 1200, 500,
            Path.Combine(directory, $"{stem}-records-status.png"));


        // Manual add: one section per submarine, a few filled lines, HQ toggled on a line that allows it.
        var manual = new ManualAddViewModel(
            Sample.Characters,
            new FourSubmarines(Sample.Character.Id),
            Sample.RecordRepository,
            new Lazy<ItemCatalog>(() => catalog),
            new Services.ItemIconCache(
                () => new HttpClient(),
                Platform.Windows.WindowsPaths.DefaultDataDirectory()));
        await manual.LoadAsync();

        if (manual.Sections.Count >= 2)
        {
            ManualSubmarineSection first = manual.Sections[0];
            first.AddRowCommand.Execute(null);
            first.Rows[0].SelectedItem = manual.Items.First(x => x.Entry.CanBeHq);
            first.Rows[0].Quantity = 3;
            first.Rows[0].IsHighQuality = true;

            first.AddRowCommand.Execute(null);
            first.Rows[1].SelectedItem = manual.Items.Last(x => !x.Entry.CanBeHq);
            first.Rows[1].Quantity = 12;

            ManualSubmarineSection second = manual.Sections[1];
            second.AddRowCommand.Execute(null);
            second.Rows[0].SelectedItem = manual.Items.First(x => x.Entry.CanBeHq);
            second.Rows[0].Quantity = 1;
        }

        Render(new Views.ManualAddView { DataContext = manual }, 760, 660,
            Path.Combine(directory, $"{stem}-manual-add.png"));
    }

    /// <summary>35 days across three months, like a first-month user: only November is complete.</summary>
    private static void Refresh(RecordsPageViewModel records) => records.Relocalize();

    private sealed class NoCharacters : FFXIVSubmarineLedger.Application.Abstractions.ICharacterRepository
    {
        private static readonly List<Domain.Characters.Character> Empty = [];

        public Task<IReadOnlyList<Domain.Characters.Character>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Domain.Characters.Character>>(Empty);

        public Task<Domain.Characters.Character?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Domain.Characters.Character?>(null);

        public Task AddAsync(Domain.Characters.Character character, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(Domain.Characters.Character character, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class MonthSpanRecords : FFXIVSubmarineLedger.Application.Abstractions.ILootRecordRepository
    {
        private static readonly List<Domain.Records.LootRecord> Data = Build();

        private static List<Domain.Records.LootRecord> Build()
        {
            var records = new List<Domain.Records.LootRecord>();

            for (var day = new DateOnly(2026, 10, 28); day <= new DateOnly(2026, 12, 1); day = day.AddDays(1))
            {
                // October and December days earn more than November's, so the two modes differ.
                int unitPrice = day.Month == 11 ? 35713 : 61000;

                records.Add(new Domain.Records.LootRecord
                {
                    CharacterId = Sample.Character.Id,
                    Date = day,
                    Items =
                    [
                        new Domain.Records.LootItem
                        {
                            ItemId = 22500,
                            ItemName = "沈没船の高級首飾り",
                            Quantity = 13,
                            UnitPrice = unitPrice,
                        },
                    ],
                });
            }

            return records;
        }

        public Task<IReadOnlyList<Domain.Records.LootRecord>> ListAsync(
            DateOnly? from = null, DateOnly? to = null, Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Domain.Records.LootRecord>>(Data);

        public Task<Domain.Records.LootRecord?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Domain.Records.LootRecord?>(null);

        public Task AddAsync(Domain.Records.LootRecord record, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task AddRangeAsync(
            IReadOnlyList<Domain.Records.LootRecord> records, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class NoIconSource : Desktop.Services.IItemIconSource
    {
        public Task<Avalonia.Media.Imaging.Bitmap?> GetAsync(uint itemId, CancellationToken ct = default) =>
            Task.FromResult<Avalonia.Media.Imaging.Bitmap?>(null);
    }

    /// <summary>Four submarines for the manual-add probe; the real limit is what one character can own.</summary>
    private sealed class FourSubmarines(Guid characterId) : Application.Abstractions.ISubmarineRepository
    {
        private readonly List<Domain.Characters.Submarine> _all =
        [
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Name = "Blackberry", SortOrder = 0 },
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Name = "Blueberry", SortOrder = 1 },
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Name = "Strawberry", SortOrder = 2 },
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Name = "Mulberry", SortOrder = 3 },
        ];

        public IReadOnlyList<Domain.Characters.Submarine> All => _all;

        public Task SetCountedAsync(Guid id, bool counted, CancellationToken ct = default)
        {
            Domain.Characters.Submarine? found = _all.FirstOrDefault(x => x.Id == id);
            if (found is not null)
                found.IsCounted = counted;

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Domain.Characters.Submarine>> ListAsync(
            Guid? owner = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Domain.Characters.Submarine>>(_all);

        public Task<Domain.Characters.Submarine?> FindByNameAsync(
            Guid owner, string name, CancellationToken ct = default) =>
            Task.FromResult(_all.FirstOrDefault(x => x.Name == name));

        public Task AddAsync(Domain.Characters.Submarine submarine, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task AddRosterAsync(
            Domain.Characters.Character character,
            IReadOnlyList<Domain.Characters.Submarine> submarines,
            CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(Domain.Characters.Submarine submarine, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;

        public Task RenameAsync(
            IReadOnlyList<Domain.Characters.SubmarineRename> renames, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SaveRosterAsync(
            Domain.Characters.Character character,
            bool updateCharacter,
            IReadOnlyList<Guid> deletions,
            IReadOnlyList<Domain.Characters.SubmarineRename> renames,
            IReadOnlyList<Domain.Characters.Submarine> additions,
            CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private static LootRowViewModel LootRow(
        int line,
        ItemCatalog catalog,
        string itemName,
        int quantity,
        string submarine,
        IReadOnlyList<SubmarineChoice> choices,
        string note)
    {
        LootCatalogEntry entry = catalog.Entries.First(x => x.AllNames.Contains(itemName));

        RecognizedLoot loot = new(
            line,
            itemName,
            entry,
            [entry],
            itemName,
            entry.ItemId,
            quantity,
            IsHighQuality: false,
            entry.ShopPriceNq,
            "Tiina Branford",
            submarine,
            $"Tiina Branfordは {itemName}×{quantity}を入手した。");

        var character = new CharacterRef(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Tiina Branford", "Titan");

        return new LootRowViewModel(loot, [character], character, choices, string.Empty, note);
    }

    private static void Render(Control view, int width, int height, string path)
    {
        var window = new Window { Content = view, Width = width, Height = height };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        using (var stream = File.Create(path))
            frame.Save(stream, new PngBitmapEncoderOptions());

        window.Close();
    }
}
