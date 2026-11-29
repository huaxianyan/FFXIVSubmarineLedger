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
    /// </summary>
    public static void Copy(string source, string destination, bool overwrite = false)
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

        foreach (string directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(destination, Path.GetRelativePath(source, directory));
            Directory.CreateDirectory(target);
        }

        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(destination, Path.GetRelativePath(source, file));
            CopyFile(file, target, overwrite);
        }
    }

    /// <summary>删掉整个目录，顺手清掉只读属性——带只读属性的 dll 直接删会失败。</summary>
    public static void Delete(string path)
    {
        if (!Directory.Exists(path))
            return;

        foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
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

        Directory.Delete(path, recursive: true);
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
