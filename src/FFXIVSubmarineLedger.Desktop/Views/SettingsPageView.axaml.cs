using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Controls;
using FFXIVSubmarineLedger.Desktop.ViewModels;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class SettingsPageView : UserControl
{
    public SettingsPageView() => InitializeComponent();

    /// <summary>代理的输入框失焦时才保存，避免每敲一个字写一次库。</summary>
    private void OnProxyFieldLostFocus(object? sender, FocusChangedEventArgs e) =>
        (DataContext as SettingsPageViewModel)?.SaveUpdateOptions();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is SettingsPageViewModel viewModel)
        {
            // 更新器已经在等这个进程退出，装完必须真的关掉窗口，文件才替换得动。
            viewModel.ShutdownForUpdate = () =>
                (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();

            viewModel.EnsureLanguageSelected();
            viewModel.EnsureUpdateOptionsLoaded();
            viewModel.EnsureCatalogLoaded();
        }
    }
}
