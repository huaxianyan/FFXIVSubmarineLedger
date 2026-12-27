using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace FFXIVSubmarineLedger.Desktop.Views;

/// <summary>
/// Win32 窗口在 Avalonia 首帧画出来之前会先露出系统白框。窗口创建后、Show() 之前先用 DWM cloak
/// 把顶层窗口从合成器隐藏，等首帧渲染完成后再取消 cloak；全程不改窗口扩展样式，不会触发重合成。
/// </summary>
internal static class WindowReveal
{
    private const int DwmwaCloak = 13;

    public static bool Hide(Window window)
    {
        nint hwnd = RootHandle(window);
        return hwnd != 0 && SetCloak(hwnd, true);
    }

    public static bool Reveal(Window window)
    {
        nint hwnd = RootHandle(window);
        return hwnd != 0 && SetCloak(hwnd, false);
    }

    /// <summary>
    /// 等待布局后的真实渲染帧：第一次回调落在首轮渲染调度里，第二次回调在其后的渲染节拍，
    /// 此时首帧已经提交给合成器。超时返回 false，由调用方兜底显形。
    /// </summary>
    public static async Task<bool> WaitForFramesAsync(TopLevel topLevel, int frames, TimeSpan timeout)
    {
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int remaining = Math.Max(1, frames);

        void Tick(TimeSpan _)
        {
            if (--remaining <= 0)
            {
                rendered.TrySetResult();
                return;
            }

            topLevel.RequestAnimationFrame(Tick);
        }

        topLevel.RequestAnimationFrame(Tick);
        Task completed = await Task.WhenAny(rendered.Task, Task.Delay(timeout)).ConfigureAwait(true);
        return completed == rendered.Task;
    }

    private static bool SetCloak(nint hwnd, bool cloaked)
    {
        int value = cloaked ? 1 : 0;
        return DwmSetWindowAttribute(hwnd, DwmwaCloak, ref value, sizeof(int)) == 0;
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

    [DllImport("dwmapi.dll", PreserveSig = true, SetLastError = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
}
