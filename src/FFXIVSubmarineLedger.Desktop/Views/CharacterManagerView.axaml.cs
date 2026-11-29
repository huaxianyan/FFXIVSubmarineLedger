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
    /// 拖动时携带的格式。用进程内格式（in-process）而不是序列化：这里只是把对象引用递过去，
    /// 拖进来的东西也只可能来自本窗口。
    /// </summary>
    private static readonly DataFormat<SubmarineRowViewModel> DragFormat =
        DataFormat.CreateInProcessFormat<SubmarineRowViewModel>("ffxivsubledger/submarine");

    /// <summary>按下到起拖的最小位移。太小会把单击误判成拖动。</summary>
    private const double DragThreshold = 4;

    private Point _dragOrigin;
    private SubmarineRowViewModel? _dragging;
    private PointerPressedEventArgs? _dragTrigger;

    public CharacterManagerView()
    {
        InitializeComponent();

        // 本页没有「粘贴」按钮：Ctrl+V 就是把「角色名@服务器」填进来的入口。
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

        // 拖放事件是附加事件，XAML 里挂不上，只能在代码里接。
        AddHandler(DragDrop.DragOverEvent, OnSubmarineDragOver, RoutingStrategies.Bubble);
        AddHandler(DragDrop.DropEvent, OnSubmarineDrop, RoutingStrategies.Bubble);
    }

    /// <summary>
    /// 展示态的艇卡片拖动换位：拖着松手落在另一张卡片上，就插到那一格并马上存顺序。
    /// 编辑态不动——那里每个位置都是输入框，拖动会抢走选文字的操作。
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
            // 拖动本身失败（比如系统拖放被别的程序占住）不该弄崩界面。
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

        // 落点可能是卡片里的文字，往上找到最近的那艘艇。
        SubmarineRowViewModel? target = FindSubmarine(e.Source as Visual);
        if (target is null || ReferenceEquals(source, target) || !ReferenceEquals(source.Owner, target.Owner))
            return;

        e.Handled = true;
        _ = source.Owner.MoveSubmarineAsync(source, target);
    }

    /// <summary>从命中的控件往上找最近一艘艇的卡片。</summary>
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

        // 添加区那两个框要拆「名字@服务器」，所以也接管；改角色名/艇名的输入框留给 TextBox 自己粘。
        if (e.Source is TextBox box && !ReferenceEquals(box, NewNameBox) && !ReferenceEquals(box, NewWorldBox))
            return;

        e.Handled = true;

        if (DataContext is CharacterManagerViewModel viewModel)
            viewModel.PasteCommand.Execute(null);
    }
}
