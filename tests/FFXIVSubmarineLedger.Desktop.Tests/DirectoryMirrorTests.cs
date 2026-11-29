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
