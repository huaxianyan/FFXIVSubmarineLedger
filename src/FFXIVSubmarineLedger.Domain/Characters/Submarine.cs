namespace FFXIVSubmarineLedger.Domain.Characters;

/// <summary>
/// A submarine, owned by a character. Loot from different submarines of the same
/// character is tracked separately, and different characters may have submarines
/// with the same name — hence names are unique only within a character.
/// </summary>
public sealed class Submarine
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CharacterId { get; set; }

    /// <remarks>Taken from the log line that names the submarine.</remarks>
    public string Name { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;

    /// <summary>
    /// Player-defined display order, ascending. Unrelated to voyage order — the log
    /// carries no "which voyage number" info, so ordering is user-defined.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// Whether this submarine's records count toward statistics. A submarine still levelling
    /// returns low-value loot that drags the average down, so the player switches it off until
    /// it pays; records are kept either way, only the totals ignore them.
    /// </summary>
    public bool IsCounted { get; set; } = true;
}
