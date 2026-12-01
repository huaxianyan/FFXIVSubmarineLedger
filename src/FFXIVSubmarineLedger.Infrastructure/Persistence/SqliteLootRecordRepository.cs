using System.Globalization;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Domain.Records;
using Microsoft.Data.Sqlite;

namespace FFXIVSubmarineLedger.Infrastructure.Persistence;

public sealed class SqliteLootRecordRepository(SqliteDatabase database) : ILootRecordRepository
{
    /// <summary>
    /// One JOIN reads records and items together. The old path queried ids then expanded each
    /// record (two more queries per record); at a few hundred records every page froze the UI thread.
    /// <remarks>Runs on the thread pool: the call is synchronous ADO.NET and callers await it from the UI.</remarks>
    /// </summary>
    public Task<IReadOnlyList<LootRecord>> ListAsync(
        DateOnly? from = null,
        DateOnly? to = null,
        Guid? characterId = null,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            using SqliteConnection connection = database.Open();
            return (IReadOnlyList<LootRecord>)ListCore(connection, from, to, characterId);
        }, ct);
    }

    private List<LootRecord> ListCore(
        SqliteConnection connection,
        DateOnly? from,
        DateOnly? to,
        Guid? characterId)
    {
        List<string> conditions = [];
        if (from is not null)
        {
            conditions.Add("r.date >= $from");
        }
        if (to is not null)
        {
            conditions.Add("r.date <= $to");
        }
        if (characterId is not null)
        {
            conditions.Add("r.character_id = $character");
        }

        string where = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);
        using SqliteCommand select = connection.CreateCommand();
        select.CommandText =
            """
            SELECT r.id, r.character_id, r.free_company_id, r.submarine_id, r.date, r.created_at, r.note,
                   i.item_id, i.item_name, i.quantity, i.is_high_quality, i.unit_price, i.is_unknown
              FROM loot_records r
              LEFT JOIN loot_items i ON i.record_id = r.id
            """ + where + """
             ORDER BY r.date DESC, r.created_at DESC, i.id;
            """;
        if (from is not null)
            select.Parameters.AddWithValue("$from", from.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (to is not null)
            select.Parameters.AddWithValue("$to", to.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (characterId is not null)
            select.Parameters.AddWithValue("$character", characterId.Value.ToString());

        Dictionary<Guid, LootRecord> byId = [];
        List<LootRecord> result = [];
        using SqliteDataReader reader = select.ExecuteReader();
        while (reader.Read())
        {
            Guid id = Guid.Parse(reader.GetString(0));
            if (!byId.TryGetValue(id, out LootRecord? record))
            {
                record = new LootRecord
                {
                    Id = id,
                    CharacterId = Guid.Parse(reader.GetString(1)),
                    FreeCompanyId = reader.IsDBNull(2) ? null : Guid.Parse(reader.GetString(2)),
                    SubmarineId = reader.IsDBNull(3) ? null : Guid.Parse(reader.GetString(3)),
                    Date = DateOnly.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    CreatedAt = DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture),
                    Note = reader.GetString(6),
                };
                byId[id] = record;
                result.Add(record);
            }

            if (reader.IsDBNull(7))
                continue;

            record.Items.Add(new LootItem
            {
                ItemId = (uint)reader.GetInt64(7),
                ItemName = reader.GetString(8),
                Quantity = reader.GetInt32(9),
                IsHighQuality = reader.GetInt64(10) != 0,
                UnitPrice = reader.GetInt64(11),
                IsUnknown = reader.GetInt64(12) != 0,
            });
        }

        return result;
    }

    public Task<LootRecord?> FindAsync(Guid id, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        return Task.FromResult(LoadRecord(connection, id));
    }

    public Task AddAsync(LootRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return AddRangeAsync([record], ct);
    }

    public Task AddRangeAsync(IReadOnlyList<LootRecord> records, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(records);

        if (records.Count == 0)
            return Task.CompletedTask;

        using SqliteConnection connection = database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        foreach (LootRecord record in records)
            Insert(connection, transaction, record);

        transaction.Commit();
        return Task.CompletedTask;
    }

    private static void Insert(SqliteConnection connection, SqliteTransaction transaction, LootRecord record)
    {
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText =
                """
                INSERT INTO loot_records (id, character_id, free_company_id, submarine_id, date, created_at, note)
                VALUES ($id, $character, $company, $submarine, $date, $created, $note);
                """;
            command.Parameters.AddWithValue("$id", record.Id.ToString());
            command.Parameters.AddWithValue("$character", record.CharacterId.ToString());
            command.Parameters.AddWithValue("$company", (object?)record.FreeCompanyId?.ToString() ?? DBNull.Value);
            command.Parameters.AddWithValue("$submarine", (object?)record.SubmarineId?.ToString() ?? DBNull.Value);
            command.Parameters.AddWithValue("$date", record.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$created", record.CreatedAt.ToString("o", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$note", record.Note);
            command.ExecuteNonQuery();
        }

        foreach (LootItem item in record.Items)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                """
                INSERT INTO loot_items (record_id, item_id, item_name, quantity, is_high_quality, unit_price, is_unknown)
                VALUES ($record, $item, $name, $quantity, $hq, $price, $unknown);
                """;
            command.Parameters.AddWithValue("$record", record.Id.ToString());
            command.Parameters.AddWithValue("$item", item.ItemId);
            command.Parameters.AddWithValue("$name", item.ItemName);
            command.Parameters.AddWithValue("$quantity", item.Quantity);
            command.Parameters.AddWithValue("$hq", item.IsHighQuality ? 1 : 0);
            command.Parameters.AddWithValue("$price", item.UnitPrice);
            command.Parameters.AddWithValue("$unknown", item.IsUnknown ? 1 : 0);
            command.ExecuteNonQuery();
        }
    }

    /// <inheritdoc />
    public Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM loot_records WHERE character_id = $id;";
        command.Parameters.AddWithValue("$id", characterId.ToString());
        return Task.FromResult(Convert.ToInt32(command.ExecuteScalar()));
    }

    public Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM loot_records WHERE submarine_id = $submarine;";
        command.Parameters.AddWithValue("$submarine", submarineId.ToString());
        return Task.FromResult(Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture));
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM loot_records WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private static LootRecord? LoadRecord(SqliteConnection connection, Guid id)
    {
        LootRecord? record = null;
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT character_id, free_company_id, submarine_id, date, created_at, note
                  FROM loot_records
                 WHERE id = $id;
                """;
            command.Parameters.AddWithValue("$id", id.ToString());
            using SqliteDataReader reader = command.ExecuteReader();
            if (reader.Read())
            {
                record = new LootRecord
                {
                    Id = id,
                    CharacterId = Guid.Parse(reader.GetString(0)),
                    FreeCompanyId = reader.IsDBNull(1) ? null : Guid.Parse(reader.GetString(1)),
                    SubmarineId = reader.IsDBNull(2) ? null : Guid.Parse(reader.GetString(2)),
                    Date = DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    CreatedAt = DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
                    Note = reader.GetString(5),
                };
            }
        }

        if (record is null)
            return null;

        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT item_id, item_name, quantity, is_high_quality, unit_price, is_unknown
                  FROM loot_items
                 WHERE record_id = $record
                 ORDER BY id;
                """;
            command.Parameters.AddWithValue("$record", id.ToString());
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                record.Items.Add(new LootItem
                {
                    ItemId = (uint)reader.GetInt64(0),
                    ItemName = reader.GetString(1),
                    Quantity = reader.GetInt32(2),
                    IsHighQuality = reader.GetInt64(3) != 0,
                    UnitPrice = reader.GetInt64(4),
                    IsUnknown = reader.GetInt64(5) != 0,
                });
            }
        }

        return record;
    }
}
