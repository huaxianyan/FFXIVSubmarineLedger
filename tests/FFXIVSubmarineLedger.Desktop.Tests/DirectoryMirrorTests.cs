using Xunit;
using FFXIVSubmarineLedger.Platform.Windows.Updates;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// 更新器替换程序目录用的复制与删除。覆盖必须保留目标目录里多出来的文件——
/// 用户自己放在旁边的说明、旧版本残留都不该因为一次更新被删掉。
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

        // 备份目录拼进安装目录内部就是这样：边复制边枚举自己，永远复制不完。
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => DirectoryMirror.Copy(source, Path.Combine(source, ".update-backup")));

        Assert.Contains("里面", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 安装目录来自 AppContext.BaseDirectory，末尾带分隔符。备份必须落在它旁边，
    /// 不能变成「安装目录\.update-backup」——真机上就是这么卡住的。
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
    /// 暂存目录只上溯一层。多上溯一层就是整个 updates 目录，清理时会把别的暂存一起删掉。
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
    /// 带 --cleanup-update 启动的那个进程就是更新后的新版本：写启动确认、后台清理，
    /// 然后必须继续把界面打开。以前这里直接退出，用户看到的是「更新完程序自己关掉了」。
    /// </summary>
    [Fact]
    public void CleanupModeWritesTheMarkerAndContinuesIntoTheUi()
    {
        string staging = Path.Combine(_root, "staging");
        Directory.CreateDirectory(staging);

        // 用本进程的 pid：后台线程会一直在等它退出，不会把 staging 删掉，断言才稳定。
        string pid = Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        bool handled = WindowsDirectoryUpdate.TryRun(["--cleanup-update", staging, pid], out int exitCode);

        Assert.False(handled);
        Assert.Equal(0, exitCode);
        Assert.True(File.Exists(Path.Combine(staging, "started.txt")));
    }

    /// <summary>
    /// 老版本的备份 bug 会在安装目录内部留下一层层 `.update-backup`。备份时必须整棵跳过，
    /// 否则会把它一起复制过去——嵌套几百层，撞上路径长度上限，整个更新就失败了。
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
    /// 残留目录嵌套很深，路径远超 260 字符。删它得走长路径前缀，否则清理不掉。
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
