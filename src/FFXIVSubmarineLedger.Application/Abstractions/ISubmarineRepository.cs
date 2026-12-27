using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Application.Abstractions;

public interface ISubmarineRepository
{
    Task<IReadOnlyList<Submarine>> ListAsync(Guid? characterId = null, CancellationToken ct = default);

    Task<Submarine?> FindByNameAsync(Guid characterId, string name, CancellationToken ct = default);

    Task AddAsync(Submarine submarine, CancellationToken ct = default);

    /// <summary>Create a character and its new submarines in one transaction.</summary>
    Task AddRosterAsync(Character character, IReadOnlyList<Submarine> submarines, CancellationToken ct = default);

    /// <summary>Rename an existing submarine (synced after the player renames it in game).</summary>
    Task UpdateAsync(Submarine submarine, CancellationToken ct = default);

    /// <summary>
    /// Include or exclude this submarine's records in statistics. Records are untouched: the flag
    /// only decides whether the aggregation reads them.
    /// </summary>
    Task SetCountedAsync(Guid id, bool counted, CancellationToken ct = default);

    /// <summary>Reorder by the given sequence; index order becomes display order.</summary>
    Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default);

    /// <summary>
    /// Save the whole roster card: character row + deletes + renames + creates, one transaction.
    /// Split writes leave half a card behind when a step fails (another process holding the DB is the usual cause).
    /// </summary>
    /// <param name="character">The character row to write; untouched when <paramref name="updateCharacter" /> is false.</param>
    Task SaveRosterAsync(
        Character character,
        bool updateCharacter,
        IReadOnlyList<Guid> deletions,
        IReadOnlyList<SubmarineRename> renames,
        IReadOnlyList<Submarine> additions,
        CancellationToken ct = default);

    /// <summary>
    /// Rename several submarines at once, all-or-nothing. Swapping two names MUST go through
    /// here: renaming one at a time collides on the unique index (character + name) the moment
    /// the first rename takes a name the other still holds.
    /// </summary>
    Task RenameAsync(IReadOnlyList<SubmarineRename> renames, CancellationToken ct = default);

    /// <summary>Delete a submarine. The caller is responsible for confirming it has no records.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
