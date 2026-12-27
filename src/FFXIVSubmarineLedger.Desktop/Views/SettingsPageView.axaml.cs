using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using FFXIVSubmarineLedger.Desktop.ViewModels;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class SettingsPageView : UserControl
{
    public SettingsPageView() => InitializeComponent();

    private void OnProxySettingsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsPageViewModel viewModel)
            return;

        ProxySettingsWindow dialog = new() { DataContext = viewModel };
        if (TopLevel.GetTopLevel(this) is Window owner)
            _ = dialog.ShowDialog(owner);
        else
            dialog.Show();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is SettingsPageViewModel viewModel)
        {
            // The updater is already waiting for this process to exit; the window must truly close or files cannot be replaced.
            viewModel.ShutdownForUpdate = () =>
                (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();

            viewModel.EnsureLanguageSelected();
            viewModel.EnsureThemeSelected();
            viewModel.EnsureUpdateOptionsLoaded();
            viewModel.EnsureCatalogLoaded();
        }
    }
}
