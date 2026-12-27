using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Backup;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Application.Localization;

namespace FFXIVSubmarineLedger.Domain.Tests.Backup;

public sealed class BackupServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "subledger-backup-" + Guid.NewGuid().ToString("N"));
    private readonly RecordingStore _store = new();

    public BackupServiceTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task ExportAsync_WritesTheWholeStoreToJson()
    {
        string path = Path.Combine(_directory, "backup.json");

        BackupSummary summary = await new BackupService(_store).ExportAsync(path);

        Assert.True(File.Exists(path));
        Assert.Equal(1, summary.Characters);
        Assert.Equal(1, summary.Records);
        Assert.Equal(2, summary.Items);
        Assert.Contains("\"Version\": 2", await File.ReadAllTextAsync(path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ImportAsync_RejectsAnUnsupportedVersionWithoutTouchingTheStore()
    {
        string path = Path.Combine(_directory, "future.json");
        await File.WriteAllTextAsync(
            path,
            """
            { "Version": 99, "ExportedAt": "2026-10-27T00:00:00+09:00", "Characters": [], "FreeCompanies": [], "Submarines": [], "Records": [] }
            """);

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(
            () => new BackupService(_store).ImportAsync(path));

        Assert.Contains("99", error.Message, StringComparison.Ordinal);
        Assert.False(_store.Imported);
    }

    [Fact]
    public async Task ImportAsync_RejectsARecordPointingAtAnUnknownCharacter()
    {
        string path = Path.Combine(_directory, "orphan.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "Version": 2,
              "ExportedAt": "2026-10-27T00:00:00+09:00",
              "Characters": [],
              "FreeCompanies": [],
              "Submarines": [],
              "Records": [
                {
                  "Id": "22222222-2222-2222-2222-222222222222",
                  "CharacterId": "33333333-3333-3333-3333-333333333333",
                  "FreeCompanyId": null,
                  "SubmarineId": null,
                  "Date": "2026-10-27",
                  "CreatedAt": "2026-10-27T12:00:00+09:00",
                  "Note": "",
                  "Items": []
                }
              ]
            }
            """);

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(
            () => new BackupService(_store).ImportAsync(path));

        Assert.Contains("不存在的角色", error.Message, StringComparison.Ordinal);
        Assert.False(_store.Imported);
    }

    [Fact]
    public async Task ImportAsync_RejectsInvalidProfileFieldsWithoutTouchingTheStore()
    {
        string path = Path.Combine(_directory, "invalid-profile.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "Version": 2,
              "ExportedAt": "2026-10-27T00:00:00+09:00",
              "Characters": [
                {
                  "Id": "11111111-1111-1111-1111-111111111111",
                  "Name": "Alice",
                  "World": "红玉海",
                  "IsActive": true,
                  "CreatedAt": "2026-10-27T00:00:00+09:00",
                  "HouseDistrict": "moon"
                }
              ],
              "FreeCompanies": [],
              "Submarines": [],
              "Records": []
            }
            """);

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(
            () => new BackupService(_store).ImportAsync(path));

        Assert.Equal(Loc.Get("validation.houseDistrictUnknown"), error.Message);
        Assert.False(_store.Imported);
    }

    [Fact]
    public async Task ImportAsync_AcceptsABackupWithoutProfileFields()
    {
        string path = Path.Combine(_directory, "older.json");
        await File.WriteAllTextAsync(
            path,
            """
            {
              "Version": 2,
              "ExportedAt": "2026-10-27T00:00:00+09:00",
              "Characters": [
                {
                  "Id": "11111111-1111-1111-1111-111111111111",
                  "Name": "Alice",
                  "World": "红玉海",
                  "IsActive": true,
                  "CreatedAt": "2026-10-27T00:00:00+09:00"
                }
              ],
              "FreeCompanies": [],
              "Submarines": [],
              "Records": []
            }
            """);

        BackupSummary summary = await new BackupService(_store).ImportAsync(path);

        Assert.True(_store.Imported);
        Assert.Equal(1, summary.Characters);
    }

    [Fact]
    public async Task ImportAsync_RejectsAFileThatIsNotABackup()
    {
        string path = Path.Combine(_directory, "notes.json");
        await File.WriteAllTextAsync(path, "这不是备份");

        await Assert.ThrowsAsync<ValidationException>(() => new BackupService(_store).ImportAsync(path));
    }

    [Fact]
    public async Task ImportAsync_HandsAValidBackupToTheStore()
    {
        string path = Path.Combine(_directory, "backup.json");
        BackupService service = new(_store);
        await service.ExportAsync(path);

        BackupSummary summary = await service.ImportAsync(path);

        Assert.True(_store.Imported);
        Assert.Equal(1, summary.Records);
    }

    /// <summary>Test store: exports fixed data, import just records that it happened.</summary>
    private sealed class RecordingStore : IBackupStore
    {
        private static readonly Guid CharacterId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        private static readonly Guid SubmarineId = Guid.Parse("44444444-4444-4444-4444-444444444444");

        public bool Imported { get; private set; }

        public Task<BackupDocument> ExportAsync(CancellationToken ct = default) => Task.FromResult(
            new BackupDocument(
                BackupDocument.CurrentVersion,
                new DateTimeOffset(2026, 10, 27, 12, 0, 0, TimeSpan.FromHours(9)),
                [new BackupCharacter(CharacterId, "Alice", "红玉海", true, DateTimeOffset.Now)],
                [],
                [new BackupSubmarine(SubmarineId, CharacterId, "Strawberry", DateTimeOffset.Now)],
                [
                    new BackupLootRecord(
                        Guid.Parse("22222222-2222-2222-2222-222222222222"),
                        CharacterId,
                        null,
                        SubmarineId,
                        new DateOnly(2026, 10, 27),
                        DateTimeOffset.Now,
                        string.Empty,
                        [
                            new BackupLootItem(22507, "沈没船の高級首飾り", 5, false, 34500, false),
                            new BackupLootItem(5189, "エメラルド", 25, true, 3, false),
                        ]),
                ]));

        public Task ImportAsync(BackupDocument document, CancellationToken ct = default)
        {
            Imported = true;
            return Task.CompletedTask;
        }
    }
}
