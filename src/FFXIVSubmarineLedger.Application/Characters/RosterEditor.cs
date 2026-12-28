using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Names;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Application.Characters;

/// <remarks>A null <paramref name="Id" /> means a newly typed submarine that is not stored yet.</remarks>
public sealed record RosterSubmarine(Guid? Id, string Name);

/// <remarks>
/// The whole card is validated first and written in one transaction. Saving the character and then
/// each submarine separately leaves half a card behind when a later rename collides.
/// </remarks>
public sealed class RosterEditor(
    ICharacterRepository characters,
    ISubmarineRepository submarines,
    ILootRecordRepository lootRecords)
{
    /// <remarks>Registers submarine names in the same save so the log can match them before the first voyage.</remarks>
    public async Task<Character> AddAsync(
        string name,
        string world,
        IReadOnlyList<string> submarineNames,
        CharacterProfile profile,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(submarineNames);
        ArgumentNullException.ThrowIfNull(profile);

        name = name?.Trim() ?? string.Empty;
        world = world?.Trim() ?? string.Empty;
        profile = profile.Normalized();

        if (name.Length == 0)
            throw new ValidationException(Loc.Get("validation.nameRequired"));

        IReadOnlyList<Character> all = await characters.ListAsync(ct).ConfigureAwait(false);
        if (all.Any(x => SameName(x.Name, name) && SameName(x.World, world)))
            throw new ValidationException(Loc.Format("validation.duplicate", name));

        string[] taken = CheckSubmarineNames(submarineNames);

        Character character = new()
        {
            Name = name,
            World = world,
            FreeCompanyName = profile.FreeCompanyName,
            FreeCompanyTag = profile.FreeCompanyTag,
            HouseName = profile.HouseName,
            HouseDistrict = profile.HouseDistrict,
            HouseWard = profile.HouseWard,
            HousePlot = profile.HousePlot,
            ApartmentName = profile.ApartmentName,
            ApartmentDistrict = profile.ApartmentDistrict,
            ApartmentWard = profile.ApartmentWard,
            ApartmentRoom = profile.ApartmentRoom,
        };
        List<Submarine> additions =
        [
            .. taken.Select(name => new Submarine { CharacterId = character.Id, Name = name }),
        ];
        await submarines.AddRosterAsync(character, additions, ct).ConfigureAwait(false);

        return character;
    }

    public async Task SaveAsync(
        Guid characterId,
        string name,
        string world,
        IReadOnlyList<RosterSubmarine> roster,
        CharacterProfile profile,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(profile);

        profile = profile.Normalized();

        name = name?.Trim() ?? string.Empty;
        world = world?.Trim() ?? string.Empty;

        if (name.Length == 0)
            throw new ValidationException(Loc.Get("validation.nameRequired"));

        IReadOnlyList<Character> all = await characters.ListAsync(ct).ConfigureAwait(false);
        Character target = all.FirstOrDefault(x => x.Id == characterId)
            ?? throw new ValidationException(Loc.Get("validation.characterMissing"));

        // Two identical name/world pairs make ownership resolution ambiguous; block before writing.
        if (all.Any(x => x.Id != characterId && SameName(x.Name, name) && SameName(x.World, world)))
            throw new ValidationException(Loc.Format("validation.duplicate", name));

        IReadOnlyList<Submarine> existing = await submarines.ListAsync(characterId, ct).ConfigureAwait(false);

        List<Submarine> removals = [];

        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is not { } id)
                continue;

            // An existing submarine is identified by id; an id from another character would retarget it.
            Submarine submarine = existing.FirstOrDefault(x => x.Id == id)
                ?? throw new ValidationException(Loc.Get("validation.submarineMissing"));

            // Clearing the name deletes the submarine, which is the only way to clean up one created
            // by mistake. Records block the delete, otherwise statistics would keep an orphan.
            if ((item.Name?.Trim() ?? string.Empty).Length == 0)
                removals.Add(submarine);
        }

        foreach (Submarine removal in removals)
        {
            int count = await lootRecords.CountBySubmarineAsync(removal.Id, ct).ConfigureAwait(false);
            if (count > 0)
            {
                throw new ValidationException(
                    Loc.Format("validation.submarineHasRecords", removal.Name, count));
            }
        }

        CheckSubmarineNames([.. roster.Select(x => x.Name)]);

        // The view may pass a partial list; a new name must still not collide with an unlisted one.
        HashSet<Guid> listed = [.. roster.Where(x => x.Id is not null).Select(x => x.Id!.Value)];
        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is not null)
                continue;

            if (existing.Any(x => !listed.Contains(x.Id) && SameName(x.Name, item.Name)))
                throw new ValidationException(Loc.Format("validation.submarineDuplicate", item.Name.Trim()));
        }

        HashSet<Guid> removed = [.. removals.Select(x => x.Id)];

        Dictionary<Guid, string> renames = [];
        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is { } id && !removed.Contains(id))
                renames[id] = item.Name.Trim();
        }

        // Nothing is written until every check passed; the store runs one transaction so a runtime
        // failure (database locked, for instance) cannot leave half a card.
        bool characterChanged = !string.Equals(target.Name, name, StringComparison.Ordinal)
            || !string.Equals(target.World, world, StringComparison.Ordinal)
            || !string.Equals(target.FreeCompanyName, profile.FreeCompanyName, StringComparison.Ordinal)
            || !string.Equals(target.FreeCompanyTag, profile.FreeCompanyTag, StringComparison.Ordinal)
            || !string.Equals(target.HouseName, profile.HouseName, StringComparison.Ordinal)
            || !string.Equals(target.HouseDistrict, profile.HouseDistrict, StringComparison.Ordinal)
            || target.HouseWard != profile.HouseWard
            || target.HousePlot != profile.HousePlot
            || !string.Equals(target.ApartmentName, profile.ApartmentName, StringComparison.Ordinal)
            || !string.Equals(target.ApartmentDistrict, profile.ApartmentDistrict, StringComparison.Ordinal)
            || target.ApartmentWard != profile.ApartmentWard
            || target.ApartmentRoom != profile.ApartmentRoom;
        if (characterChanged)
        {
            target.Name = name;
            target.World = world;
            target.FreeCompanyName = profile.FreeCompanyName;
            target.FreeCompanyTag = profile.FreeCompanyTag;
            target.HouseName = profile.HouseName;
            target.HouseDistrict = profile.HouseDistrict;
            target.HouseWard = profile.HouseWard;
            target.HousePlot = profile.HousePlot;
            target.ApartmentName = profile.ApartmentName;
            target.ApartmentDistrict = profile.ApartmentDistrict;
            target.ApartmentWard = profile.ApartmentWard;
            target.ApartmentRoom = profile.ApartmentRoom;
        }

        // Deletions first, then renames, then additions: freed names can be reused in the same save.
        // Renames go out as one batch because swapping two names one at a time hits the unique index.
        List<SubmarineRename> pending = [];
        foreach (Submarine submarine in existing)
        {
            if (removed.Contains(submarine.Id))
                continue;

            if (!renames.TryGetValue(submarine.Id, out string? next)
                || string.Equals(next, submarine.Name, StringComparison.Ordinal))
                continue;

            pending.Add(new SubmarineRename(submarine.Id, next));
        }

        // Only additions are created here; an existing submarine may have been renamed in this save.
        List<Submarine> additions = [];
        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is not null)
                continue;

            string submarineName = item.Name.Trim();
            if (submarineName.Length == 0)
                continue;

            additions.Add(new Submarine { CharacterId = characterId, Name = submarineName });
        }

        await submarines
            .SaveRosterAsync(target, characterChanged, [.. removed], pending, additions, ct)
            .ConfigureAwait(false);
    }

    /// <remarks>Same comparison as ownership resolution.</remarks>
    private static bool SameName(string left, string right) => NameMatcher.Matches(left, right);

    /// <remarks>Blank names are skipped; the rest must be unique. Returns trimmed names in order.</remarks>
    private static string[] CheckSubmarineNames(IReadOnlyList<string> names)
    {
        List<string> result = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (string raw in names)
        {
            string submarineName = raw?.Trim() ?? string.Empty;
            if (submarineName.Length == 0)
                continue;

            if (!seen.Add(NameMatcher.NormalizeKey(submarineName)))
                throw new ValidationException(Loc.Format("validation.submarineDuplicate", submarineName));

            result.Add(submarineName);
        }

        return [.. result];
    }
}
