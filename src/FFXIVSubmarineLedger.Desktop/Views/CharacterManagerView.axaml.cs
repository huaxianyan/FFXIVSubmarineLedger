using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class CharacterManagerView : UserControl
{
    /// <summary>Minimum travel before a drag starts; any smaller and a click reads as a drag.</summary>
    private const double DragThreshold = 4;

    private Point _pressPoint;
    private SubmarineRowViewModel? _dragging;
    private Control? _dragSource;
    private IPointer? _capturedPointer;
    private Control? _ghost;
    private Border? _indicator;
    private SubmarineRowViewModel? _dropTarget;
    private bool _dropAfter;
    private double _grabX;
    private double _grabY;

    public CharacterManagerView()
    {
        InitializeComponent();

        // No paste button on this page: Ctrl+V IS the entry for filling "name@world".
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
        AddHandler(PointerCaptureLostEvent, OnPointerCaptureLost, RoutingStrategies.Direct);
    }

    /// <summary>
    /// Display-state drag reorder. The chip itself follows the pointer: system drag-and-drop paints
    /// no preview here, so a held chip looked like nothing was happening. Edit state is untouched —
    /// every slot is a TextBox there, and drags would steal text selection.
    /// </summary>
    private void OnSubmarinePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control control || !e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
            return;

        _pressPoint = e.GetPosition(control);
        _dragging = control.DataContext as SubmarineRowViewModel;
        _dragSource = control;

        // Capture right away so the pointer can leave the chip without dropping the gesture.
        e.Pointer.Capture(this);
        _capturedPointer = e.Pointer;
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e) => EndDrag();

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragging is null || _dragSource is null)
            return;

        if (_ghost is null)
        {
            Point current = e.GetPosition(_dragSource);
            if (Math.Abs(current.X - _pressPoint.X) < DragThreshold
                && Math.Abs(current.Y - _pressPoint.Y) < DragThreshold)
            {
                return;
            }

            BeginDrag(e);
        }

        UpdateDrag(e);
    }

    private void BeginDrag(PointerEventArgs e)
    {
        if (_dragSource is null || _dragging is null)
            return;

        Size size = _dragSource.Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0)
            return;

        Point inSource = e.GetPosition(_dragSource);
        _grabX = inSource.X;
        _grabY = inSource.Y;

        // Rebuilt as vectors instead of RenderTargetBitmap: in Avalonia 12 Render(visual) still
        // misplaces content when the visual's Bounds sit away from the origin, which painted a
        // neighbouring chip's text over the ghost. A plain Border looks the same at every DPI.
        // Background and text colour come from the source chip so dark themes stay readable.
        IBrush background = (_dragSource as Border)?.Background
            ?? ThemeManager.GetBrush("CardSoftBrush");
        IBrush foreground = _dragSource.GetVisualDescendants()
            .OfType<TextBlock>()
            .FirstOrDefault()?.Foreground ?? Brushes.Black;

        _ghost = new Border
        {
            Width = size.Width,
            Height = size.Height,
            CornerRadius = new CornerRadius(4),
            Background = background,
            Padding = new Thickness(9, 3),
            BoxShadow = BoxShadows.Parse("0 2 6 0 #40000000"),
            Opacity = 0,
            IsHitTestVisible = false,
            Child = BuildGhostContent(_dragging, foreground),
        };
        _ghost.Transitions = [new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(110) }];

        DragLayer.Children.Add(_ghost);
        _ghost.Opacity = 0.92;

        _dragSource.Opacity = 0.35;

        _indicator = new Border
        {
            Width = 2,
            CornerRadius = new CornerRadius(1),
            Background = ThemeManager.GetBrush("AccentBrush"),
            IsVisible = false,
            IsHitTestVisible = false,
        };
        DragLayer.Children.Add(_indicator);
    }

    private void UpdateDrag(PointerEventArgs e)
    {
        if (_ghost is null)
            return;

        Point pointer = e.GetPosition(this);
        Canvas.SetLeft(_ghost, pointer.X - _grabX);
        Canvas.SetTop(_ghost, pointer.Y - _grabY);

        if (_indicator is null)
            return;

        Control? card = FindCard(this.InputHitTest(pointer) as Visual);
        SubmarineRowViewModel? target = card?.DataContext as SubmarineRowViewModel;

        if (card is null || target is null || ReferenceEquals(target, _dragging)
            || _dragging is null || !ReferenceEquals(target.Owner, _dragging.Owner))
        {
            _dropTarget = null;
            _indicator.IsVisible = false;
            return;
        }

        Point origin = card.TranslatePoint(new Point(0, 0), this) ?? default;
        bool after = pointer.X > origin.X + card.Bounds.Width / 2;

        _dropTarget = target;
        _dropAfter = after;

        _indicator.Height = card.Bounds.Height;
        Canvas.SetLeft(_indicator, after ? origin.X + card.Bounds.Width + 3 : origin.X - 5);
        Canvas.SetTop(_indicator, origin.Y);
        _indicator.IsVisible = true;
    }

    private async void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragging is null)
            return;

        // A right-button release during a drag must not count as a drop.
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonReleased)
            return;

        SubmarineRowViewModel? source = _dragging;
        SubmarineRowViewModel? target = _dropTarget;
        bool after = _dropAfter;

        EndDrag();

        if (target is not null && !ReferenceEquals(source, target))
            await source.Owner.MoveSubmarineAsync(source, target, after);
    }

    private void EndDrag()
    {
        if (_dragging is null && _ghost is null)
            return;

        if (_dragSource is not null)
            _dragSource.ClearValue(Visual.OpacityProperty);

        if (_indicator is not null)
        {
            DragLayer.Children.Remove(_indicator);
            _indicator = null;
        }

        if (_ghost is not null)
        {
            Control ghost = _ghost;
            _ghost = null;
            ghost.Opacity = 0;
            _ = RemoveGhostAsync(ghost);
        }

        _capturedPointer?.Capture(null);
        _capturedPointer = null;
        _dragging = null;
        _dragSource = null;
        _dropTarget = null;
    }

    private async Task RemoveGhostAsync(Control ghost)
    {
        await Task.Delay(140);
        DragLayer.Children.Remove(ghost);
    }

    /// <summary>Same chip look as the XAML template, so the ghost matches what is under the pointer.</summary>
    private static Control BuildGhostContent(SubmarineRowViewModel row, IBrush foreground)
    {
        var check = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(4),
            BorderBrush = ThemeManager.GetBrush("FieldBorderBrush"),
            BorderThickness = new Thickness(1),
            Background = row.IsCounted ? ThemeManager.GetBrush("AccentBrush") : Brushes.Transparent,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };

        if (row.IsCounted)
        {
            check.Child = new TextBlock
            {
                Text = "✓",
                FontSize = 11,
                Foreground = ThemeManager.GetBrush("AccentInkBrush"),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            };
        }

        return new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                new TextBlock
                {
                    Text = row.Name,
                    FontSize = 12,
                    Foreground = foreground,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                },
                check,
            },
        };
    }

    /// <summary>
    /// Walk up from the hit control to the chip Border itself. Matching any control with a
    /// submarine DataContext would stop at the name TextBlock or the CheckBox inside the chip,
    /// shrinking the indicator and moving the before/after midpoint onto that inner control.
    /// </summary>
    private static Control? FindCard(Visual? visual)
    {
        for (Visual? current = visual; current is not null; current = current.GetVisualParent())
        {
            if (current is Border { DataContext: SubmarineRowViewModel } border && border.Classes.Contains("chip"))
                return border;
        }

        return null;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // A page hidden behind its parent Panel still reports IsVisible = true.
        if (!IsEffectivelyVisible || e.Handled)
            return;

        if (e.Key != Key.V || e.KeyModifiers != KeyModifiers.Control)
            return;

        // Only the two add-area fields split "name@world" on paste. Every other box keeps its own
        // paste: judging by e.Source is unreliable in a tunnel handler (it can be the page, not the
        // focused box), and swallowing it here left Ctrl+V doing nothing in rename fields. With
        // focus off any box, Ctrl+V still fills the add area.
        IInputElement? focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

        if (focused is TextBox box && !ReferenceEquals(box, NewNameBox) && !ReferenceEquals(box, NewWorldBox))
            return;

        if (DataContext is not CharacterManagerViewModel viewModel)
            return;

        e.Handled = true;
        viewModel.PasteCommand.Execute(ReferenceEquals(focused, NewWorldBox) ? "world" : "name");
    }
}
