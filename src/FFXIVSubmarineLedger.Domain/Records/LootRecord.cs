namespace FFXIVSubmarineLedger.Domain.Records;

/// <summary>One voyage's loot, recorded per character.</summary>
public sealed class LootRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CharacterId { get; set; }

    public Guid? FreeCompanyId { get; set; }

    /// <summary>null for pre-submarine-tracking records that have no owner voyage.</summary>
    public Guid? SubmarineId { get; set; }

    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Now);

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;

    public string Note { get; set; } = string.Empty;

    public List<LootItem> Items { get; set; } = [];

    /// <summary>Fixed vendor prices mean no online price lookup is ever needed.</summary>
    public long TotalValue => Items.Sum(x => x.Subtotal);
}
