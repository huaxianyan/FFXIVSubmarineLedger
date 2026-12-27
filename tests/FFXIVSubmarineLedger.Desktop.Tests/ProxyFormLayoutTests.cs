using Avalonia.Controls;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// The custom proxy form: protocol dropdown + host box + port box, each independently visible.
/// Users never type http://, colons or slashes themselves.
/// </summary>
public sealed class ProxyFormLayoutTests
{
    [AvaloniaFact]
    public void CustomModeShowsProtocolHostAndPortSeparately()
    {
        (Window window, SettingsPageViewModel settings) = Show();

        settings.SelectedProxy = settings.ProxyOptions.First(x => x.Mode == Domain.Settings.ProxyMode.Custom);
        Dispatcher.UIThread.RunJobs();

        List<ComboBox> visibleCombo = [.. Visible<ComboBox>(window)];
        List<TextBox> visibleBoxes = [.. Visible<TextBox>(window)];

        // The protocol dropdown: the second dropdown, alongside the proxy-mode one
        Assert.True(visibleCombo.Count >= 2, $"只看到 {visibleCombo.Count} 个下拉");

        // One box each for host and port
        Assert.True(visibleBoxes.Count >= 2, $"只看到 {visibleBoxes.Count} 个输入框");

        Assert.Contains(visibleBoxes, x => x.PlaceholderText == "127.0.0.1");
        Assert.Contains(visibleBoxes, x => x.PlaceholderText == "7890");

        window.Close();
    }

    [AvaloniaFact]
    public void SwitchingProtocolFillsInThatProtocolsDefaultPort()
    {
        (Window window, SettingsPageViewModel settings) = Show();

        settings.SelectedProxy = settings.ProxyOptions.First(x => x.Mode == Domain.Settings.ProxyMode.Custom);
        settings.SelectedProtocol = settings.ProtocolOptions.First(x => x.Protocol == Domain.Settings.ProxyProtocol.Http);

        settings.SelectedProtocol = settings.ProtocolOptions.First(x => x.Protocol == Domain.Settings.ProxyProtocol.Socks5);
        Assert.Equal("1080", settings.ProxyPort);

        window.Close();
    }

    [AvaloniaFact]
    public void HostWithASchemeIsRejectedWithAnExplanation()
    {
        (Window window, SettingsPageViewModel settings) = Show();

        settings.SelectedProxy = settings.ProxyOptions.First(x => x.Mode == Domain.Settings.ProxyMode.Custom);
        settings.ProxyHost = "http://127.0.0.1";
        settings.ProxyPort = "7890";
        settings.SaveUpdateOptions();

        Assert.Equal("地址里不用写 http:// 这类前缀，协议在上面选。", settings.StatusMessage);

        window.Close();
    }

    /// <summary>
    /// All three sit on one row, protocol/host/port left to right, no overlap, none clipped by the window.
    /// This is what "easy to fill in" concretely means: no URL assembly inside one box.
    /// </summary>
    [AvaloniaFact]
    public void TheThreeFieldsSitInOneRowInReadingOrder()
    {
        (Window window, SettingsPageViewModel settings) = Show();

        settings.SelectedProxy = settings.ProxyOptions.First(x => x.Mode == Domain.Settings.ProxyMode.Custom);
        Dispatcher.UIThread.RunJobs();

        // Protocol dropdown items are ProtocolOption; identify by type, never by position.
        ComboBox protocol = Visible<ComboBox>(window).First(x =>
            x.ItemsSource is IEnumerable<ProtocolOption>);
        TextBox host = Visible<TextBox>(window).First(x => x.PlaceholderText == "127.0.0.1");
        TextBox port = Visible<TextBox>(window).First(x => x.PlaceholderText == "7890");

        Rect protocolBox = BoxIn(window, protocol);
        Rect hostBox = BoxIn(window, host);
        Rect portBox = BoxIn(window, port);

        // Same row: vertical centers within one control height.
        Assert.InRange(Math.Abs(protocolBox.Center.Y - hostBox.Center.Y), 0, protocolBox.Height);
        Assert.InRange(Math.Abs(hostBox.Center.Y - portBox.Center.Y), 0, hostBox.Height);

        // Left to right, no overlap.
        Assert.True(protocolBox.Right <= hostBox.Left + 1, "协议和地址重叠了");
        Assert.True(hostBox.Right <= portBox.Left + 1, "地址和端口重叠了");

        // Everything inside the window, nothing clipped.
        Assert.True(portBox.Right <= window.Width, $"端口框超出了窗口宽度 {window.Width}");

        window.Close();
    }

    private static Rect BoxIn(Window window, Control control)
    {
        Avalonia.Point origin = control.TranslatePoint(default, window) ?? default;
        return new Rect(origin, control.Bounds.Size);
    }

    private static IEnumerable<T> Visible<T>(Window window) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Where(x => x.Bounds.Width > 0 && x.Bounds.Height > 0);

    [AvaloniaFact]
    public void UpdateCardOwnsAutoCheckAndProxyEntryInsteadOfAProxyCard()
    {
        var settings = new Application.Settings.SettingsService(new InMemorySettings());
        SettingsPageViewModel page = BuildPage(settings);
        page.EnsureLanguageSelected();
        page.EnsureThemeSelected();
        page.EnsureUpdateOptionsLoaded();
        var window = new Window { Content = new Views.SettingsPageView { DataContext = page }, Width = 1100, Height = 900 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(
            Visible<ComboBox>(window).Select(x => x.ItemsSource),
            x => x is IEnumerable<ProxyOption> or IEnumerable<ProtocolOption>);

        Button entry = Visible<Button>(window).First(x => x.Content?.ToString() == Loc.Get("settings.proxyEntry"));
        CheckBox autoCheck = Visible<CheckBox>(window).First(x => x.Content?.ToString() == Loc.Get("settings.autoCheck"));
        Button checkNow = Visible<Button>(window).First(x => x.Content?.ToString() == Loc.Get("settings.checkNow"));
        Border updateCard = checkNow.GetVisualAncestors().OfType<Border>().First();
        Assert.Same(updateCard, entry.GetVisualAncestors().OfType<Border>().First());
        Assert.Same(updateCard, autoCheck.GetVisualAncestors().OfType<Border>().First());

        window.Close();
    }

    private static SettingsPageViewModel BuildPage(Application.Settings.SettingsService settings) =>
        new(
            () => null,
            new Application.Backup.BackupService(new InMemoryBackup()),
            settings,
            new Application.Updates.UpdateService(
                new Application.Updates.UpdateChecker("owner/repo", (_, _, _, _) => new HttpClient()),
                settings,
                new Version(0, 1, 0)),
            Path.GetTempPath(),
            Path.Combine(Path.GetTempPath(), "settings-test.db"),
            new Lazy<Infrastructure.Catalog.ItemCatalog>(() => Infrastructure.Catalog.ItemCatalog.Load()),
            new Services.ChatLogDump(Path.GetTempPath()));

    private static (Window Window, SettingsPageViewModel Settings) Show()
    {
        var settings = new Application.Settings.SettingsService(new InMemorySettings());
        SettingsPageViewModel page = BuildPage(settings);
        page.EnsureLanguageSelected();
        page.EnsureUpdateOptionsLoaded();

        var window = new Views.ProxySettingsWindow { DataContext = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, page);
    }

    private sealed class InMemorySettings : Application.Abstractions.ISettingsStore
    {
        private Domain.Settings.AppSettings _settings = new();

        public Task<Domain.Settings.AppSettings> LoadAsync(CancellationToken ct = default) =>
            Task.FromResult(_settings);

        public Task SaveAsync(Domain.Settings.AppSettings settings, CancellationToken ct = default)
        {
            _settings = settings;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCharacters : Application.Abstractions.ICharacterRepository
    {
        public Task<IReadOnlyList<Domain.Characters.Character>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Domain.Characters.Character>>([]);

        public Task<Domain.Characters.Character?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<Domain.Characters.Character?>(null);

        public Task AddAsync(Domain.Characters.Character character, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(Domain.Characters.Character character, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class InMemoryBackup : Application.Abstractions.IBackupStore
    {
        public Task<Application.Backup.BackupDocument> ExportAsync(CancellationToken ct = default) =>
            Task.FromResult(new Application.Backup.BackupDocument(
                2, DateTimeOffset.Now, [], [], [], []));

        public Task ImportAsync(Application.Backup.BackupDocument document, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
