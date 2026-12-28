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

/// <summary>Verify SQLite schema, read/write, cascading deletes and settings serialization really work.</summary>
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
        // The connection pool keeps the database file handle open; clear it before deleting the temp directory.
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task SubmarineCountedFlagSurvivesBackupRoundTrip()
    {
        CharacterService characters = new(new SqliteCharacterRepository(_database));
        SqliteSubmarineRepository submarines = new(_database);
        SqliteBackupStore store = new(_database);

        Character owner = await characters.AddAsync("Alice", "Red Sea");

        await submarines.AddAsync(new Submarine { CharacterId = owner.Id, Name = "Blackberry" });
        await submarines.AddAsync(new Submarine { CharacterId = owner.Id, Name = "Blueberry" });

        Submarine? counting = await submarines.FindByNameAsync(owner.Id, "Blackberry");
        Submarine? levelling = await submarines.FindByNameAsync(owner.Id, "Blueberry");
        Assert.NotNull(counting);
        Assert.NotNull(levelling);

        await submarines.SetCountedAsync(levelling.Id, counted: false);

        Submarine afterUpdate = (await submarines.ListAsync(owner.Id)).Single(x => x.Name == "Blueberry");
        Assert.False(afterUpdate.IsCounted);

        BackupDocument document = await store.ExportAsync();
        Assert.False(document.Submarines.Single(x => x.Name == "Blueberry").IsCounted);

        await store.ImportAsync(document);

        Submarine? restored = await new SqliteSubmarineRepository(_database)
            .FindByNameAsync(owner.Id, "Blueberry");
        Assert.NotNull(restored);
        Assert.False(restored.IsCounted);
    }

    [Fact]
    public async Task CharacterProfileSurvivesBackupRoundTrip()
    {
        SqliteCharacterRepository characters = new(_database);
        SqliteBackupStore store = new(_database);

        Character owner = new()
        {
            Name = "Alice",
            World = "Titan",
            FreeCompanyName = "拂晓",
            FreeCompanyTag = "OOPS",
            HouseName = "海边小屋",
            HouseDistrict = HouseDistricts.Mist,
            HouseWard = 12,
            HousePlot = 24,
            ApartmentName = "海雾公寓",
            ApartmentDistrict = HouseDistricts.Mist,
            ApartmentWard = 12,
            ApartmentRoom = 34,
        };
        await characters.AddAsync(owner);

        BackupDocument document = await store.ExportAsync();
        BackupCharacter exported = document.Characters.Single();
        Assert.Equal("拂晓", exported.FreeCompanyName);
        Assert.Equal("OOPS", exported.FreeCompanyTag);
        Assert.Equal(HouseDistricts.Mist, exported.HouseDistrict);
        Assert.Equal(12, exported.HouseWard);
        Assert.Equal(24, exported.HousePlot);
        Assert.Equal("海雾公寓", exported.ApartmentName);
        Assert.Equal(HouseDistricts.Mist, exported.ApartmentDistrict);
        Assert.Equal(12, exported.ApartmentWard);
        Assert.Equal(34, exported.ApartmentRoom);

        await store.ImportAsync(document);

        Character restored = (await characters.FindAsync(owner.Id))!;
        Assert.Equal("拂晓", restored.FreeCompanyName);
        Assert.Equal("OOPS", restored.FreeCompanyTag);
        Assert.Equal("海边小屋", restored.HouseName);
        Assert.Equal(HouseDistricts.Mist, restored.HouseDistrict);
        Assert.Equal(12, restored.HouseWard);
        Assert.Equal(24, restored.HousePlot);
        Assert.Equal("海雾公寓", restored.ApartmentName);
        Assert.Equal(HouseDistricts.Mist, restored.ApartmentDistrict);
        Assert.Equal(12, restored.ApartmentWard);
        Assert.Equal(34, restored.ApartmentRoom);
    }

    [Fact]
    public async Task ImportingAnOlderBackupWithoutProfileFieldsLeavesThemEmpty()
    {
        SqliteCharacterRepository characters = new(_database);
        SqliteBackupStore store = new(_database);

        BackupCharacter legacy = new(Guid.NewGuid(), "Alice", "Titan", true, DateTimeOffset.Now);
        BackupDocument document = new(2, DateTimeOffset.Now, [legacy], [], [], []);

        await store.ImportAsync(document);

        Character restored = (await characters.FindAsync(legacy.Id))!;
        Assert.Equal(string.Empty, restored.FreeCompanyName);
        Assert.Equal(string.Empty, restored.FreeCompanyTag);
        Assert.Equal(string.Empty, restored.HouseName);
        Assert.Equal(string.Empty, restored.HouseDistrict);
        Assert.Equal(0, restored.HouseWard);
        Assert.Equal(0, restored.HousePlot);
        Assert.Equal(string.Empty, restored.ApartmentName);
        Assert.Equal(string.Empty, restored.ApartmentDistrict);
        Assert.Equal(0, restored.ApartmentWard);
        Assert.Equal(0, restored.ApartmentRoom);
    }

    [Fact]
    public async Task OldCharacterTableGainsFreeCompanyTagColumn()
    {
        string path = Path.Combine(_directory, "old.db");
        using (SqliteConnection connection = new($"Data Source={path}"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText =
                """
                CREATE TABLE characters (
                    id TEXT PRIMARY KEY, name TEXT NOT NULL, world TEXT NOT NULL,
                    is_active INTEGER NOT NULL DEFAULT 1, is_default INTEGER NOT NULL DEFAULT 0,
                    created_at TEXT NOT NULL
                );
                INSERT INTO characters (id, name, world, created_at)
                VALUES ('11111111-1111-1111-1111-111111111111', 'Alice', 'Titan', '2026-01-01T00:00:00+00:00');
                """;
            command.ExecuteNonQuery();
        }

        var database = new SqliteDatabase(path);
        database.Initialize();

        Character? restored = await new SqliteCharacterRepository(database)
            .FindAsync(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        Assert.NotNull(restored);
        Assert.Equal(string.Empty, restored.FreeCompanyTag);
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
    /// Old versions stored the proxy as one URL. The upgrade must split it into protocol/host/port,
    /// or the proxy "dies silently" while the user only sees "update check failed".
    /// </summary>
    [Fact]
    public async Task LegacyProxyUrlIsCarriedOverIntoTheThreeFields()
    {
        // Write one old-format settings row directly, simulating data left by a previous run.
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
        Assert.Equal(UiTheme.Classic, (await service.GetAsync()).UiTheme);

        await service.SetUiLanguageAsync("ja");
        await service.SetUiThemeAsync(UiTheme.Paper);

        SettingsService reloaded = new(new SqliteSettingsStore(_database));
        AppSettings saved = await reloaded.GetAsync();
        Assert.Equal("ja", saved.UiLanguage);
        Assert.Equal(UiTheme.Paper, saved.UiTheme);
    }

    /// <summary>
    /// A backup round trip must preserve the drag-ordered submarine sequence. Backups must not lose
    /// user-maintained data — the v2 format lacks the order field, import falls back to -1, and the
    /// read query's ORDER BY holds the line.
    /// </summary>
    /// <summary>
    /// Character deletion must take records, submarines and the free company in one transaction.
    /// No foreign keys exist; without cascading the statistics page fills with "unknown characters" forever.
    /// </summary>
    /// <summary>
    /// If any step inside a transaction fails, everything already written must roll back. Whole-card
    /// saves used to commit step by step — a failed rename after successful deletes stored half a card.
    /// </summary>
    /// <summary>
    /// A corrupted settings JSON row (half-written by a power cut, typically) falls back to defaults
    /// and must not take the ledger down — the startup path calls this synchronously, and an exception
    /// reads as "app failed to start".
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
        // The create deliberately reuses an existing primary key: the INSERT hits it instantly and the transaction rolls back.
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

    [Fact]
    public async Task RosterEditorAddPersistsCharacterAndSubmarinesTogether()
    {
        SqliteCharacterRepository characters = new(_database);
        SqliteSubmarineRepository submarines = new(_database);
        RosterEditor editor = new(characters, submarines, new SqliteLootRecordRepository(_database));

        Character created = await editor.AddAsync(
            "Alice",
            "Titan",
            ["Blueberry", "", "Blackberry"],
            new CharacterProfile("拂晓", "海边小屋", HouseDistricts.Mist, 12, 24,
                "海雾公寓", HouseDistricts.Mist, 12, 34, "TAG"));

        Character? stored = await characters.FindAsync(created.Id);
        Assert.NotNull(stored);
        Assert.Equal("拂晓", stored.FreeCompanyName);
        Assert.Equal("TAG", stored.FreeCompanyTag);
        Assert.Equal(HouseDistricts.Mist, stored.HouseDistrict);
        Assert.Equal(24, stored.HousePlot);
        Assert.Equal("海雾公寓", stored.ApartmentName);
        Assert.Equal(34, stored.ApartmentRoom);

        IReadOnlyList<Submarine> saved = await submarines.ListAsync(created.Id);
        Assert.Equal(["Blueberry", "Blackberry"], saved.Select(x => x.Name));
        Assert.Equal([0, 1], saved.Select(x => x.SortOrder));
    }

    [Fact]
    public async Task RosterEditorAddRollsBackCharacterWhenSubmarineInsertFails()
    {
        SqliteCharacterRepository characters = new(_database);
        SqliteSubmarineRepository submarines = new(_database);
        RosterEditor editor = new(characters, submarines, new SqliteLootRecordRepository(_database));

        using (SqliteConnection connection = _database.Open())
        using (SqliteCommand trigger = connection.CreateCommand())
        {
            trigger.CommandText =
                """
                CREATE TRIGGER fail_submarine_insert BEFORE INSERT ON submarines
                BEGIN
                    SELECT RAISE(ABORT, 'boom');
                END;
                """;
            trigger.ExecuteNonQuery();
        }

        await Assert.ThrowsAsync<SqliteException>(() => editor.AddAsync(
            "Alice",
            "Titan",
            ["Blackberry"],
            CharacterProfile.Empty));

        Assert.Empty(await characters.ListAsync());
        Assert.Empty(await submarines.ListAsync());
    }

    /// <summary>Whole-card save against the real database: delete, swap-rename, create in one commit.</summary>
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

        // Rename + create in one save (the rename targets an empty slot, no collision).
        await editor.SaveAsync(
            character.Id,
            "Alicia",
            "静风原",
            [
                new RosterSubmarine(blackberry.Id, "Cranberry"),
                new RosterSubmarine(null, "Strawberry"),
            ],
            new CharacterProfile("部队A", "小房子", HouseDistricts.Mist, 7, 12,
                "海边公寓", HouseDistricts.Mist, 7, 18, "TAG"));

        Character saved = (await characters.FindAsync(character.Id))!;
        Assert.Equal("Alicia", saved.Name);
        Assert.Equal("部队A", saved.FreeCompanyName);
        Assert.Equal("TAG", saved.FreeCompanyTag);
        Assert.Equal("小房子", saved.HouseName);
        Assert.Equal(HouseDistricts.Mist, saved.HouseDistrict);
        Assert.Equal(7, saved.HouseWard);
        Assert.Equal(12, saved.HousePlot);
        Assert.Equal("海边公寓", saved.ApartmentName);
        Assert.Equal(HouseDistricts.Mist, saved.ApartmentDistrict);
        Assert.Equal(7, saved.ApartmentWard);
        Assert.Equal(18, saved.ApartmentRoom);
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
        // Every other character must survive untouched.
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

        // A fresh database simulates "restore on another machine".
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

        // New submarines append last: unrelated to voyage order, driven by registration order only.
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

        // Renaming one at a time collides on the unique index immediately (SQLite error 19).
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

        // Two records with the same id: the second violates the primary key. Had the first committed alone, it would survive.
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

        // Characters and records added after the export must be swept away by the import.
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
        // An old-version database lacks the submarine_id column; the upgrade must add it automatically, never ask the user to rebuild.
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
