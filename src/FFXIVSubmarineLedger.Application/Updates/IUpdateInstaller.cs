namespace FFXIVSubmarineLedger.Application.Updates;

/// <summary>
/// 把下载好的新版本装上去。平台层实现，Application 只管调用。
///
/// 不在这里做「启动更新器」以外的任何事：程序退出后的文件替换交给新版本自己，
/// 这样主程序退出和文件替换之间不会出现「两边都没人管」的窗口。
/// </summary>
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
