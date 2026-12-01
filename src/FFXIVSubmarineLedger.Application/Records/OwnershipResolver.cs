using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Names;

namespace FFXIVSubmarineLedger.Application.Records;

/// <summary>A character loot can be attributed to.</summary>
/// <param name="Id">Character id.</param>
/// <param name="Name">Character name exactly as it appears in the log line.</param>
/// <param name="World">World name, may be empty.</param>
public sealed record CharacterRef(Guid Id, string Name, string World)
{
    /// <summary>"Name @ World", matching the character manager.</summary>
    public string Label => World.Length == 0 ? Name : $"{Name} @ {World}";
}

/// <summary>Who owns a loot line and which submarine. Empty fields demand a human decision — no defaults, no guessing.</summary>
/// <param name="Character">Matched character; null when unrecognized.</param>
/// <param name="CharacterNote">Hint when the character name needs a human (misread, unknown, same name different world).</param>
/// <param name="SubmarineName">Matched submarine; null when unread or unmatched.</param>
/// <param name="SubmarineNote">Hint when the submarine name needs a human.</param>
public sealed record Ownership(
    CharacterRef? Character,
    string CharacterNote,
    string? SubmarineName,
    string SubmarineNote);

/// <remarks>
/// Neither step may default. An unresolved character books the whole batch under someone else;
/// an unresolved submarine creates a phantom (a real Strawberry misread as Strawberrv did exactly
/// that). A name is only rewritten when exactly one candidate is close enough; anything ambiguous
/// is left blank with candidates for the user to pick. Submarine names are unique per character,
/// so the character has to resolve first.
/// </remarks>
public sealed class OwnershipResolver
{
    private readonly IReadOnlyList<CharacterRef> _characters;
    private readonly IReadOnlyDictionary<Guid, IReadOnlyList<string>> _submarines;

    public OwnershipResolver(
        IReadOnlyList<CharacterRef> characters,
        IEnumerable<(Guid CharacterId, string Name)> submarines)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(submarines);

        _characters = characters;

        _submarines = submarines
            .Where(x => x.Name.Length > 0)
            .GroupBy(x => x.CharacterId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)[.. group.Select(x => x.Name).Order(StringComparer.Ordinal)]);
    }

    /// <summary>Characters available for attribution.</summary>
    public IReadOnlyList<CharacterRef> Characters => _characters;

    /// <summary>Submarine names of one character, sorted by name.</summary>
    public IReadOnlyList<string> SubmarinesOf(Guid characterId) =>
        _submarines.GetValueOrDefault(characterId, []);

    public Ownership Resolve(string? characterName, string? submarineName)
    {
        (CharacterRef? character, string characterNote) = ResolveCharacter(characterName);
        (string? submarine, string submarineNote) = ResolveSubmarine(submarineName, character);
        return new Ownership(character, characterNote, submarine, submarineNote);
    }

    private (CharacterRef? Character, string Note) ResolveCharacter(string? read)
    {
        NameGuess guess = NameMatcher.Guess(read, [.. _characters.Select(x => x.Name)]);

        switch (guess.Kind)
        {
            case NameMatchKind.Missing:
                return (null, string.Empty);

            case NameMatchKind.Exact:
            case NameMatchKind.Corrected:
            {
                List<CharacterRef> hits = [.. _characters.Where(x => x.Name == guess.Name)];

                // Same name on different worlds: the log carries the name only, so they are indistinguishable.
                if (hits.Count != 1)
                    return (null, Loc.Format("records.characterAmbiguous", read!, Labels(hits)));

                return guess.Kind == NameMatchKind.Corrected
                    ? (hits[0], Loc.Format("records.characterCorrected", read!, hits[0].Label))
                    : (hits[0], string.Empty);
            }

            case NameMatchKind.Ambiguous:
                return (null, Loc.Format(
                    "records.characterAmbiguous",
                    read!,
                    Labels([.. _characters.Where(x => guess.NearNames.Contains(x.Name))])));

            default:
                return (null, Loc.Format("records.characterUnknown", read!));
        }
    }

    private (string? Name, string Note) ResolveSubmarine(string? read, CharacterRef? character)
    {
        if (string.IsNullOrEmpty(read) || character is null)
            return (null, string.Empty);

        NameGuess guess = NameMatcher.Guess(read, SubmarinesOf(character.Id));

        return guess.Kind switch
        {
            NameMatchKind.Exact => (guess.Name, string.Empty),
            NameMatchKind.Corrected => (guess.Name, Loc.Format("records.subCorrected", read, guess.Name!)),
            NameMatchKind.Ambiguous => (null, Loc.Format("records.subAmbiguous", read, string.Join(" / ", guess.NearNames))),
            _ => (read, string.Empty),
        };
    }

    private static string Labels(IReadOnlyList<CharacterRef> characters) =>
        characters.Count == 0 ? string.Empty : string.Join(" / ", characters.Select(x => x.Label));
}
