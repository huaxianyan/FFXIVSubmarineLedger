using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Localization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Errors;

namespace FFXIVSubmarineLedger.Application.Backup;

/// <remarks>
/// An unknown format version is rejected instead of migrated: guessing how to convert a backup
/// is how user data gets silently mangled.
/// </remarks>
public sealed class BackupService(IBackupStore store)
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public async Task<BackupSummary> ExportAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        BackupDocument document = await store.ExportAsync(ct).ConfigureAwait(false);

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        await using FileStream stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, document, SerializerOptions, ct).ConfigureAwait(false);

        return Summarize(document);
    }

    /// <remarks>
    /// Replaces all data at once. An invalid file, an unsupported version, or a record pointing at
    /// a missing character leaves the existing data untouched.
    /// </remarks>
    public async Task<BackupSummary> ImportAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
            throw new ValidationException(Loc.Format("validation.backupMissing", path));

        BackupDocument? document;
        try
        {
            await using FileStream stream = File.OpenRead(path);
            document = await JsonSerializer
                .DeserializeAsync<BackupDocument>(stream, SerializerOptions, ct)
                .ConfigureAwait(false);
        }
        catch (JsonException)
        {
            throw new ValidationException(Loc.Get("validation.backupInvalid"));
        }

        if (document is null)
            throw new ValidationException(Loc.Get("validation.backupEmpty"));

        if (document.Version != BackupDocument.CurrentVersion)
            throw new ValidationException(Loc.Format("validation.backupVersion", document.Version, BackupDocument.CurrentVersion));

        HashSet<Guid> characterIds = [.. document.Characters.Select(x => x.Id)];
        Guid? orphan = document.Records
            .Where(x => !characterIds.Contains(x.CharacterId))
            .Select(x => (Guid?)x.CharacterId)
            .FirstOrDefault();

        if (orphan is not null)
            throw new ValidationException(Loc.Format("validation.backupOrphanCharacter", orphan));

        HashSet<Guid> submarineIds = [.. document.Submarines.Select(x => x.Id)];
        Guid? orphanSubmarine = document.Records
            .Where(x => x.SubmarineId is { } id && !submarineIds.Contains(id))
            .Select(x => x.SubmarineId)
            .FirstOrDefault();

        if (orphanSubmarine is not null)
            throw new ValidationException(Loc.Format("validation.backupOrphanSubmarine", orphanSubmarine));

        // The schema has no foreign key here, so an orphan would be invisible in the character list.
        Guid? orphanSubmarineOwner = document.Submarines
            .Where(x => !characterIds.Contains(x.CharacterId))
            .Select(x => (Guid?)x.CharacterId)
            .FirstOrDefault();

        if (orphanSubmarineOwner is not null)
            throw new ValidationException(Loc.Format("validation.backupOrphanCharacter", orphanSubmarineOwner));

        Guid? orphanCompany = document.FreeCompanies
            .Where(x => !characterIds.Contains(x.CharacterId))
            .Select(x => (Guid?)x.CharacterId)
            .FirstOrDefault();

        if (orphanCompany is not null)
            throw new ValidationException(Loc.Format("validation.backupOrphanCharacter", orphanCompany));

        foreach (BackupCharacter character in document.Characters)
        {
            _ = new CharacterProfile(
                character.FreeCompanyName ?? string.Empty,
                character.HouseName ?? string.Empty,
                character.HouseDistrict ?? string.Empty,
                character.HouseWard ?? 0,
                character.HousePlot ?? 0,
                character.ApartmentName ?? string.Empty,
                character.ApartmentDistrict ?? string.Empty,
                character.ApartmentWard ?? 0,
                character.ApartmentRoom ?? 0,
                character.FreeCompanyTag ?? string.Empty).Normalized();
        }

        await store.ImportAsync(document, ct).ConfigureAwait(false);

        return Summarize(document);
    }

    private static BackupSummary Summarize(BackupDocument document) => new(
        document.Characters.Count,
        document.FreeCompanies.Count,
        document.Submarines.Count,
        document.Records.Count,
        document.Records.Sum(x => x.Items.Count));
}
