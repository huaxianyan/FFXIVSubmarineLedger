using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace FFXIVSubmarineLedger.Desktop.Controls;

/// <summary>
/// Floating status message. Sits on top of the page instead of pushing it: an inline status row
/// used to shift everything below it every time a save, a delete or a drag produced a message.
/// </summary>
public sealed class ToastHost : Border
{
    public static readonly StyledProperty<string?> MessageProperty =
        AvaloniaProperty.Register<ToastHost, string?>(nameof(Message));

    private readonly TextBlock _text = new()
    {
        Foreground = Brushes.White,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        MaxWidth = 520,
    };

    private readonly DispatcherTimer _hideTimer = new() { Interval = TimeSpan.FromSeconds(4) };

    public ToastHost()
    {
        Child = _text;

        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom;
        Margin = new Thickness(0, 0, 0, 24);
        Padding = new Thickness(16, 9);
        CornerRadius = new CornerRadius(8);
        Background = new SolidColorBrush(Color.Parse("#E0303030"));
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

    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property != MessageProperty)
            return;

        string? text = change.GetNewValue<string?>();
        _text.Text = text;
        _hideTimer.Stop();

        if (string.IsNullOrEmpty(text))
        {
            Opacity = 0;
            return;
        }

        Opacity = 1;
        _hideTimer.Start();
    }
}
