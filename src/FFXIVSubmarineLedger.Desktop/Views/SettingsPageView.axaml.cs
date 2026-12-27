using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Controls;
using FFXIVSubmarineLedger.Desktop.ViewModels;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class SettingsPageView : UserControl
{
    public SettingsPageView() => InitializeComponent();

    /// <summary>Save proxy fields on lost focus, not per keystroke, to avoid a DB write per character.</summary>
    private void OnProxyFieldLostFocus(object? sender, FocusChangedEventArgs e) =>
        (DataContext as SettingsPageViewModel)?.SaveUpdateOptions();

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
