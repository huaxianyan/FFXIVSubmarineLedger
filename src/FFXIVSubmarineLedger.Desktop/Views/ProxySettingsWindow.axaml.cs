using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FFXIVSubmarineLedger.Desktop.ViewModels;

namespace FFXIVSubmarineLedger.Desktop.Views;

/// <summary>Secondary settings window opened from the update card; only update checks use the proxy.</summary>
public partial class ProxySettingsWindow : Window
{
    public ProxySettingsWindow()
    {
        InitializeComponent();
    }

    private void OnProxyFieldLostFocus(object? sender, FocusChangedEventArgs e) =>
        (DataContext as SettingsPageViewModel)?.SaveUpdateOptions();

    private void OnDoneClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsPageViewModel viewModel || viewModel.SaveUpdateOptions())
            Close();
    }
}
