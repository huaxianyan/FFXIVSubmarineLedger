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

/// <summary>
/// 把日志行里的名字对回已登记的角色与艇。
///
/// 两件事都不能默认：角色不对回去，整批收益会记到别人头上；艇不对回去会凭空造艇
/// （实测把 Strawberry 读成 Strawberrv 就多出一艘）。所以只在唯一一个名字足够近时
/// 才改写，分不清的一律置空并给出候选，由人在确认行里选。日志里出现没登记过的名字
/// 同样置空——读歪一个字就自动新建，等于把错的当真的。
///
/// 艇名只在角色范围内唯一，所以先认角色再对艇；角色没认出来时艇也不对。
/// </summary>
public sealed class OwnershipResolver
{
    private readonly IReadOnlyList<CharacterRef> _characters;
    private readonly IReadOnlyDictionary<Guid, IReadOnlyList<string>> _submarines;

    /// <param name="characters">Active characters.</param>
    /// <param name="submarines">Submarines per character.</param>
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
