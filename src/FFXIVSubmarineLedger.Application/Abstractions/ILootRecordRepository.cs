using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Application.Abstractions;

public interface ILootRecordRepository
{
    Task<IReadOnlyList<LootRecord>> ListAsync(
        DateOnly? from = null,
        DateOnly? to = null,
        Guid? characterId = null,
        CancellationToken ct = default);

    Task<LootRecord?> FindAsync(Guid id, CancellationToken ct = default);

    Task AddAsync(LootRecord record, CancellationToken ct = default);

    /// <summary>
    /// Write several records in one shot, all-or-nothing. One voyage's loot splits into several
    /// records by "character + submarine"; committing them one by one leaves half a batch on
    /// failure, and "save failed but some rows landed" is the hardest mismatch to untangle.
    /// </summary>
    Task AddRangeAsync(IReadOnlyList<LootRecord> records, CancellationToken ct = default);

    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Record count under a submarine. Check before deleting, or records point at a ghost.</summary>
    Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default);

    /// <summary>Record count for a character; the delete confirmation shows what goes with it.</summary>
    Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default);
}
