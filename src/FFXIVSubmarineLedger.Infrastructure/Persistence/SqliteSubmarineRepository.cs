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
            SELECT id, character_id, name, created_at, sort_order, is_counted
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
                IsCounted = reader.GetInt32(5) != 0,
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
            SELECT id, character_id, name, created_at, sort_order, is_counted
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
            SortOrder = reader.GetInt32(4),
            IsCounted = reader.GetInt32(5) != 0,
        });
    }

    public Task SetCountedAsync(Guid id, bool counted, CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "UPDATE submarines SET is_counted = $counted WHERE id = $id;";
        command.Parameters.AddWithValue("$counted", counted ? 1 : 0);
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();

        return Task.CompletedTask;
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

        // Step 1: move everything to temp names unique inside the transaction, freeing all target
        // names. Writing final names directly collides for swaps (A->B, B->A) and rotations.
        foreach (SubmarineRename rename in renames)
            SetName(connection, transaction, rename.Id, "__tmp-" + rename.Id.ToString("N"));

        // Step 2: set the final names. Temp names exist only inside the transaction.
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

    /// <summary>
    /// Save the whole roster card in one transaction. Write order mirrors RosterEditor's
    /// validation logic: delete first (free the slots), rename (temp name then final, so
    /// swaps never hit the unique index), then create.
    /// All statements are explicit SQL and the character row update lives here too — splitting
    /// across repositories would give up whole-card atomicity.
    /// </summary>
    public Task AddRosterAsync(
        Character character,
        IReadOnlyList<Submarine> submarines,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(submarines);

        using SqliteConnection connection = database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        try
        {
            SqliteCharacterRepository.Insert(connection, transaction, character);

            for (int index = 0; index < submarines.Count; index++)
            {
                Submarine submarine = submarines[index];
                using SqliteCommand command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText =
                    """
                    INSERT INTO submarines (id, character_id, name, created_at, sort_order)
                    VALUES ($id, $character, $name, $created, $sort);
                    """;
                command.Parameters.AddWithValue("$id", submarine.Id.ToString());
                command.Parameters.AddWithValue("$character", submarine.CharacterId.ToString());
                command.Parameters.AddWithValue("$name", submarine.Name);
                command.Parameters.AddWithValue(
                    "$created", submarine.CreatedAt.ToString("o", CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$sort", index);
                command.ExecuteNonQuery();
            }

            transaction.Commit();
            return Task.CompletedTask;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public Task SaveRosterAsync(
        Character character,
        bool updateCharacter,
        IReadOnlyList<Guid> deletions,
        IReadOnlyList<SubmarineRename> renames,
        IReadOnlyList<Submarine> additions,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(deletions);
        ArgumentNullException.ThrowIfNull(renames);
        ArgumentNullException.ThrowIfNull(additions);

        using SqliteConnection connection = database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        try
        {
            if (updateCharacter)
            {
                using SqliteCommand command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText =
                    """
                    UPDATE characters
                       SET name = $name, world = $world, free_company_name = $freeCompany,
                           free_company_tag = $freeCompanyTag,
                           house_name = $houseName, house_district = $district,
                           house_ward = $ward, house_plot = $plot,
                           apartment_name = $apartmentName, apartment_district = $apartmentDistrict,
                           apartment_ward = $apartmentWard, apartment_room = $apartmentRoom
                     WHERE id = $id;
                    """;
                command.Parameters.AddWithValue("$id", character.Id.ToString());
                command.Parameters.AddWithValue("$name", character.Name);
                command.Parameters.AddWithValue("$world", character.World);
                command.Parameters.AddWithValue("$freeCompany", character.FreeCompanyName);
                command.Parameters.AddWithValue("$houseName", character.HouseName);
                command.Parameters.AddWithValue("$district", character.HouseDistrict);
                command.Parameters.AddWithValue("$ward", character.HouseWard);
                command.Parameters.AddWithValue("$plot", character.HousePlot);
                command.Parameters.AddWithValue("$apartmentName", character.ApartmentName);
                command.Parameters.AddWithValue("$apartmentDistrict", character.ApartmentDistrict);
                command.Parameters.AddWithValue("$apartmentWard", character.ApartmentWard);
                command.Parameters.AddWithValue("$apartmentRoom", character.ApartmentRoom);
                command.Parameters.AddWithValue("$freeCompanyTag", character.FreeCompanyTag);
                command.ExecuteNonQuery();
            }

            foreach (Guid id in deletions)
            {
                using SqliteCommand command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "DELETE FROM submarines WHERE id = $id;";
                command.Parameters.AddWithValue("$id", id.ToString());
                command.ExecuteNonQuery();
            }

                    // Move everything to temp names first, freeing all target names inside the transaction.
            foreach (SubmarineRename rename in renames)
                SetName(connection, transaction, rename.Id, "__tmp-" + rename.Id.ToString("N"));

            foreach (SubmarineRename rename in renames)
                SetName(connection, transaction, rename.Id, rename.Name);

            foreach (Submarine addition in additions)
            {
                using SqliteCommand command = connection.CreateCommand();
                command.Transaction = transaction;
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
                command.Parameters.AddWithValue("$id", addition.Id.ToString());
                command.Parameters.AddWithValue("$character", addition.CharacterId.ToString());
                command.Parameters.AddWithValue("$name", addition.Name);
                command.Parameters.AddWithValue(
                    "$created", addition.CreatedAt.ToString("o", CultureInfo.InvariantCulture));
                command.ExecuteNonQuery();
            }

            transaction.Commit();
            return Task.CompletedTask;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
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
