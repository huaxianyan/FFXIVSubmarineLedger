using System.Text.RegularExpressions;
using FFXIVSubmarineLedger.Application.Localization;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Every string key used in the UI must exist in every language.
/// A missing key renders the key name itself (e.g. stats.total) on screen — easier to miss than a bad translation.
/// </summary>
public sealed partial class LocalizationKeyTests
{
    [Fact]
    public void EveryKeyUsedInViewsExistsInEveryLanguage()
    {
        string views = Path.Combine(AppContext.BaseDirectory, "Views");
        Assert.True(Directory.Exists(views), $"测试缺少视图副本：{views}");

        var missing = new List<string>();

        foreach (string file in Directory.EnumerateFiles(views, "*.axaml"))
        {
            string xaml = File.ReadAllText(file);

            foreach (Match match in TrKey().Matches(xaml))
            {
                string key = match.Groups[1].Value;

                foreach ((string language, IReadOnlyCollection<string> keys) in Loc.KeySets)
                {
                    if (!keys.Contains(key))
                        missing.Add($"{Path.GetFileName(file)}: {key} 在 {language} 里没有");
                }
            }
        }

        Assert.Empty(missing);
    }

    /// <summary>
    /// Keys used via Loc.Get/Loc.Format in C# leak the same way — a mistyped key renders the key name
    /// on screen, invisible to the XAML check.
    /// </summary>
    [Fact]
    public void EveryKeyUsedInCSharpExistsInEveryLanguage()
    {
        string sourceRoot = Path.Combine(AppContext.BaseDirectory, "src");
        Assert.True(Directory.Exists(sourceRoot), $"测试缺少 Application 源码副本：{sourceRoot}");

        var missing = new List<string>();

        foreach (string file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            string code = File.ReadAllText(file);

            foreach (Match match in LocCallKey().Matches(code))
            {
                string key = match.Groups[1].Value;

                foreach ((string language, IReadOnlyCollection<string> keys) in Loc.KeySets)
                {
                    if (!keys.Contains(key))
                        missing.Add($"{Path.GetFileName(file)}: {key} 在 {language} 里没有");
                }
            }
        }

        Assert.Empty(missing);
    }

    [GeneratedRegex(@"\{loc:Tr\s+([A-Za-z0-9_.]+)\s*\}")]
    private static partial Regex TrKey();

    [GeneratedRegex(@"Loc[.](?:Get|Format)[(]""([A-Za-z0-9_.]+)""")]
    private static partial Regex LocCallKey();
}
