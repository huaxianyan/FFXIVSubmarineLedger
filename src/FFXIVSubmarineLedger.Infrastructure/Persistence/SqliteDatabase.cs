using System.Globalization;
using Microsoft.Data.Sqlite;

namespace FFXIVSubmarineLedger.Infrastructure.Persistence;

/// <summary>SQLite connection and schema. The database is a single file, portable with the app.</summary>
public sealed class SqliteDatabase
{
    private readonly string _connectionString;

    public SqliteDatabase(string databasePath)
    {
        DatabasePath = databasePath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true,
            // Fail fast on a locked database instead of hanging startup for half a minute.
            DefaultTimeout = 5,
        }.ToString();
    }

    public string DatabasePath { get; }

    public SqliteConnection Open()
    {
        SqliteConnection connection = new(_connectionString);
        connection.Open();
        using SqliteCommand pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    public void Initialize()
    {
        string? directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        using SqliteConnection connection = Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = Schema;
        command.ExecuteNonQuery();

        // Old-database upgrade: CREATE TABLE IF NOT EXISTS cannot add columns, so patch them here.
        EnsureColumn(connection, "loot_records", "submarine_id", "TEXT NULL");
        EnsureColumn(connection, "submarines", "sort_order", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "submarines", "is_counted", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumn(connection, "characters", "free_company_name", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "characters", "free_company_tag", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "characters", "house_name", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "characters", "house_district", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "characters", "house_ward", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "characters", "house_plot", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "characters", "apartment_name", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "characters", "apartment_district", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "characters", "apartment_ward", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "characters", "apartment_room", "INTEGER NOT NULL DEFAULT 0");
    }

    private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        using (SqliteCommand check = connection.CreateCommand())
        {
            check.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = $column;";
            check.Parameters.AddWithValue("$column", column);

            if (Convert.ToInt64(check.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                return;
        }

        using SqliteCommand alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        alter.ExecuteNonQuery();
    }

    private const string Schema =
        """
        CREATE TABLE IF NOT EXISTS characters (
            id          TEXT    PRIMARY KEY,
            name        TEXT    NOT NULL,
            world       TEXT    NOT NULL,
            is_active   INTEGER NOT NULL DEFAULT 1,
            is_default  INTEGER NOT NULL DEFAULT 0,
            created_at  TEXT    NOT NULL,
            free_company_name TEXT NOT NULL DEFAULT '',
            free_company_tag  TEXT NOT NULL DEFAULT '',
            house_name        TEXT NOT NULL DEFAULT '',
            house_district    TEXT NOT NULL DEFAULT '',
            house_ward        INTEGER NOT NULL DEFAULT 0,
            house_plot        INTEGER NOT NULL DEFAULT 0,
            apartment_name    TEXT NOT NULL DEFAULT '',
            apartment_district TEXT NOT NULL DEFAULT '',
            apartment_ward    INTEGER NOT NULL DEFAULT 0,
            apartment_room    INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS free_companies (
            id            TEXT PRIMARY KEY,
            name          TEXT NOT NULL,
            character_id  TEXT NOT NULL,
            created_at    TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS submarines (
            id            TEXT PRIMARY KEY,
            character_id  TEXT NOT NULL,
            name          TEXT NOT NULL,
            created_at    TEXT NOT NULL,
            sort_order    INTEGER NOT NULL DEFAULT 0,
            is_counted    INTEGER NOT NULL DEFAULT 1
        );

        CREATE UNIQUE INDEX IF NOT EXISTS idx_submarines_character_name ON submarines (character_id, name);

        CREATE TABLE IF NOT EXISTS loot_records (
            id               TEXT PRIMARY KEY,
            character_id     TEXT NOT NULL,
            free_company_id  TEXT NULL,
            submarine_id     TEXT NULL,
            date             TEXT NOT NULL,
            created_at       TEXT NOT NULL,
            note             TEXT NOT NULL DEFAULT ''
        );

        CREATE TABLE IF NOT EXISTS loot_items (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            record_id   TEXT    NOT NULL,
            item_id     INTEGER NOT NULL,
            item_name   TEXT    NOT NULL,
            quantity    INTEGER NOT NULL,
            is_high_quality INTEGER NOT NULL DEFAULT 0,
            unit_price  INTEGER NOT NULL,
            is_unknown  INTEGER NOT NULL DEFAULT 0,
            FOREIGN KEY (record_id) REFERENCES loot_records (id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS settings (
            key    TEXT PRIMARY KEY,
            value  TEXT NOT NULL
        );

        CREATE INDEX IF NOT EXISTS idx_loot_records_date      ON loot_records (date);
        CREATE INDEX IF NOT EXISTS idx_loot_records_character ON loot_records (character_id);
        CREATE INDEX IF NOT EXISTS idx_loot_items_record      ON loot_items (record_id);
        """;
}
