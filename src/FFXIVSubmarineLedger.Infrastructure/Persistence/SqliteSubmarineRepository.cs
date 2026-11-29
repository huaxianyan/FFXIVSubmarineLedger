using System.Globalization;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Domain.Characters;
using Microsoft.Data.Sqlite;

namespace FFXIVSubmarineLedger.Infrastructure.Persistence;

public sealed class SqliteSubmarineRepository(SqliteDatabase database) : ISubmarineRepository
{
    public Task<IReadOnlyList<Submarine>> ListAsync(Guid? characterId = null, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
            """
            SELECT id, character_id, name, created_at, sort_order
              FROM submarines
             WHERE $character IS NULL OR character_id = $character
             ORDER BY sort_order, name;
            """;
        command.Parameters.AddWithValue("$character", characterId is { } id ? id.ToString() : DBNull.Value);

        var result = new List<Submarine>();
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Submarine
            {
                Id = Guid.Parse(reader.GetString(0)),
                CharacterId = Guid.Parse(reader.GetString(1)),
                Name = reader.GetString(2),
                CreatedAt = DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                SortOrder = reader.GetInt32(4),
            });
        }

        return Task.FromResult<IReadOnlyList<Submarine>>(result);
    }

    public Task<Submarine?> FindByNameAsync(Guid characterId, string name, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
            """
            SELECT id, character_id, name, created_at
              FROM submarines
             WHERE character_id = $character AND name = $name;
            """;
        command.Parameters.AddWithValue("$character", characterId.ToString());
        command.Parameters.AddWithValue("$name", name);

        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
            return Task.FromResult<Submarine?>(null);

        return Task.FromResult<Submarine?>(new Submarine
        {
            Id = Guid.Parse(reader.GetString(0)),
            CharacterId = Guid.Parse(reader.GetString(1)),
            Name = reader.GetString(2),
            CreatedAt = DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
        });
    }

    public Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(orderedIds);

        if (orderedIds.Count == 0)
            return Task.CompletedTask;

        using SqliteConnection connection = database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        for (int index = 0; index < orderedIds.Count; index++)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE submarines SET sort_order = $order WHERE id = $id;";
            command.Parameters.AddWithValue("$order", index);
            command.Parameters.AddWithValue("$id", orderedIds[index].ToString());
            command.ExecuteNonQuery();
        }

        transaction.Commit();
        return Task.CompletedTask;
    }

    public Task RenameAsync(IReadOnlyList<SubmarineRename> renames, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(renames);

        if (renames.Count == 0)
            return Task.CompletedTask;

        using SqliteConnection connection = database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        // 第一步：全部先挪到事务内唯一的临时名，把所有目标名字腾出来。
        // 互换（A→B、B→A）和轮换（A→B、B→C、C→A）直接写最终名都会撞上另一艘。
        foreach (SubmarineRename rename in renames)
            SetName(connection, transaction, rename.Id, "__tmp-" + rename.Id.ToString("N"));

        // 第二步：改成最终名字。临时名只在事务里存在，外面看不到。
        foreach (SubmarineRename rename in renames)
            SetName(connection, transaction, rename.Id, rename.Name);

        transaction.Commit();
        return Task.CompletedTask;
    }

    private static void SetName(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid id,
        string name)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE submarines SET name = $name WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$name", name);
        command.ExecuteNonQuery();
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM submarines WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Submarine submarine, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(submarine);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "UPDATE submarines SET name = $name WHERE id = $id;";
        command.Parameters.AddWithValue("$id", submarine.Id.ToString());
        command.Parameters.AddWithValue("$name", submarine.Name);
        command.ExecuteNonQuery();

        return Task.CompletedTask;
    }

    public Task AddAsync(Submarine submarine, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(submarine);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
            """
            INSERT INTO submarines (id, character_id, name, created_at, sort_order)
            VALUES (
                $id,
                $character,
                $name,
                $created,
                (SELECT COALESCE(MAX(sort_order), -1) + 1 FROM submarines WHERE character_id = $character)
            );
            """;
        command.Parameters.AddWithValue("$id", submarine.Id.ToString());
        command.Parameters.AddWithValue("$character", submarine.CharacterId.ToString());
        command.Parameters.AddWithValue("$name", submarine.Name);
        command.Parameters.AddWithValue("$created", submarine.CreatedAt.ToString("o", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();

        return Task.CompletedTask;
    }
}
