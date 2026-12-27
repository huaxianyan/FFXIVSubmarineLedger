using Avalonia.Skia;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;

[assembly: AvaloniaTestApplication(typeof(FFXIVSubmarineLedger.Desktop.Tests.TestAppBuilder))]

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>Minimal app for headless tests. Deliberately not the real App: that would open the database and read settings.</summary>
public sealed class TestApplication : Avalonia.Application
{
    public override void Initialize()
    {
        var fluent = new FluentTheme();
        fluent.Palettes.Add(ThemeVariant.Light, new ColorPaletteResources
        {
            Accent = Color.Parse("#3C7A5E"),
            RegionColor = Color.Parse("#F8F5EE"),
            AltHigh = Color.Parse("#FCFAF4"),
            AltLow = Color.Parse("#FCFAF4"),
            AltMedium = Color.Parse("#FCFAF4"),
            AltMediumHigh = Color.Parse("#FCFAF4"),
            AltMediumLow = Color.Parse("#FCFAF4"),
            BaseHigh = Color.Parse("#211F1B"),
            BaseLow = Color.Parse("#F1ECE1"),
            BaseMedium = Color.Parse("#7A7263"),
            BaseMediumHigh = Color.Parse("#4A4436"),
            BaseMediumLow = Color.Parse("#6B6456"),
            ChromeAltLow = Color.Parse("#F8F5EE"),
            ChromeBlackHigh = Color.Parse("#211F1B"),
            ChromeBlackLow = Color.Parse("#DED5C4"),
            ChromeBlackMedium = Color.Parse("#211F1B"),
            ChromeBlackMediumLow = Color.Parse("#7A7263"),
            ChromeDisabledHigh = Color.Parse("#E6DFD2"),
            ChromeDisabledLow = Color.Parse("#A79E8C"),
            ChromeGray = Color.Parse("#9A917F"),
            ChromeHigh = Color.Parse("#DED5C4"),
            ChromeLow = Color.Parse("#F1ECE1"),
            ChromeMedium = Color.Parse("#F4EFE4"),
            ChromeMediumLow = Color.Parse("#EFE8DB"),
            ListLow = Color.Parse("#143A3428"),
            ListMedium = Color.Parse("#263A3428"),
        });
        Styles.Add(fluent);
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://FFXIVSubmarineLedger/"))
        {
            Source = new Uri("avares://FFXIVSubmarineLedger/Styles/LedgerTheme.axaml"),
        });
        Styles.Add(new StyleInclude(new Uri("avares://FFXIVSubmarineLedger/"))
        {
            Source = new Uri("avares://FFXIVSubmarineLedger/Styles/LedgerStyles.axaml"),
        });
    }
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApplication>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia();
}
