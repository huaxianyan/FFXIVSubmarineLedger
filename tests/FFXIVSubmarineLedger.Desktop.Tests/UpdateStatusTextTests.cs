using System.Net;
using Avalonia.Headless.XUnit;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Backup;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Settings;
using FFXIVSubmarineLedger.Application.Updates;
using FFXIVSubmarineLedger.Domain.Settings;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

[Collection(LocalizationCollection.Name)]
public sealed class UpdateStatusTextTests
{
    [AvaloniaFact]
    public async Task UpToDateStatusOmitsVersionAndTrailingPeriod()
    {
        try
        {
            Loc.Instance.SetLanguage("zh-Hans");
            SettingsPageViewModel chinese = BuildPage();
            await chinese.CheckNowCommand.ExecuteAsync(null);
            Assert.Equal("已是最新版本", chinese.UpdateStatusLabel);
            Assert.DoesNotContain("0.3.0", chinese.UpdateStatusLabel);
            Assert.DoesNotContain("。", chinese.UpdateStatusLabel);

            Loc.Instance.SetLanguage("ja");
            SettingsPageViewModel japanese = BuildPage();
            await japanese.CheckNowCommand.ExecuteAsync(null);
            Assert.Equal("最新です", japanese.UpdateStatusLabel);
            Assert.DoesNotContain("。", japanese.UpdateStatusLabel);
        }
        finally
        {
            Loc.Instance.SetLanguage(ItemDisplayLanguage.Fallback);
        }
    }

    private static SettingsPageViewModel BuildPage()
    {
        var settings = new SettingsService(new MemoryStore());
        var checker = new UpdateChecker(
            "owner/repo",
            (_, _, _, _) => new HttpClient(new StubHandler()));
        return new SettingsPageViewModel(
            () => null,
            new BackupService(new MemoryBackup()),
            settings,
            new UpdateService(checker, settings, new Version(0, 3, 0)),
            Path.GetTempPath(),
            Path.Combine(Path.GetTempPath(), "update-status-test.db"),
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()),
            new ChatLogDump(Path.GetTempPath()));
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"tag_name":"v0.3.0","html_url":"https://github.com/huaxianyan/FFXIVSubmarineLedger/releases/tag/v0.3.0"}"""),
            });
        }
    }

    private sealed class MemoryStore : ISettingsStore
    {
        private AppSettings _settings = new();

        public Task<AppSettings> LoadAsync(CancellationToken ct = default) => Task.FromResult(_settings);

        public Task SaveAsync(AppSettings settings, CancellationToken ct = default)
        {
            _settings = settings;
            return Task.CompletedTask;
        }
    }

    private sealed class MemoryBackup : IBackupStore
    {
        public Task<BackupDocument> ExportAsync(CancellationToken ct = default) =>
            Task.FromResult(new BackupDocument(2, DateTimeOffset.Now, [], [], [], []));

        public Task ImportAsync(BackupDocument document, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
