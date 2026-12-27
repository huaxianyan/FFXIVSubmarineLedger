using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace FFXIVSubmarineLedger.Desktop.Views;

/// <summary>
/// Avalonia 12 的自绘标题栏按 Fluent 模板会画一个全屏按钮，本程序只用最小化 / 最大化 / 关闭，
/// 窗口打开后把模板里的全屏按钮隐藏掉。
/// </summary>
internal static class WindowChrome
{
    private static readonly string[] FullScreenParts =
    [
        "PART_FullScreenButton",
        "PART_PopoverFullScreenButton",
    ];

    public static void HideFullScreenButtons(Window window)
    {
        Visual root = window;
        while (root.GetVisualParent() is { } parent)
            root = parent;

        foreach (Visual visual in root.GetVisualDescendants())
        {
            if (visual is Control control && control.Name is { } name && FullScreenParts.Contains(name))
                control.IsVisible = false;
        }
    }
}
