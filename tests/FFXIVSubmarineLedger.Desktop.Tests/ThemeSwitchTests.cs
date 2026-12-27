using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Backup;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Settings;
using FFXIVSubmarineLedger.Application.Updates;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Settings;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Switching palettes mutates application resources and the Fluent palette; the singleton state
/// must be restored after each test so later layout checks see the default warm paper theme.
/// </summary>
[Collection(LocalizationCollection.Name)]
public sealed class ThemeSwitchTests
{
    [AvaloniaFact]
    public void ClassicPaletteReplacesBrushesAndFluentColorsThenRestoresPaper()
    {
        try
        {
            ThemeManager.Apply(UiTheme.Paper);
            Assert.Equal(UiTheme.Paper, ThemeManager.Current);
            Assert.Equal(Color.Parse("#3C7A5E"), BrushColor("AccentBrush"));
            Assert.Equal(Color.Parse("#F8F5EE"), BrushColor("PaperBrush"));

            ThemeManager.Apply(UiTheme.Classic);
            Assert.Equal(UiTheme.Classic, ThemeManager.Current);
            Assert.Equal(Color.Parse("#0078D4"), BrushColor("AccentBrush"));
            Assert.Equal(Color.Parse("#FFFFFF"), BrushColor("PaperBrush"));
            Assert.Equal(Color.Parse("#FAFAFA"), BrushColor("CardBrush"));
            Assert.Equal(Color.Parse("#DFDFDF"), BrushColor("HairlineBrush"));
            Assert.Equal(Color.Parse("#000000"), BrushColor("InkBrush"));

            ColorPaletteResources palette = FluentPalette();
            Assert.Equal(Color.Parse("#0078D4"), palette.Accent);
            Assert.Equal(Color.Parse("#FFFFFF"), palette.RegionColor);
            Assert.Equal(Color.Parse("#000000"), palette.BaseHigh);

            ThemeManager.Apply(UiTheme.Paper);
            Assert.Equal(Color.Parse("#3C7A5E"), BrushColor("AccentBrush"));
            Assert.Equal(Color.Parse("#F8F5EE"), BrushColor("PaperBrush"));
            Assert.Equal(Color.Parse("#FCFAF4"), BrushColor("CardBrush"));
            Assert.Equal(Color.Parse("#F8F5EE"), palette.RegionColor);
        }
        finally
        {
            ThemeManager.Apply(UiTheme.Paper);
        }
    }

    [AvaloniaFact]
    public void ExistingViewRepaintsWhenThemeChangesAndSelectionIsPersisted()
    {
        try
        {
            ThemeManager.Apply(UiTheme.Paper);
            var store = new MemoryStore();
            var settings = new SettingsService(store);
            var page = new SettingsPageViewModel(
                () => null,
                new BackupService(new MemoryBackup()),
                settings,
                new UpdateService(
                    new UpdateChecker("owner/repo", (_, _, _, _) => new HttpClient()),
                    settings,
                    new Version(0, 1, 0)),
                Path.GetTempPath(),
                Path.Combine(Path.GetTempPath(), "theme-form.db"),
                new Lazy<Infrastructure.Catalog.ItemCatalog>(() => Infrastructure.Catalog.ItemCatalog.Load()),
                new ChatLogDump(Path.GetTempPath()));
            page.EnsureThemeSelected();
            Assert.Equal(UiTheme.Classic, page.ThemeOptions[0].Theme);
            Assert.Equal(Loc.Get("settings.themeClassic"), page.ThemeOptions[0].Label);

            var view = new Views.SettingsPageView { DataContext = page };
            var window = new Window { Content = view, Width = 900, Height = 700 };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Border card = view.GetVisualDescendants().OfType<Border>()
                .First(b => b.CornerRadius == new CornerRadius(4)
                            && b.BorderThickness == new Thickness(1)
                            && b.Background is ISolidColorBrush { Color: var color }
                            && color == Color.Parse("#FCFAF4"));
            Assert.Equal(Color.Parse("#FCFAF4"), ((ISolidColorBrush)card.Background!).Color);

            page.SelectedTheme = page.ThemeOptions.First(x => x.Theme == UiTheme.Classic);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(UiTheme.Classic, ThemeManager.Current);
            Assert.Equal(UiTheme.Classic, store.Saved.UiTheme);
            Assert.Equal(Color.Parse("#FAFAFA"), ((ISolidColorBrush)card.Background!).Color);

            page.SelectedTheme = page.ThemeOptions.First(x => x.Theme == UiTheme.Paper);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(UiTheme.Paper, ThemeManager.Current);
            Assert.Equal(UiTheme.Paper, store.Saved.UiTheme);
            Assert.Equal(Color.Parse("#FCFAF4"), ((ISolidColorBrush)card.Background!).Color);

            window.Close();
        }
        finally
        {
            ThemeManager.Apply(UiTheme.Paper);
        }
    }

    [AvaloniaFact]
    public void SettingsOptionsRebuildLabelsAndKeepSelectionsOnLanguageSwitch()
    {
        try
        {
            ThemeManager.Apply(UiTheme.Paper);
            Loc.Instance.SetLanguage(ItemDisplayLanguage.Fallback);
            SettingsPageViewModel page = SettingsForm.Build();
            page.EnsureLanguageSelected();
            page.EnsureThemeSelected();
            page.EnsureUpdateOptionsLoaded();
            page.SelectedProxy = page.ProxyOptions.First(x => x.Mode == ProxyMode.Custom);
            page.SelectedProtocol = page.ProtocolOptions.First(x => x.Protocol == ProxyProtocol.Socks5);

            Loc.Instance.SetLanguage("ja");
            page.Relocalize();

            Assert.Equal(ProxyMode.Custom, page.SelectedProxy?.Mode);
            Assert.Contains(page.SelectedProxy!, page.ProxyOptions);
            Assert.Equal(Loc.Get("settings.proxyCustom"), page.SelectedProxy!.Label);
            Assert.Equal(ProxyProtocol.Socks5, page.SelectedProtocol?.Protocol);
            Assert.Contains(page.SelectedProtocol!, page.ProtocolOptions);
            Assert.Equal(UiTheme.Paper, page.SelectedTheme?.Theme);
            Assert.Contains(page.SelectedTheme!, page.ThemeOptions);
            Assert.Equal(Loc.Get("settings.themeClassic"), page.ThemeOptions.First(x => x.Theme == UiTheme.Classic).Label);
            Assert.Equal(Loc.Get("settings.themePaper"), page.ThemeOptions.First(x => x.Theme == UiTheme.Paper).Label);
        }
        finally
        {
            Loc.Instance.SetLanguage(ItemDisplayLanguage.Fallback);
            ThemeManager.Apply(UiTheme.Paper);
        }
    }

    [AvaloniaFact]
    public void FocusRingShadowFollowsTheme()
    {
        try
        {
            ThemeManager.Apply(UiTheme.Paper);
            var box = new TextBox();
            var window = new Window { Content = box, Width = 300, Height = 100 };
            window.Show();
            box.Focus();
            Dispatcher.UIThread.RunJobs();

            Border border = box.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_BorderElement");
            Assert.Equal(BoxShadows.Parse("0 0 0 2 #E4EEE7"), border.BoxShadow);

            ThemeManager.Apply(UiTheme.Classic);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(BoxShadows.Parse("0 0 0 2 #CCE4F7"), border.BoxShadow);

            window.Close();
        }
        finally
        {
            ThemeManager.Apply(UiTheme.Paper);
        }
    }

    private static Color BrushColor(string key)
    {
        Assert.True(Avalonia.Application.Current!.TryGetResource(key, Avalonia.Styling.ThemeVariant.Light, out object? value));
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }

    private static ColorPaletteResources FluentPalette()
    {
        FluentTheme fluent = Avalonia.Application.Current!.Styles.OfType<FluentTheme>().First();
        Assert.True(fluent.Palettes.TryGetValue(Avalonia.Styling.ThemeVariant.Light, out ColorPaletteResources? palette));
        return palette!;
    }

    private sealed class MemoryStore : ISettingsStore
    {
        public AppSettings Saved { get; private set; } = new();

        public Task<AppSettings> LoadAsync(CancellationToken ct = default) => Task.FromResult(Saved);

        public Task SaveAsync(AppSettings settings, CancellationToken ct = default)
        {
            Saved = settings;
            return Task.CompletedTask;
        }
    }

    private sealed class MemoryBackup : IBackupStore
    {
        public Task<BackupDocument> ExportAsync(CancellationToken ct = default) =>
            Task.FromResult(new BackupDocument(2, DateTimeOffset.Now, [], [], [], []));

        public Task ImportAsync(BackupDocument document, CancellationToken ct = default) => Task.CompletedTask;
    }
}
