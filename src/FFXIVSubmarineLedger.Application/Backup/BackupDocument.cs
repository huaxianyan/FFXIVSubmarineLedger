namespace FFXIVSubmarineLedger.Application.Backup;

public sealed record BackupCharacter(
    Guid Id,
    string Name,
    string World,
    bool IsActive,
    DateTimeOffset CreatedAt,
    /// <remarks>Backups predating v0.2.2 lack the profile fields; missing values mean not filled in.</remarks>
    string? FreeCompanyName = null,
    string? HouseName = null,
    string? HouseDistrict = null,
    int? HouseWard = null,
    int? HousePlot = null,
    /// <remarks>Old backups lack the apartment fields; missing values mean not filled in.</remarks>
    string? ApartmentName = null,
    string? ApartmentDistrict = null,
    int? ApartmentWard = null,
    int? ApartmentRoom = null,
    /// <remarks>Older backups lack the free company tag; missing means not filled in.</remarks>
    string? FreeCompanyTag = null);

public sealed record BackupFreeCompany(
    Guid Id,
    string Name,
    Guid CharacterId,
    DateTimeOffset CreatedAt);

public sealed record BackupSubmarine(
    Guid Id,
    Guid CharacterId,
    string Name,
    DateTimeOffset CreatedAt,
    /// <remarks>v2 backups predate this field; import treats a missing value as null.</remarks>
    int? SortOrder = null,
    /// <remarks>Backups predating v0.1.21 lack this; a missing value counts the submarine in.</remarks>
    bool? IsCounted = null);

public sealed record BackupLootItem(
    uint ItemId,
    string ItemName,
    int Quantity,
    bool IsHighQuality,
    /// <remarks>long, like <see cref="Domain.Records.LootItem.UnitPrice" />: int overflowed on large values.</remarks>
    long UnitPrice,
    bool IsUnknown);

public sealed record BackupLootRecord(
    Guid Id,
    Guid CharacterId,
    Guid? FreeCompanyId,
    Guid? SubmarineId,
    DateOnly Date,
    DateTimeOffset CreatedAt,
    string Note,
    IReadOnlyList<BackupLootItem> Items);

/// <remarks>
/// Plain-text JSON on purpose: users can read and verify it without this program, and an
/// unknown <paramref name="Version" /> is rejected rather than guessed.
/// </remarks>
public sealed record BackupDocument(
    int Version,
    DateTimeOffset ExportedAt,
    IReadOnlyList<BackupCharacter> Characters,
    IReadOnlyList<BackupFreeCompany> FreeCompanies,
    IReadOnlyList<BackupSubmarine> Submarines,
    IReadOnlyList<BackupLootRecord> Records)
{
    public const int CurrentVersion = 2;
}

public sealed record BackupSummary(int Characters, int FreeCompanies, int Submarines, int Records, int Items);
