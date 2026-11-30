using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>Tests switching the display language must run serially; <c>Loc</c> is a process-wide singleton.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LocalizationCollection
{
    public const string Name = "显示语言";
}
