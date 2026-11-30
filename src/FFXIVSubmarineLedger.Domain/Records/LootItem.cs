namespace FFXIVSubmarineLedger.Domain.Records;

/// <summary>One item line inside a loot record.</summary>
public sealed class LootItem
{
    public uint ItemId { get; set; }

    public string ItemName { get; set; } = string.Empty;

    public int Quantity { get; set; }

    /// <summary>HQ and NQ have different vendor prices; they must never be merged on save.</summary>
    public bool IsHighQuality { get; set; }

    /// <summary>Vendor sell price. Comes from the drop catalog; user-filled only for unknown items.</summary>
    public long UnitPrice { get; set; }

    /// <summary>Item absent from the catalog: user typed name and price by hand.</summary>
    public bool IsUnknown { get; set; }

    /// <summary>long, not int: totals reach hundreds of millions within a year.</summary>
    public long Subtotal => (long)Quantity * UnitPrice;
}
