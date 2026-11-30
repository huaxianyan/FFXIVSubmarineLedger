using Avalonia.Skia;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

[assembly: AvaloniaTestApplication(typeof(FFXIVSubmarineLedger.Desktop.Tests.TestAppBuilder))]

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>Minimal app for headless tests. Deliberately not the real App: that would open the database and read settings.</summary>
public sealed class TestApplication : Avalonia.Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApplication>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia();
}
