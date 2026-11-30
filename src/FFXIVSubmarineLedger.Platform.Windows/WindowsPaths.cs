namespace FFXIVSubmarineLedger.Platform.Windows;

/// <summary>Data directory and file paths on Windows. Domain/Application never depend on these.</summary>
public static class WindowsPaths
{
    private const string DirectoryName = "FFXIVSubmarineLedger";

    // Directory name before the rename.
    private const string LegacyDirectoryName = "FFXIVSubLedger";

    public static string DefaultDataDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DirectoryName);

    /// <summary>
    /// Move legacy data into the current directory only when legacy exists and current does not:
    /// if both exist the user already has data in the new location and touching it would be
    /// the dangerous move. Leave that reconciliation to the user.
    /// </summary>
    public static void MigrateLegacyDataDirectory()
    {
        string legacy = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            LegacyDirectoryName);

        string current = DefaultDataDirectory();

        if (Directory.Exists(legacy) && !Directory.Exists(current))
            Directory.Move(legacy, current);
    }

    public static string DatabasePath(string dataDirectory)
        => Path.Combine(dataDirectory, "subledger.db");
}
