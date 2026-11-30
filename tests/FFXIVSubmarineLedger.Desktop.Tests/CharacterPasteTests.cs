using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Character page paste: in-game copies come as "name@world", split into two fields.
/// Typing both fields by hand is tedious, and nobody should delete that @ manually.
/// </summary>
public sealed class CharacterPasteTests
{
    [Theory]
    [InlineData("Tiina Branford@Titan", "Tiina Branford", "Titan")]
    [InlineData("Tiina Branford @ Titan", "Tiina Branford", "Titan")]
    [InlineData("Tiina Branford＠Titan", "Tiina Branford", "Titan")]
    [InlineData("  Tiina Branford @Titan  ", "Tiina Branford", "Titan")]
    [InlineData("Tiina Branford", "Tiina Branford", "")]
    public void SplitsNameAndWorld(string text, string name, string world)
    {
        (string actualName, string actualWorld) = CharacterManagerViewModel.ParseCharacterText(text);

        Assert.Equal(name, actualName);
        Assert.Equal(world, actualWorld);
    }

    [Fact]
    public void TakesTheFirstNonEmptyLine()
    {
        (string name, string world) = CharacterManagerViewModel.ParseCharacterText(
            "\n   \nTiina Branford@Titan\nTiina Branford@Titan");

        Assert.Equal("Tiina Branford", name);
        Assert.Equal("Titan", world);
    }
}
