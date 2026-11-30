using FFXIVSubmarineLedger.Application.Names;

namespace FFXIVSubmarineLedger.Domain.Tests.Records;

public sealed class NameMatcherTests
{
    // The user's real roster: one screenshot on 2026-11-22 misread the first three submarines and
// three phantom submarines each with one record appeared.
    private static readonly string[] Fleet = ["Blackberry", "Blueberry", "Cranberry", "Strawberry"];

    [Theory]
    [InlineData("Strawberrv", "Strawberry")]
    [InlineData("Blackberrvy", "Blackberry")]
    [InlineData("Blug5erry", "Blueberry")]
    public void Guess_MapsReadErrorsBackOntoTheExistingSubmarine(string read, string expected)
    {
        NameGuess guess = NameMatcher.Guess(read, Fleet);

        Assert.Equal(NameMatchKind.Corrected, guess.Kind);
        Assert.Equal(expected, guess.Name);
        Assert.Empty(guess.NearNames);
    }

    [Theory]
    [InlineData("tiina branford")]
    [InlineData("TIINA BRANFORD")]
    [InlineData("TiinaBranford")]
    [InlineData("tiina  branford")]
    public void LetterCaseAndSpacingDoNotMakeANewName(string read)
    {
        NameGuess guess = NameMatcher.Guess(read, ["Tiina Branford"]);

        Assert.Equal(NameMatchKind.Exact, guess.Kind);
        Assert.Equal("Tiina Branford", guess.Name);
    }

    [Fact]
    public void Guess_LeavesExactNamesAlone()
    {
        NameGuess guess = NameMatcher.Guess("Cranberry", Fleet);

        Assert.Equal(NameMatchKind.Exact, guess.Kind);
        Assert.Equal("Cranberry", guess.Name);
    }

    [Fact]
    public void Guess_TreatsADifferentNameAsANewSubmarine()
    {
        NameGuess guess = NameMatcher.Guess("Watermelon", Fleet);

        Assert.Equal(NameMatchKind.New, guess.Kind);
        Assert.Null(guess.Name);
    }

    [Fact]
    public void Guess_DoesNotPickWhenTwoSubmarinesAreEquallyClose()
    {
        // When two are equally close, either pick can be wrong; hand it back to a human, never silently take the first.
        NameGuess guess = NameMatcher.Guess("Sub9", ["Sub8", "Sub0"]);

        Assert.Equal(NameMatchKind.Ambiguous, guess.Kind);
        Assert.Null(guess.Name);
        Assert.Equal(["Sub0", "Sub8"], guess.NearNames);
    }

    [Fact]
    public void Guess_NeverBendsNumberedNamesOntoEachOther()
    {
        // Numbered names like "Sub1"/"Sub2" are common; one character off may be another submarine —
// candidates only, no auto-rewrite.
        NameGuess guess = NameMatcher.Guess("Sub2", ["Sub1"]);

        Assert.Equal(NameMatchKind.Ambiguous, guess.Kind);
        Assert.Null(guess.Name);
        Assert.Equal(["Sub1"], guess.NearNames);
    }

    [Fact]
    public void Guess_ReportsUnmarkedWhenTheLogCarriedNoName()
    {
        Assert.Equal(NameMatchKind.Missing, NameMatcher.Guess(null, Fleet).Kind);
        Assert.Equal(NameMatchKind.Missing, NameMatcher.Guess(string.Empty, Fleet).Kind);
    }

    [Fact]
    public void Guess_ToleratesLessOnShortNames()
    {
        // For 4-char names one character off may be another submarine (numbered naming); two off yields no candidates.
        Assert.Equal(NameMatchKind.Ambiguous, NameMatcher.Guess("Alfa", ["Alfx"]).Kind);
        Assert.Equal(NameMatchKind.New, NameMatcher.Guess("Alfa", ["Alzy"]).Kind);
    }
}
