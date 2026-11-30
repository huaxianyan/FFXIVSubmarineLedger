namespace FFXIVSubmarineLedger.Domain.Characters;

/// <summary>A game character. Loot ultimately belongs to a character.</summary>
public sealed class Character
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string World { get; set; } = string.Empty;

    /// <summary>Inactive characters disappear from loot ownership pickers.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;

    public string DisplayName => string.IsNullOrWhiteSpace(World) ? Name : $"{Name} @ {World}";
}
