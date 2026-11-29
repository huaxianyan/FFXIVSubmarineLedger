using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <summary>下载进度。总大小未知时为 null，界面退化成「已下载多少」。</summary>
public sealed record UpdateDownloadProgress(long Downloaded, long? Total);

/// <summary>下载、校验、解压完、可以交给更新器的新版本。</summary>
/// <param name="PackageDirectory">解压出来的完整程序目录。</param>
/// <param name="ExecutablePath">包里的主程序，更新器会先把它跑起来替换旧目录。</param>
public sealed record PreparedUpdate(string Version, string TagName, string PackageDirectory, string ExecutablePath);

/// <summary>
/// 把 Release 里的 zip 变成可以替换的目录。
///
/// 校验做三层：下载时流式算 SHA-256 跟发布页的 .sha256 比对；解压时逐条拒绝越界路径
/// 和超大文件；解压完确认主程序真的在里面。少一层都可能把半截包写进程序目录。
/// </summary>
public static class UpdatePackage
{
    /// <summary>
    /// 发布产物名：<c>FFXIVSubmarineLedger-&lt;版本&gt;.zip</c>。跟 <c>tools/publish.ps1</c> 必须一致，
    /// 改名就两头一起改。带版本号是发布规范要求的：下载到本地才不会互相覆盖。
    /// </summary>
    public static string ArchiveName(Version version) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"FFXIVSubmarineLedger-{version}.zip");

    public const string ExecutableName = "FFXIVSubmarineLedger.exe";

    /// <summary>主程序集。只校验 exe 不够，缺了它双击也起不来。</summary>
    public const string CoreAssemblyName = "FFXIVSubmarineLedger.dll";

    /// <summary>整包上限。自包含发布现在 60MB 左右，留足余量。</summary>
    public const long MaxPackageBytes = 400L * 1024 * 1024;

    private const long MaxEntryBytes = 200L * 1024 * 1024;
    private const int MaxEntries = 5000;

    public static async Task<PreparedUpdate> PrepareAsync(
        HttpClient client,
        ReleaseInfo release,
        string stagingRoot,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(release);

        if (!release.CanUpdate)
            throw new InvalidOperationException("这个发布没有更新包或校验文件，不能自动更新。");

        string expected = await DownloadChecksumAsync(client, release.ChecksumUrl!, ct).ConfigureAwait(false);

        Directory.CreateDirectory(stagingRoot);
        string archivePath = Path.Combine(stagingRoot, ArchiveName(new Version(release.Version)));

        await DownloadArchiveAsync(client, release.PackageUrl!, archivePath, progress, ct).ConfigureAwait(false);

        string actual = await HashAsync(archivePath, ct).ConfigureAwait(false);
        if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(archivePath);
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"校验不一致：发布页是 {expected}，下到的是 {actual}。"));
        }

        string packageDirectory = Path.Combine(stagingRoot, "package");
        Extract(archivePath, packageDirectory);
        File.Delete(archivePath);

        string executable = Path.Combine(packageDirectory, ExecutableName);
        if (!File.Exists(executable) || !File.Exists(Path.Combine(packageDirectory, CoreAssemblyName)))
        {
            throw new InvalidDataException("更新包里缺少主程序文件，已放弃这次更新。");
        }

        return new PreparedUpdate(release.Version, release.TagName, packageDirectory, executable);
    }

    private static async Task<string> DownloadChecksumAsync(HttpClient client, string url, CancellationToken ct)
    {
        string text = await client.GetStringAsync(url, ct).ConfigureAwait(false);

        // 不认「第一个词就是哈希」：发布脚本早先写成 `SHA-256  <哈希>  <文件名>`，
        // 第一个词是算法名，取第一个词就会把 `SHA-256` 当成哈希。
        // 直接找第一个 64 位十六进制，两种写法都读得出来。
        string token = text
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(x => x.Length == 64 && x.All(Uri.IsHexDigit)) ?? string.Empty;

        if (token.Length != 64)
            throw new InvalidDataException("校验文件读不懂，已放弃这次更新。");

        return token;
    }

    private static async Task DownloadArchiveAsync(
        HttpClient client,
        string url,
        string destination,
        IProgress<UpdateDownloadProgress>? progress,
        CancellationToken ct)
    {
        using HttpResponseMessage response = await client
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long? total = response.Content.Headers.ContentLength;
        if (total > MaxPackageBytes)
            throw new InvalidDataException("更新包比预期大太多，已放弃这次更新。");

        await using Stream source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using FileStream target = new(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

        byte[] buffer = new byte[81920];
        long downloaded = 0;
        int read;

        while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            downloaded += read;
            if (downloaded > MaxPackageBytes)
                throw new InvalidDataException("更新包比预期大太多，已放弃这次更新。");

            await target.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            progress?.Report(new UpdateDownloadProgress(downloaded, total));
        }
    }

    private static async Task<string> HashAsync(string path, CancellationToken ct)
    {
        await using FileStream stream = File.OpenRead(path);
        byte[] hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// 解压。不用 <see cref="ZipFile.ExtractToDirectory(string, string)" /> 是因为要先看一遍清单：
    /// 越界路径、重复条目、超大文件都要在落盘之前拒掉。
    /// </summary>
    private static void Extract(string archivePath, string destination)
    {
        Directory.CreateDirectory(destination);
        string root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;

        using ZipArchive archive = ZipFile.OpenRead(archivePath);

        if (archive.Entries.Count > MaxEntries)
            throw new InvalidDataException("更新包里的文件数量不对，已放弃这次更新。");

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        long total = 0;

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            // 目录条目（以 / 结尾）不需要单独建，写文件时会带上父目录。
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                continue;

            string relative = entry.FullName.Replace('\\', '/');
            if (relative.Length == 0
                || Path.IsPathRooted(relative)
                || relative.Contains("..", StringComparison.Ordinal)
                || relative.Contains(':', StringComparison.Ordinal))
            {
                throw new InvalidDataException("更新包里有非法路径，已放弃这次更新。");
            }

            if (!seen.Add(relative))
                throw new InvalidDataException("更新包里有重复文件，已放弃这次更新。");

            total += entry.Length;
            if (entry.Length > MaxEntryBytes || total > MaxPackageBytes)
                throw new InvalidDataException("更新包解压后比预期大太多，已放弃这次更新。");

            string target = Path.GetFullPath(Path.Combine(destination, relative));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("更新包里有非法路径，已放弃这次更新。");

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: false);
        }
    }

    /// <summary>更新器的计划文件：告诉新版本「等谁退出、覆盖哪里」。</summary>
    public sealed record Plan(int ParentProcessId, string InstallDirectory, string PackageDirectory, string LogPath)
    {
        public static Plan Read(string path)
        {
            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<Plan>(json)
                ?? throw new InvalidDataException("更新计划读不出来。");
        }

        public void Write(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this));
    }
}
