using Avalonia.Headless.XUnit;
using FFXIVSubmarineLedger.Desktop;
using FFXIVSubmarineLedger.Domain.Settings;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// A fresh install must start: a user reported on 2026-11-28 that the very first launch popped
/// "no such table: settings". The composition root reads settings while wiring (to fix the UI
/// language) and schema creation ran after it — on an empty database that read always fails.
/// </summary>
[Collection(LocalizationCollection.Name)]
public sealed class FreshInstallTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "subledger-fresh-" + Guid.NewGuid().ToString("N"));

    [AvaloniaFact]
    public async Task Composition_StartsOnAnEmptyDataDirectory()
    {
        ApplicationComposition composition = ApplicationComposition.Create(_directory);

        // Reading settings proves the settings table exists; otherwise a SqliteException throws.
        AppSettings settings = await composition.Settings.GetAsync();

        Assert.NotNull(settings);
        Assert.True(File.Exists(composition.Database.DatabasePath), "空目录里应该建出库文件");
        Assert.True(Directory.Exists(_directory));
    }

    [AvaloniaFact]
    public async Task Composition_CanBeCreatedTwiceOnTheSameDirectory()
    {
        // The second launch takes the "table already exists" path; schema creation must be idempotent.
        ApplicationComposition.Create(_directory);
        ApplicationComposition second = ApplicationComposition.Create(_directory);

        Assert.NotNull(await second.Settings.GetAsync());
    }

    public void Dispose()
    {
        // The connection pool holds the database file; clear it or the directory cannot be deleted.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }
}
