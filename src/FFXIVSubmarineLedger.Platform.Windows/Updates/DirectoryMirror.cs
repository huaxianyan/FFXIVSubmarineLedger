using System.IO;

namespace FFXIVSubmarineLedger.Platform.Windows.Updates;

/// <summary>
/// 目录复制与删除，供更新器使用。单独拆出来是因为它是「更新会不会把程序弄坏」的关键一步：
/// 覆盖时保留目标目录里多出来的文件（用户自己放的东西、旧版本残留），只动两边都有的路径。
/// </summary>
public static class DirectoryMirror
{
    /// <summary>
    /// 把 <paramref name="source" /> 的内容复制进 <paramref name="destination" />。
    /// <paramref name="overwrite" /> 为 false 时遇到已存在的文件会抛异常。
    /// <paramref name="skipDirectoryNames" /> 里的目录整棵跳过、进都不进——旧版本留下的
    /// `.update-backup` 残留可能嵌套几百层，一进就撞路径长度上限，备份直接失败。
    /// </summary>
    public static void Copy(
        string source,
        string destination,
        bool overwrite = false,
        IReadOnlyCollection<string>? skipDirectoryNames = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        // 目标落在源里面会边复制边枚举自己，永远复制不完（备份到安装目录内部就踩过这个）。
        string sourceFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        string destinationFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));

        if (destinationFull.StartsWith(sourceFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"目标目录不能放在源目录里面：{sourceFull} -> {destinationFull}");
        }

        Directory.CreateDirectory(destination);
        CopyInto(source, destination, overwrite, skipDirectoryNames);
    }

    private static void CopyInto(
        string source,
        string destination,
        bool overwrite,
        IReadOnlyCollection<string>? skipDirectoryNames)
    {
        foreach (string file in Directory.EnumerateFiles(source))
        {
            if (IsSkipped(Path.GetFileName(file), skipDirectoryNames))
                continue;

            CopyFile(file, Path.Combine(destination, Path.GetFileName(file)), overwrite);
        }

        foreach (string directory in Directory.EnumerateDirectories(source))
        {
            string name = Path.GetFileName(directory);
            if (IsSkipped(name, skipDirectoryNames))
                continue;

            string target = Path.Combine(destination, name);
            Directory.CreateDirectory(target);
            CopyInto(directory, target, overwrite, skipDirectoryNames);
        }
    }

    private static bool IsSkipped(string name, IReadOnlyCollection<string>? skipDirectoryNames) =>
        skipDirectoryNames is { Count: > 0 }
        && skipDirectoryNames.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>删掉整个目录，顺手清掉只读属性——带只读属性的 dll 直接删会失败。</summary>
    public static void Delete(string path)
    {
        if (!Directory.Exists(path))
            return;

        string root = AsLongPath(path);

        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // 清不掉就让删除去报错，至少错误来自真正的那一步。
            }
        }

        Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// 加长路径前缀。旧版本 bug 留下的 `.update-backup` 嵌套几百层，
    /// 普通 260 字符上限根本删不掉，而这些机器上未必开了长路径支持。
    /// </summary>
    private static string AsLongPath(string path)
    {
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
            return path;

        string full = Path.GetFullPath(path);
        return full.StartsWith(@"\\", StringComparison.Ordinal)
            ? @"\\?\UNC\" + full[2..]
            : @"\\?\" + full;
    }

    /// <summary>
    /// 单个文件复制带重试：杀毒软件刚扫完的文件会短暂占着句柄，
    /// 一次失败就整批回滚太冤了。
    /// </summary>
    private static void CopyFile(string source, string destination, bool overwrite)
    {
        Exception? last = null;

        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                File.Copy(source, destination, overwrite);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                last = exception;
                Thread.Sleep(200);
            }
        }

        throw last!;
    }
}
