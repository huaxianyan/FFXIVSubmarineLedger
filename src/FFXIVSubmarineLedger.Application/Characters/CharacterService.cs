using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Names;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Application.Characters;

public sealed class CharacterService(ICharacterRepository characters)
{
    public Task<IReadOnlyList<Character>> ListAsync(bool includeInactive, CancellationToken ct = default)
        => ListCoreAsync(includeInactive, ct);

    private async Task<IReadOnlyList<Character>> ListCoreAsync(bool includeInactive, CancellationToken ct)
    {
        IReadOnlyList<Character> all = await characters.ListAsync(ct).ConfigureAwait(false);
        return includeInactive
            ? all.OrderBy(x => x.CreatedAt).ToList()
            : all.Where(x => x.IsActive).OrderBy(x => x.CreatedAt).ToList();
    }

    /// <remarks>
    /// Character-only; the character page uses <see cref="RosterEditor.AddAsync" /> to register
    /// submarine names in the same save. This one is for callers that just need an empty character.
    /// </remarks>
    public async Task<Character> AddAsync(string name, string world, CancellationToken ct = default)
    {
        name = name?.Trim() ?? string.Empty;
        world = world?.Trim() ?? string.Empty;
        if (name.Length == 0)
            throw new ValidationException(Loc.Get("validation.nameRequired"));

        IReadOnlyList<Character> existing = await characters.ListAsync(ct).ConfigureAwait(false);
        // Same comparison as RosterEditor; two entry points must agree on what a duplicate is.
        if (existing.Any(x => NameMatcher.Matches(x.Name, name) && NameMatcher.Matches(x.World, world)))
            throw new ValidationException(Loc.Format("validation.duplicate", name));

        Character character = new()
        {
            Name = name,
            World = world,
        };
        await characters.AddAsync(character, ct).ConfigureAwait(false);
        return character;
    }

    public async Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        Character character = await RequireAsync(id, ct).ConfigureAwait(false);
        character.IsActive = isActive;
        await characters.UpdateAsync(character, ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await RequireAsync(id, ct).ConfigureAwait(false);
        await characters.DeleteAsync(id, ct).ConfigureAwait(false);
    }

    private async Task<Character> RequireAsync(Guid id, CancellationToken ct)
        => await characters.FindAsync(id, ct).ConfigureAwait(false)
           ?? throw new ValidationException(Loc.Get("validation.characterMissing"));
}
