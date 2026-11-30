using System.IO;

namespace FFXIVSubmarineLedger.Platform.Windows.Updates;

/// <summary>
/// Directory copy/delete for the updater. Extracted because it is the step that decides
/// whether an update can corrupt the install: overwriting keeps files that only exist in
/// the destination (user files, old-version leftovers) and touches only shared paths.
/// </summary>
public static class DirectoryMirror
{
    /// <summary>
    /// Copy <paramref name="source" /> into <paramref name="destination" />.
    /// overwrite=false throws on existing files. Directories named in
    /// <paramref name="skipDirectoryNames" /> are not entered at all: stale
    /// `.update-backup` trees left by an old bug nest hundreds of levels deep and
    /// blow the MAX_PATH limit the moment you walk into them.
    /// </summary>
    public static void Copy(
        string source,
        string destination,
        bool overwrite = false,
        IReadOnlyCollection<string>? skipDirectoryNames = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        // A destination inside the source re-enumerates itself while copying and never
        // finishes (hit once by backing up into the install directory).
        string sourceFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        string destinationFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));

        if (destinationFull.StartsWith(sourceFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Destination cannot be inside source: {sourceFull} -> {destinationFull}");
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

    /// <summary>Delete a tree, clearing read-only bits first — read-only dlls fail to delete outright.</summary>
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
                // Let Delete report it; the error should come from the step that actually fails.
            }
        }

        Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Long-path prefix. `.update-backup` trees from the old bug nest hundreds of levels
    /// deep and exceed the 260-char limit; long-path support is not guaranteed on target machines.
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
    /// Per-file copy with retries: antivirus briefly holds handles on freshly scanned
    /// files, and a single transient failure must not roll back the whole batch.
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
