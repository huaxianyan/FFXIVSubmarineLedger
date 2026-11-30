using Xunit;

namespace FFXIVSubmarineLedger.Domain.Tests;

/// <summary>
/// Tests that switch the display language must run serially: <c>Loc</c> is a process-wide
/// singleton and parallel language switching stomps each other as random assertion failures
/// (observed in practice).
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LocalizationCollection
{
    public const string Name = "显示语言";
}
