using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace FFXIVSubmarineLedger.Desktop.Views;

/// <summary>
/// Win32 窗口在 Avalonia 首帧画出来之前会先露出系统白框。显示后立即把窗口设为分层透明，
/// 等首帧渲染完成再恢复，用户只会看到完整界面，不会看到空框或加载页跳动。
/// </summary>
internal static class WindowReveal
{
    private const int GwlExStyle = -20;
    private const long WsExLayered = 0x00080000;
    private const uint LwaAlpha = 0x00000002;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    public static bool Hide(Window window)
    {
        nint hwnd = RootHandle(window);
        if (hwnd == 0)
            return false;

        long style = ReadWindowStyle(hwnd, GwlExStyle);
        SetWindowLongPtr(hwnd, GwlExStyle, (nint)(style | WsExLayered));
        return SetLayeredWindowAttributes(hwnd, 0, 0, LwaAlpha);
    }

    public static void Reveal(Window window)
    {
        nint hwnd = RootHandle(window);
        if (hwnd == 0)
            return;

        long style = ReadWindowStyle(hwnd, GwlExStyle);
        if ((style & WsExLayered) == 0)
            return;

        SetLayeredWindowAttributes(hwnd, 0, 255, LwaAlpha);
        SetWindowLongPtr(hwnd, GwlExStyle, (nint)(style & ~WsExLayered));
        SetWindowPos(
            hwnd,
            0,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    private static nint RootHandle(Window window)
    {
        nint hwnd = window.TryGetPlatformHandle()?.Handle ?? 0;
        if (hwnd == 0)
            return 0;
        nint root = GetRootAncestor(hwnd, 2);
        return root != 0 ? root : hwnd;
    }

    [DllImport("user32.dll", EntryPoint = "GetAncestor")]
    private static extern nint GetRootAncestor(nint hWnd, uint gaFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindow" + "LongPtrW")]
    private static extern nint ReadWindowStyle(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetLayeredWindowAttributes(nint hWnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
}
