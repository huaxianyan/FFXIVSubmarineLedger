using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace FFXIVSubmarineLedger.Desktop.Views;

/// <summary>
/// 自绘标题栏（图标、标题、最小化 / 最大化 / 关闭），拖动与双击最大化都在这里处理。
/// Avalonia 12 的托管装饰只保留边框、阴影与缩放区域，自带的标题文字与按钮层由 WindowChrome 隐藏。
/// </summary>
public partial class TitleBar : UserControl
{
    private const string MaximizePath = "M 0.5,0.5 H 9.5 V 9.5 H 0.5 Z";
    private const string RestorePath = "M 2.5,0.5 H 9.5 V 7.5 M 0.5,2.5 H 7.5 V 9.5 H 0.5 Z";

    private Window? _window;

    public TitleBar()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window is null)
            return;
        _window.PropertyChanged += OnWindowPropertyChanged;
        Sync();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null)
            _window.PropertyChanged -= OnWindowPropertyChanged;
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty || e.Property == Window.TitleProperty)
            Sync();
    }

    private void Sync()
    {
        if (_window is null)
            return;
        TitleText.Text = _window.Title ?? string.Empty;
        MaxGlyph.Data = Geometry.Parse(_window.WindowState == WindowState.Maximized ? RestorePath : MaximizePath);
    }

    private void OnBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_window is null)
            return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        if (IsInsideButton(e.Source as Visual))
            return;

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            e.Handled = true;
            return;
        }

        _window.BeginMoveDrag(e);
        e.Handled = true;
    }

    private static bool IsInsideButton(Visual? source)
    {
        for (Visual? current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is Button)
                return true;
        }

        return false;
    }

    private void OnMinimize(object? sender, RoutedEventArgs e)
    {
        if (_window is not null)
            _window.WindowState = WindowState.Minimized;
    }

    private void OnMaximizeToggle(object? sender, RoutedEventArgs e) => ToggleMaximize();

    private void OnClose(object? sender, RoutedEventArgs e) => _window?.Close();

    private void ToggleMaximize()
    {
        if (_window is null)
            return;
        _window.WindowState = _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }
}
