using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FFXIVSubmarineLedger.Desktop.ViewModels;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class RecordsPageView : UserControl
{
    private RecordsPageViewModel? _subscribed;

    public RecordsPageView()
    {
        InitializeComponent();

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private RecordsPageViewModel? ViewModel => DataContext as RecordsPageViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_subscribed is { } previous)
            previous.PropertyChanged -= OnViewModelPropertyChanged;

        _subscribed = ViewModel;

        if (_subscribed is { } current)
            current.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Ctrl+V on the window is the reliable spot: it works no matter which control holds focus.
        if (TopLevel.GetTopLevel(this) is { } topLevel)
            topLevel.AddHandler(KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is { } topLevel)
            topLevel.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);

        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>
    /// Scroll the preview into view once an image loads. Screenshots are usually wide and short; laid
    /// out at container width they overflow the first screen vertically, and without scrolling the
    /// user sees only the top half.
    /// </summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RecordsPageViewModel.HasImage))
            return;

        if (ViewModel?.HasImage != true)
            return;

        // Scroll after this layout pass, or the measured size is still the old one.
        Dispatcher.UIThread.Post(() => PreviewPanel.BringIntoView(), DispatcherPriority.Background);
    }

    private async void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
    {
        // IsVisible is the local flag and stays true while a parent Panel hides this page, so the hook
        // used to swallow Ctrl+V in every text box of every other page.
        if (!IsEffectivelyVisible || e.Handled)
            return;

        if (e.Key != Key.V || e.KeyModifiers != KeyModifiers.Control)
            return;

        // Text boxes and numeric inputs keep their own paste.
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox or NumericUpDown)
            return;

        if (ViewModel is not { } viewModel)
            return;

        e.Handled = true;
        await viewModel.ReadFromClipboardAsync().ConfigureAwait(true);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        bool acceptable = e.DataTransfer is { } transfer
            && (transfer.Contains(DataFormat.Bitmap) || transfer.Contains(DataFormat.File));

        e.DragEffects = acceptable ? DragDropEffects.Copy : DragDropEffects.None;

        if (ViewModel is { } viewModel)
            viewModel.IsDragOver = acceptable;

        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        if (ViewModel is { } viewModel)
            viewModel.IsDragOver = false;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;

        if (ViewModel is not { } viewModel)
            return;

        viewModel.IsDragOver = false;
        await viewModel.AcceptDroppedAsync(e.DataTransfer).ConfigureAwait(true);
    }
}
