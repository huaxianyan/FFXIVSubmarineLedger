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

    /// <summary>Optional profile details the user fills in by hand; blank means not filled in.</summary>
    public string FreeCompanyName { get; set; } = string.Empty;

    /// <summary>Free company tag shown after the name, without the «» brackets.</summary>
    public string FreeCompanyTag { get; set; } = string.Empty;

    public string HouseName { get; set; } = string.Empty;

    /// <summary>One of <see cref="HouseDistricts" />, or empty.</summary>
    public string HouseDistrict { get; set; } = string.Empty;

    /// <summary>1-30, 0 means not filled in.</summary>
    public int HouseWard { get; set; }

    /// <summary>1-60, 0 means not filled in.</summary>
    public int HousePlot { get; set; }

    /// <summary>Optional apartment label; blank means not filled in.</summary>
    public string ApartmentName { get; set; } = string.Empty;

    /// <summary>One of <see cref="HouseDistricts" />, or empty.</summary>
    public string ApartmentDistrict { get; set; } = string.Empty;

    /// <summary>1-30, 0 means not filled in.</summary>
    public int ApartmentWard { get; set; }

    /// <summary>1-90, 0 means not filled in.</summary>
    public int ApartmentRoom { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(World) ? Name : $"{Name} @ {World}";
}
