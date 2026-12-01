namespace FFXIVSubmarineLedger.Application.Records;

/// <remarks>
/// Only for a character with no submarines at all. Creating one whenever the name did not match
/// used to leave user-registered names and in-game defaults side by side, growing eight submarines
/// under a character that only has four slots, with no way to edit or remove the extras.
/// </remarks>
public static class SubmarineRegistration
{
    public static bool ShouldCreate(IReadOnlyList<string> ownedNames) => ownedNames.Count == 0;
}
