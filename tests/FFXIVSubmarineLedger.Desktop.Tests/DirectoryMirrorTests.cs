using Xunit;
using FFXIVSubmarineLedger.Platform.Windows.Updates;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Copy and delete used by the updater when replacing the install directory. Overwrite must keep
/// files that only exist in the destination — user notes left alongside and old-version leftovers
/// must not vanish because of one update.
/// </summary>
public sealed class DirectoryMirrorTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "subledger-mirror-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void CopiesSubdirectoriesAndFiles()
    {
        string source = Path.Combine(_root, "source");
        string target = Path.Combine(_root, "target");

        Directory.CreateDirectory(Path.Combine(source, "tessdata"));
        File.WriteAllText(Path.Combine(source, "FFXIVSubmarineLedger.exe"), "exe");
        File.WriteAllText(Path.Combine(source, "tessdata", "jpn.traineddata"), "data");

        DirectoryMirror.Copy(source, target);

        Assert.Equal("exe", File.ReadAllText(Path.Combine(target, "FFXIVSubmarineLedger.exe")));
        Assert.Equal("data", File.ReadAllText(Path.Combine(target, "tessdata", "jpn.traineddata")));
    }

    [Fact]
    public void OverwriteKeepsFilesThatOnlyTheTargetHas()
    {
        string source = Path.Combine(_root, "source");
        string target = Path.Combine(_root, "target");

        Directory.CreateDirectory(source);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(source, "FFXIVSubmarineLedger.exe"), "new");
        File.WriteAllText(Path.Combine(target, "FFXIVSubmarineLedger.exe"), "old");
        File.WriteAllText(Path.Combine(target, "user-notes.txt"), "keep me");

        DirectoryMirror.Copy(source, target, overwrite: true);

        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "FFXIVSubmarineLedger.exe")));
        Assert.True(File.Exists(Path.Combine(target, "user-notes.txt")));
    }

    [Fact]
    public void RefusesToCopyADirectoryIntoItself()
    {
        string source = Path.Combine(_root, "app");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "a.txt"), "a");

        // Exactly what happens when the backup lands inside the install directory: copying while
// enumerating itself never finishes.
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => DirectoryMirror.Copy(source, Path.Combine(source, ".update-backup")));

        Assert.Contains("cannot be inside source", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The install path comes from AppContext.BaseDirectory with a trailing separator. The backup must
    /// sit NEXT TO it, never become a nested "install.update-backup" — a real machine deadlocked exactly this way.
    /// </summary>
    [Theory]
    [InlineData(@"C:\Tools\SubLedger")]
    [InlineData(@"C:\Tools\SubLedger\")]
    public void BackupGoesNextToTheInstallDirectory(string install)
    {
        Assert.Equal(
            Path.Combine(@"C:\Tools", "SubLedger.update-backup"),
            WindowsDirectoryUpdate.BackupPathFor(install));
    }

    /// <summary>
    /// Staging resolution climbs exactly one level. Any further is the whole updates directory, and
/// cleanup would delete other versions' staging along with it.
    /// </summary>
    [Theory]
    [InlineData(@"C:\Data\updates\abc123\package")]
    [InlineData(@"C:\Data\updates\abc123\package\")]
    public void StagingIsTheParentOfThePackageDirectory(string package)
    {
        Assert.Equal(
            Path.Combine(@"C:\Data\updates", "abc123"),
            WindowsDirectoryUpdate.StagingDirectoryFor(package));
    }

    /// <summary>
    /// The process started with --cleanup-update IS the updated new version: write the startup marker,
    /// clean up in the background, then keep opening the UI. It used to exit right here, and the user
    /// saw "update finished and the app closed itself".
    /// </summary>
    [Fact]
    public void CleanupModeWritesTheMarkerAndContinuesIntoTheUi()
    {
        string staging = Path.Combine(_root, "staging");
        Directory.CreateDirectory(staging);

        // Use this process's pid: the background thread waits for it forever, never deletes staging, and assertions stay stable.
        string pid = Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        bool handled = WindowsDirectoryUpdate.TryRun(["--cleanup-update", staging, pid], out int exitCode);

        Assert.False(handled);
        Assert.Equal(0, exitCode);
        Assert.True(File.Exists(Path.Combine(staging, "started.txt")));
    }

    /// <summary>
    /// The old backup bug left .update-backup trees nested inside the install directory. Backup must
    /// skip the whole tree, or it gets copied along — hundreds of nested levels hit the path length
    /// limit and the entire update fails.
    /// </summary>
    [Fact]
    public void BackupSkipsStaleBackupFolders()
    {
        string source = Path.Combine(_root, "install");
        Directory.CreateDirectory(Path.Combine(source, "data"));
        File.WriteAllText(Path.Combine(source, "app.exe"), "x");
        File.WriteAllText(Path.Combine(source, "data", "a.txt"), "a");

        string stale = Path.Combine(source, ".update-backup");
        Directory.CreateDirectory(stale);
        File.WriteAllText(Path.Combine(stale, "junk.txt"), "junk");

        string target = Path.Combine(_root, "backup");
        DirectoryMirror.Copy(source, target, skipDirectoryNames: [".update-backup"]);

        Assert.True(File.Exists(Path.Combine(target, "app.exe")));
        Assert.True(File.Exists(Path.Combine(target, "data", "a.txt")));
        Assert.False(Directory.Exists(Path.Combine(target, ".update-backup")));
    }

    /// <summary>
    /// The leftover tree nests deeply, way past 260 characters. Deleting it requires the long-path
/// prefix, or cleanup cannot remove it.
    /// </summary>
    [Fact]
    public void DeletesDirectoriesDeeperThanTheLegacyLimit()
    {
        string deep = Path.Combine(_root, "deep");
        for (int level = 0; level < 30; level++)
            deep = Path.Combine(deep, "level-with-a-long-name");

        Directory.CreateDirectory(deep);
        File.WriteAllText(Path.Combine(deep, "junk.txt"), "junk");
        Assert.True(deep.Length > 260);

        DirectoryMirror.Delete(Path.Combine(_root, "deep"));

        Assert.False(Directory.Exists(Path.Combine(_root, "deep")));
    }

    [Fact]
    public void RefusesToOverwriteWhenNotAsked()
    {
        string source = Path.Combine(_root, "source");
        string target = Path.Combine(_root, "target");

        Directory.CreateDirectory(source);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(source, "a.txt"), "new");
        File.WriteAllText(Path.Combine(target, "a.txt"), "old");

        Assert.ThrowsAny<Exception>(() => DirectoryMirror.Copy(source, target));
        Assert.Equal("old", File.ReadAllText(Path.Combine(target, "a.txt")));
    }

    [Fact]
    public void DeleteRemovesReadOnlyFiles()
    {
        string directory = Path.Combine(_root, "readonly");
        Directory.CreateDirectory(directory);

        string file = Path.Combine(directory, "locked.dll");
        File.WriteAllText(file, "x");
        File.SetAttributes(file, FileAttributes.ReadOnly);

        DirectoryMirror.Delete(directory);

        Assert.False(Directory.Exists(directory));
    }
}
