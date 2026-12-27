using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace FFXIVSubmarineLedger.Desktop.Views;

/// <summary>
/// Avalonia 12 的托管窗口装饰负责边框、阴影、缩放热区与拖动区域；
/// 它自带的标题文字与最小化/最大化/全屏/关闭按钮层（PART_TitleTextPanel、PART_OverlayPanel）隐藏掉，
/// 标题栏改由窗口内容顶部的 TitleBar 控件绘制（样式见原型 A）。
/// </summary>
internal static class WindowChrome
{
    private static readonly string[] HiddenParts =
    [
        "PART_TitleTextPanel",
        "PART_OverlayPanel",
        "PART_PopoverFullScreenButton",
    ];

    public static void Apply(Window window)
    {
        Visual root = window;
        while (root.GetVisualParent() is { } parent)
            root = parent;

        foreach (Visual visual in root.GetVisualDescendants())
        {
            if (visual is Control control && control.Name is { } name && HiddenParts.Contains(name))
                control.IsVisible = false;
        }
    }
}
