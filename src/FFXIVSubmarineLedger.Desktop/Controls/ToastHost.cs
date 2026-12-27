using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using FFXIVSubmarineLedger.Desktop.Services;

namespace FFXIVSubmarineLedger.Desktop.Controls;

/// <summary>
/// Floating status message. Sits on top of the page instead of pushing it: an inline status row
/// used to shift everything below it every time a save, a delete or a drag produced a message.
///
/// Listens to the DataContext's <c>StatusMessage</c> change event rather than binding the text:
/// Avalonia skips a StyledProperty update when the new value equals the old one, so repeating the
/// same action (drag twice, save twice) would never raise the toast a second time.
/// </summary>
public sealed class ToastHost : Border
{
    private const string StatusPropertyName = "StatusMessage";

    private readonly TextBlock _text = new()
    {
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        MaxWidth = 520,
    };

    private readonly DispatcherTimer _hideTimer = new() { Interval = TimeSpan.FromSeconds(4) };

    private INotifyPropertyChanged? _source;

    public ToastHost()
    {
        Child = _text;
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);

        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom;
        Margin = new Thickness(0, 0, 0, 24);
        Padding = new Thickness(16, 9);
        CornerRadius = new CornerRadius(4);
        ApplyTheme();
        BoxShadow = BoxShadows.Parse("0 2 8 0 #40000000");
        IsHitTestVisible = false;
        Opacity = 0;

        Transitions =
        [
            new DoubleTransition
            {
                Property = Visual.OpacityProperty,
                Duration = TimeSpan.FromMilliseconds(160),
            },
        ];

        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Opacity = 0;
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ThemeManager.ThemeChanged += OnThemeChanged;
        ApplyTheme();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnThemeChanged(object? sender, EventArgs e) => ApplyTheme();

    private void ApplyTheme()
    {
        _text.Foreground = ThemeManager.GetBrush("PaperBrush");
        Background = ThemeManager.GetBrush("InkBrush");
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property != DataContextProperty)
            return;

        if (_source is not null)
            _source.PropertyChanged -= OnSourcePropertyChanged;

        _source = change.GetNewValue<object?>() as INotifyPropertyChanged;

        if (_source is not null)
            _source.PropertyChanged += OnSourcePropertyChanged;
    }

    private void OnSourcePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != StatusPropertyName || sender is null)
            return;

        string? message = sender.GetType().GetProperty(StatusPropertyName)?.GetValue(sender) as string;
        Show(message);
    }

    private void Show(string? message)
    {
        _text.Text = message;
        _hideTimer.Stop();

        if (string.IsNullOrEmpty(message))
        {
            Opacity = 0;
            return;
        }

        // Longer text (error details, confirmations) needs longer on screen; cap at 10 seconds.
        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Min(10, 4 + message.Length * 0.06));
        Opacity = 1;
        _hideTimer.Start();
    }
}
