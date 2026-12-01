using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <remarks>A null total means the server sent no length; the UI then shows bytes so far.</remarks>
public sealed record UpdateDownloadProgress(long Downloaded, long? Total);

/// <param name="ExecutablePath">The updater launches this one to replace the old directory.</param>
public sealed record PreparedUpdate(string Version, string TagName, string PackageDirectory, string ExecutablePath);

/// <remarks>
/// Three checks: SHA-256 while downloading against the published file, path-escape and size
/// checks per entry while extracting, and the core assembly must exist afterwards. Dropping any
/// one can write a half package into the install directory.
/// </remarks>
public static class UpdatePackage
{
    /// <remarks>Must match <c>tools/publish.ps1</c>; the version keeps local downloads apart.</remarks>
    public static string ArchiveName(Version version) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"FFXIVSubmarineLedger-{version}.zip");

    public const string ExecutableName = "FFXIVSubmarineLedger.exe";

    /// <remarks>Checking the exe alone is not enough: without the assembly it will not start.</remarks>
    public const string CoreAssemblyName = "FFXIVSubmarineLedger.dll";

    /// <remarks>Self-contained releases are around 60 MB now; this leaves plenty of room.</remarks>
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

        // Not "the first word is the hash": an older publish script wrote `SHA-256  <hash>  <name>`,
        // so the first word was the algorithm. Scanning for the first 64-digit hex handles both.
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

    /// <remarks>
    /// Not <see cref="ZipFile.ExtractToDirectory(string, string)" />: the entry list has to be
    /// checked first, so escapes, duplicates and oversized entries are rejected before any write.
    /// </remarks>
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
            // Directory entries (trailing slash) need no handling; writing a file creates its parent.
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

    /// <remarks>Tells the relaunched process which pid to wait on and which directory to replace.</remarks>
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
