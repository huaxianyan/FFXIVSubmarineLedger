namespace FFXIVSubmarineLedger.Domain.Characters;

/// <summary>
/// Free company. Submarines belong to a free company; loot resolves through
/// company to character. Exists so records can keep the company even when the
/// owning character row is being edited.
/// </summary>
public sealed class FreeCompany
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public Guid CharacterId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
}
