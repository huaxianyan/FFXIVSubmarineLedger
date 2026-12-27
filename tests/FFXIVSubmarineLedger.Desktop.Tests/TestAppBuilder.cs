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
        fluent.Palettes.Add(ThemeVariant.Light, new ColorPaletteResources { Accent = Color.Parse("#3C7A5E") });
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
