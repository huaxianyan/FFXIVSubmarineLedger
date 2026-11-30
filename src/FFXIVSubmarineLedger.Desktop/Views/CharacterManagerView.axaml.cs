using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Platform.Windows;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class CharacterManagerView : UserControl
{
    /// <summary>
    /// Drag data format. In-process format instead of serialization: an object reference is all that
    /// travels, and anything dragged in can only come from this window.
    /// </summary>
    private static readonly DataFormat<SubmarineRowViewModel> DragFormat =
        DataFormat.CreateInProcessFormat<SubmarineRowViewModel>("ffxivsubledger/submarine");

    /// <summary>Minimum travel before a drag starts; any smaller and a click reads as a drag.</summary>
    private const double DragThreshold = 4;

    private Point _dragOrigin;
    private SubmarineRowViewModel? _dragging;
    private PointerPressedEventArgs? _dragTrigger;

    public CharacterManagerView()
    {
        InitializeComponent();

        // No paste button on this page: Ctrl+V IS the entry for filling "name@world".
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

        // Drag events are attached events; they cannot be wired in XAML, only in code.
        AddHandler(DragDrop.DragOverEvent, OnSubmarineDragOver, RoutingStrategies.Bubble);
        AddHandler(DragDrop.DropEvent, OnSubmarineDrop, RoutingStrategies.Bubble);
    }

    /// <summary>
    /// Display-state drag reorder: dropping on another card inserts there and persists immediately.
    /// Edit state is untouched — every slot is a TextBox there, and drags would steal text selection.
    /// </summary>
    private void OnSubmarinePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control control || !e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
            return;

        _dragOrigin = e.GetPosition(control);
        _dragging = control.DataContext as SubmarineRowViewModel;
        _dragTrigger = e;
    }

    private async void OnSubmarinePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragging is null || sender is not Control control)
            return;

        if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
        {
            _dragging = null;
            _dragTrigger = null;
            return;
        }

        Point current = e.GetPosition(control);
        if (Math.Abs(current.X - _dragOrigin.X) < DragThreshold
            && Math.Abs(current.Y - _dragOrigin.Y) < DragThreshold)
        {
            return;
        }

        SubmarineRowViewModel source = _dragging;
        PointerPressedEventArgs? trigger = _dragTrigger;
        _dragging = null;
        _dragTrigger = null;

        if (trigger is null)
            return;

        try
        {
            DataTransfer transfer = new();
            transfer.Add(DataTransferItem.Create(DragFormat, source));
            await DragDrop.DoDragDropAsync(trigger, transfer, DragDropEffects.Move);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // A failed drag (system drop handled by another program) must not crash the UI.
            StartupDiagnostics.RecordException("拖动艇顺序", exception);
        }
    }

    private void OnSubmarineDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DragFormat) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnSubmarineDrop(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(DragFormat) is not { } source)
            return;

        // The drop may land on text inside the card; walk up to the nearest submarine.
        SubmarineRowViewModel? target = FindSubmarine(e.Source as Visual);
        if (target is null || ReferenceEquals(source, target) || !ReferenceEquals(source.Owner, target.Owner))
            return;

        e.Handled = true;
        _ = source.Owner.MoveSubmarineAsync(source, target);
    }

    /// <summary>Walk up from the hit control to the nearest submarine card.</summary>
    private static SubmarineRowViewModel? FindSubmarine(Visual? visual)
    {
        for (Visual? current = visual; current is not null; current = current.GetVisualParent())
        {
            if (current is Control { DataContext: SubmarineRowViewModel row })
                return row;
        }

        return null;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsVisible || e.Handled)
            return;

        if (e.Key != Key.V || !e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        // The add-area fields split "name@world", so they are handled too; rename boxes keep the TextBox default paste.
        if (e.Source is TextBox box && !ReferenceEquals(box, NewNameBox) && !ReferenceEquals(box, NewWorldBox))
            return;

        e.Handled = true;

        if (DataContext is CharacterManagerViewModel viewModel)
            viewModel.PasteCommand.Execute(null);
    }
}
