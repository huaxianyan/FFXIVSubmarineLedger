namespace FFXIVSubmarineLedger.Application.Updates;

/// <remarks>
/// Platform-specific. Leaves everything past launching the updater to the new version, so there is
/// no moment where the old process has exited and nothing else owns the install directory.
/// </remarks>
public interface IUpdateInstaller
{
    /// <summary>Install directory, shown in the UI and used to decide whether installing is possible.</summary>
    string InstallDirectory { get; }

    /// <summary>Whether the directory looks like a release build (has the exe and main assembly).</summary>
    bool CanInstall { get; }

    /// <summary>Whether the current user can write to the install directory; false for Program Files installs.</summary>
    bool CanWriteInstallDirectory { get; }

    /// <summary>Start the updater. The caller must exit immediately after this returns.</summary>
    void Launch(PreparedUpdate update);
}
