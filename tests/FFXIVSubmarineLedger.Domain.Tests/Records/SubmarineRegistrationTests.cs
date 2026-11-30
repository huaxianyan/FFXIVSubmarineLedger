using FFXIVSubmarineLedger.Application.Records;

namespace FFXIVSubmarineLedger.Domain.Tests.Records;

/// <summary>
/// The "create a submarine from the log name" decision. One wrong creation leaves an
/// uneditable, undeletable submarine under the character.
/// </summary>
public sealed class SubmarineRegistrationTests
{
    [Fact]
    public void CreatesTheFirstSubmarineOfACharacter()
    {
        Assert.True(SubmarineRegistration.ShouldCreate([]));
    }

    [Fact]
    public void DoesNotCreateASecondSetOfSubmarines()
    {
        // Submarines exist but the name matches none: player-registered names and game defaults coexist —
// exactly how a character grew 8 submarines.
        Assert.False(SubmarineRegistration.ShouldCreate(["Blackberry", "Blueberry"]));
    }
}
