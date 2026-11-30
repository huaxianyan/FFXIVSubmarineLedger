using FFXIVSubmarineLedger.Application.Backup;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Application.Settings;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Domain.Settings;
using FFXIVSubmarineLedger.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace FFXIVSubmarineLedger.Domain.Tests;

/// <summary>确认 SQLite 建表、读写、级联删除与设置序列化都真的能跑通。</summary>
public sealed class PersistenceSmokeTests : IDisposable
{
    private readonly string _directory;
    private readonly SqliteDatabase _database;

    public PersistenceSmokeTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "subledger-tests-" + Guid.NewGuid().ToString("N"));
        _database = new SqliteDatabase(Path.Combine(_directory, "test.db"));
        _database.Initialize();
    }

    public void Dispose()
    {
        // 连接池会继续持有数据库文件句柄，删除临时目录前必须先清空。
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task CharacterRoundTripsThroughSqlite()
    {
        CharacterService service = new(new SqliteCharacterRepository(_database));

        Character created = await service.AddAsync("Alice", "红玉海");
        IReadOnlyList<Character> all = await service.ListAsync(includeInactive: true);

        Assert.Single(all);
        Assert.Equal(created.Id, all[0].Id);
        Assert.Equal("Alice", all[0].Name);
        Assert.Equal("红玉海", all[0].World);
        Assert.True(all[0].IsActive);
    }

    /// <summary>
    /// 旧版代理存的是一整串 URL。升级后必须能把它拆成协议、主机、端口，
    /// 否则用户会发现代理「自己失效了」，看到的却是「检查更新失败」。
    /// </summary>
    [Fact]
    public async Task LegacyProxyUrlIsCarriedOverIntoTheThreeFields()
    {
        // 直接写一行旧格式的设置，模拟上次运行留下的数据。
        using (SqliteConnection connection = _database.Open())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                """
                INSERT INTO settings (key, value) VALUES ('app', $value)
                ON CONFLICT (key) DO UPDATE SET value = excluded.value;
                """;
            command.Parameters.AddWithValue(
                "$value",
                """{"ProxyMode":2,"ProxyUrl":"socks5://10.0.0.2:1080"}""");
            command.ExecuteNonQuery();
        }

        SettingsService service = new(new SqliteSettingsStore(_database));
        AppSettings settings = await service.GetAsync();

        Assert.Equal(ProxyProtocol.Socks5, settings.ProxyProtocol);
        Assert.Equal("10.0.0.2", settings.ProxyHost);
        Assert.Equal(1080, settings.ProxyPort);
    }

    [Fact]
    public async Task SettingsRoundTripThroughSqlite()
    {
        SettingsService service = new(new SqliteSettingsStore(_database));

        await service.SetUiLanguageAsync("ja");

        SettingsService reloaded = new(new SqliteSettingsStore(_database));
        Assert.Equal("ja", (await reloaded.GetAsync()).UiLanguage);
    }

    /// <summary>
    /// 备份往返必须保住拖出来的艇序。备份恰恰不能把用户特意维护的数据弄丢——
    /// v2 备份没有顺序字段，导入时按 -1 兜底，靠读取时的 ORDER BY 兜住。
    /// </summary>
    /// <summary>
    /// 删角色必须在一个事务里带走名下的记录、艇和部队。表之间没有外键，
    /// 不级联的话统计页会永远留着一堆「未知角色」。
    /// </summary>
    /// <summary>
    /// 事务里任何一步炸了，前面已经写的都必须回去。以前整卡保存拆成多次独立提交，
    /// 删艇成功后改名失败就会存半张卡。
    /// </summary>
    /// <summary>
    /// 设置那行 JSON 坏了（断电写半截最典型）要退回默认值，不能连坐账本——
    /// 启动路径同步调这里，抛出去用户就只看到「程序启动失败」。
    /// </summary>
    [Fact]
    public async Task CorruptedSettingsFallBackToDefaults()
    {
        using (SqliteConnection connection = _database.Open())
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "INSERT INTO settings (key, value) VALUES ('app', 'not-json');";
            command.ExecuteNonQuery();
        }

        SqliteSettingsStore store = new(_database);
        AppSettings settings = await store.LoadAsync();

        Assert.Equal(string.Empty, settings.ProxyHost);
    }

    [Fact]
    public async Task SaveRosterRollsBackEverythingWhenOneInsertFails()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteSubmarineRepository submarines = new(_database);
        Submarine first = new() { CharacterId = character.Id, Name = "Blackberry" };
        Submarine second = new() { CharacterId = character.Id, Name = "Blueberry" };
        await submarines.AddAsync(first);
        await submarines.AddAsync(second);

        character.Name = "Alicia";
        // 新建那艘故意用已有的主键：INSERT 当场撞主键，事务回滚。
        await Assert.ThrowsAnyAsync<Exception>(() => submarines.SaveRosterAsync(
            character,
            updateCharacter: true,
            deletions: [],
            renames: [new SubmarineRename(first.Id, "Cranberry")],
            additions: [new Submarine { Id = second.Id, CharacterId = character.Id, Name = "Strawberry" }]));

        IReadOnlyList<Submarine> after = await submarines.ListAsync(character.Id);
        Assert.Equal(["Blackberry", "Blueberry"], after.Select(x => x.Name));
        Assert.Equal("Alice", (await characters.FindAsync(character.Id))!.Name);
    }

    /// <summary>整卡保存走真库：删、互换改名、新建一次提交。</summary>
    [Fact]
    public async Task RosterEditorSavesTheWholeCardThroughOneTransaction()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteSubmarineRepository submarines = new(_database);
        Submarine blackberry = new() { CharacterId = character.Id, Name = "Blackberry" };
        Submarine blueberry = new() { CharacterId = character.Id, Name = "Blueberry" };
        await submarines.AddAsync(blackberry);
        await submarines.AddAsync(blueberry);

        RosterEditor editor = new(characters, submarines, new SqliteLootRecordRepository(_database));

        // 改名 + 新建，一次保存（改名目标是空位，不和 Blueberry 撞）。
        await editor.SaveAsync(
            character.Id,
            "Alicia",
            "静风原",
            [
                new RosterSubmarine(blackberry.Id, "Cranberry"),
                new RosterSubmarine(null, "Strawberry"),
            ]);

        Assert.Equal("Alicia", (await characters.FindAsync(character.Id))!.Name);
        IReadOnlyList<Submarine> after = await submarines.ListAsync(character.Id);
        Assert.Equal(["Blueberry", "Cranberry", "Strawberry"], after.Select(x => x.Name).OrderBy(x => x));
    }

    [Fact]
    public async Task DeletingACharacterTakesEverythingWithIt()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);
        Character other = new() { Name = "Bob", World = "静风原" };
        await characters.AddAsync(other);

        SqliteSubmarineRepository submarines = new(_database);
        await submarines.AddAsync(new Submarine { CharacterId = character.Id, Name = "Strawberry" });
        await submarines.AddAsync(new Submarine { CharacterId = other.Id, Name = "Blackberry" });

        SqliteLootRecordRepository records = new(_database);
        LootRecord record = new()
        {
            CharacterId = character.Id,
            SubmarineId = null,
            Date = new DateOnly(2026, 11, 1),
            Items = [new LootItem { ItemId = 0, Quantity = 60, UnitPrice = 10 }],
        };
        await records.AddAsync(record);

        await characters.DeleteAsync(character.Id);

        Assert.Null(await characters.FindAsync(character.Id));
        Assert.Equal(0, await records.CountByCharacterAsync(character.Id));
        Assert.Empty(await submarines.ListAsync(character.Id));
        // 别的角色一根汗毛都不能少。
        Assert.NotNull(await characters.FindAsync(other.Id));
        Assert.Single(await submarines.ListAsync(other.Id));
    }

    [Fact]
    public async Task BackupRoundTripKeepsTheSubmarineOrder()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteSubmarineRepository submarines = new(_database);
        Submarine first = new() { CharacterId = character.Id, Name = "Strawberry" };
        Submarine second = new() { CharacterId = character.Id, Name = "Blackberry" };
        Submarine third = new() { CharacterId = character.Id, Name = "Blueberry" };
        await submarines.AddAsync(first);
        await submarines.AddAsync(second);
        await submarines.AddAsync(third);
        await submarines.SaveOrderAsync([third.Id, first.Id, second.Id]);

        SqliteBackupStore store = new(_database);
        string path = Path.Combine(_directory, "roundtrip.json");
        BackupDocument document = await store.ExportAsync();
        await File.WriteAllTextAsync(path, System.Text.Json.JsonSerializer.Serialize(document));

        // 用一个新库模拟「换设备恢复」。
        SqliteDatabase restored = new(Path.Combine(_directory, "restored.db"));
        restored.Initialize();
        await new SqliteBackupStore(restored).ImportAsync(document);

        Assert.Equal(
            ["Blueberry", "Strawberry", "Blackberry"],
            (await new SqliteSubmarineRepository(restored).ListAsync(character.Id)).Select(x => x.Name));
    }

    [Fact]
    public async Task KeepsTheManualSubmarineOrder()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteSubmarineRepository submarines = new(_database);
        Submarine first = new() { CharacterId = character.Id, Name = "Strawberry" };
        Submarine second = new() { CharacterId = character.Id, Name = "Blackberry" };
        Submarine third = new() { CharacterId = character.Id, Name = "Blueberry" };
        await submarines.AddAsync(first);
        await submarines.AddAsync(second);
        await submarines.AddAsync(third);

        // 新加的排在最后：跟日志里收艇的先后无关，只跟登记顺序有关。
        Assert.Equal(["Strawberry", "Blackberry", "Blueberry"], (await submarines.ListAsync(character.Id)).Select(x => x.Name));

        await submarines.SaveOrderAsync([third.Id, first.Id, second.Id]);

        Assert.Equal(["Blueberry", "Strawberry", "Blackberry"], (await submarines.ListAsync(character.Id)).Select(x => x.Name));
    }

    [Fact]
    public async Task RenamingTwoSubmarinesSwapsTheirNamesInOneTransaction()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteSubmarineRepository submarines = new(_database);
        Submarine strawberry = new() { CharacterId = character.Id, Name = "Strawberry" };
        Submarine blackberry = new() { CharacterId = character.Id, Name = "Blackberry" };
        await submarines.AddAsync(strawberry);
        await submarines.AddAsync(blackberry);

        // 逐条改的话，第一条就把名字写成另一艘正占着的，唯一索引当场报 19。
        await submarines.RenameAsync(
        [
            new SubmarineRename(strawberry.Id, "Blackberry"),
            new SubmarineRename(blackberry.Id, "Strawberry"),
        ]);

        IReadOnlyList<Submarine> reloaded = await submarines.ListAsync(character.Id);
        Assert.Equal("Blackberry", reloaded.Single(x => x.Id == strawberry.Id).Name);
        Assert.Equal("Strawberry", reloaded.Single(x => x.Id == blackberry.Id).Name);
    }

    [Fact]
    public async Task WritingSeveralRecordsAtOnceIsAllOrNothing()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteLootRecordRepository records = new(_database);
        Guid sharedId = Guid.NewGuid();

        // 两条同 ID：第二条必然违反主键约束。第一条如果先提交了就会留在库里。
        LootRecord first = new() { Id = sharedId, CharacterId = character.Id, Date = new DateOnly(2026, 11, 28) };
        LootRecord second = new() { Id = sharedId, CharacterId = character.Id, Date = new DateOnly(2026, 11, 27) };

        await Assert.ThrowsAnyAsync<SqliteException>(() => records.AddRangeAsync([first, second]));

        Assert.Empty(await records.ListAsync());
    }

    [Fact]
    public async Task LootRecordStoresItemsAndComputesTotal()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteLootRecordRepository records = new(_database);
        LootRecord record = new()
        {
            CharacterId = character.Id,
            Date = new DateOnly(2026, 10, 14),
            Items =
            [
                new LootItem { ItemId = 1, ItemName = "上等沉船项链", Quantity = 3, UnitPrice = 34500 },
                new LootItem { ItemId = 2, ItemName = "沉船戒指", Quantity = 2, UnitPrice = 8000 },
            ],
        };
        await records.AddAsync(record);

        IReadOnlyList<LootRecord> loaded = await records.ListAsync();
        Assert.Single(loaded);
        Assert.Equal(2, loaded[0].Items.Count);
        Assert.Equal(3 * 34500 + 2 * 8000, loaded[0].TotalValue);
    }

    [Fact]
    public async Task SavedRecordKeepsQualityAndMergedQuantities()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteLootRecordRepository records = new(_database);
        LootRecord record = LootRecordFactory.Build(
            character.Id,
            new DateOnly(2026, 10, 27),
            [
                new LootEntryInput(22507, "沈没船の高級首飾り", 5, false, 34500, false),
                new LootEntryInput(22507, "沈没船の高級首飾り", 5, false, 34500, false),
                new LootEntryInput(5189, "エメラルド", 25, true, 3, false),
            ]);

        await records.AddAsync(record);

        LootRecord loaded = Assert.Single(await records.ListAsync());
        Assert.Equal(2, loaded.Items.Count);
        Assert.Equal(10, loaded.Items[0].Quantity);
        Assert.True(loaded.Items[1].IsHighQuality);
        Assert.Equal(345000 + 75, loaded.TotalValue);
    }

    [Fact]
    public async Task BackupImportReplacesEverythingInOneTransaction()
    {
        SqliteCharacterRepository characters = new(_database);
        Character kept = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(kept);

        SqliteLootRecordRepository records = new(_database);
        await records.AddAsync(LootRecordFactory.Build(
            kept.Id,
            new DateOnly(2026, 10, 27),
            [new LootEntryInput(5189, "エメラルド", 25, true, 3, false)]));

        SqliteBackupStore store = new(_database);
        BackupDocument backup = await store.ExportAsync();

        // 导出之后又加了角色与记录，导入应该把它们一起送走。
        await characters.AddAsync(new Character { Name = "Bob", World = "红玉海" });
        await records.AddAsync(LootRecordFactory.Build(
            kept.Id,
            new DateOnly(2026, 10, 28),
            [new LootEntryInput(22500, "沈没船の指輪", 1, false, 8000, false)]));

        await store.ImportAsync(backup);

        Character restored = Assert.Single(await characters.ListAsync());
        Assert.Equal("Alice", restored.Name);

        LootRecord record = Assert.Single(await records.ListAsync());
        LootItem item = Assert.Single(record.Items);
        Assert.True(item.IsHighQuality);
        Assert.Equal(75, record.TotalValue);
    }

    [Fact]
    public async Task SubmarineAndItsRecordRoundTrip()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteSubmarineRepository submarines = new(_database);
        Submarine submarine = new() { CharacterId = character.Id, Name = "Strawberry" };
        await submarines.AddAsync(submarine);

        Submarine? found = await submarines.FindByNameAsync(character.Id, "Strawberry");
        Assert.Equal(submarine.Id, found?.Id);
        Assert.Single(await submarines.ListAsync(character.Id));

        SqliteLootRecordRepository records = new(_database);
        LootRecord record = LootRecordFactory.Build(
            character.Id,
            new DateOnly(2026, 10, 27),
            [new LootEntryInput(5189, "エメラルド", 25, true, 3, false)]);
        record.SubmarineId = submarine.Id;
        await records.AddAsync(record);

        LootRecord loaded = Assert.Single(await records.ListAsync());
        Assert.Equal(submarine.Id, loaded.SubmarineId);
    }

    [Fact]
    public void Initialize_AddsTheSubmarineColumnToAnOlderDatabase()
    {
        // 老版本的库建好了但没有 submarine_id 列；升级后要能自动补上，不能要求用户重建库。
        string path = Path.Combine(_directory, "legacy.db");
        SqliteConnection.ClearAllPools();

        using (var legacy = new SqliteConnection($"Data Source={path}"))
        {
            legacy.Open();
            using var command = legacy.CreateCommand();
            command.CommandText =
                """
                CREATE TABLE loot_records (
                    id               TEXT PRIMARY KEY,
                    character_id     TEXT NOT NULL,
                    free_company_id  TEXT NULL,
                    date             TEXT NOT NULL,
                    created_at       TEXT NOT NULL,
                    note             TEXT NOT NULL DEFAULT ''
                );
                """;
            command.ExecuteNonQuery();
        }

        var upgraded = new SqliteDatabase(path);
        upgraded.Initialize();

        using SqliteConnection connection = upgraded.Open();
        using SqliteCommand check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('loot_records') WHERE name = 'submarine_id';";

        Assert.Equal(1L, check.ExecuteScalar());
    }

    [Fact]
    public async Task DeletingRecordCascadesToItems()
    {
        SqliteCharacterRepository characters = new(_database);
        Character character = new() { Name = "Alice", World = "红玉海" };
        await characters.AddAsync(character);

        SqliteLootRecordRepository records = new(_database);
        LootRecord record = new()
        {
            CharacterId = character.Id,
            Items = [new LootItem { ItemId = 1, ItemName = "沉船戒指", Quantity = 1, UnitPrice = 8000 }],
        };
        await records.AddAsync(record);
        await records.DeleteAsync(record.Id);

        Assert.Empty(await records.ListAsync());
    }
}
