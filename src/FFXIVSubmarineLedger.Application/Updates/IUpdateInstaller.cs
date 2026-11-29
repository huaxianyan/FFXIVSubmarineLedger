namespace FFXIVSubmarineLedger.Application.Updates;

/// <summary>
/// 把下载好的新版本装上去。平台层实现，Application 只管调用。
///
/// 不在这里做「启动更新器」以外的任何事：程序退出后的文件替换交给新版本自己，
/// 这样主程序退出和文件替换之间不会出现「两边都没人管」的窗口。
/// </summary>
public interface IUpdateInstaller
{
    /// <summary>安装目录。给界面显示用，也用来判断能不能装。</summary>
    string InstallDirectory { get; }

    /// <summary>这个目录看起来是发布版（有主程序和主程序集）。</summary>
    bool CanInstall { get; }

    /// <summary>当前用户能往安装目录里写。装到 Program Files 之类的地方会是 false。</summary>
    bool CanWriteInstallDirectory { get; }

    /// <summary>启动更新器。返回后调用方应当立即退出程序。</summary>
    void Launch(PreparedUpdate update);
}
