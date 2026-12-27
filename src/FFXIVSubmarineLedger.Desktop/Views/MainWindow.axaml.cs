using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using FFXIVSubmarineLedger.Platform.Windows;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class MainWindow : Window
{
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // The watchdog trusts only this flag, never a window-title search (that misfires with two instances).
        Program.MainWindowVisible = true;
        WindowChrome.HideFullScreenButtons(this);
    }

    public MainWindow()
    {
        InitializeComponent();
        Opened += (_, _) => EnsureOnScreen();
    }

    /// <summary>
    /// Keep the window on a real screen. After a monitor is unplugged or resolution/scaling changes,
    /// the window can sit somewhere invisible — Task Manager shows "running" while the screen shows
    /// nothing. Pull it back to the primary screen's center.
    /// </summary>
    private void EnsureOnScreen()
    {
        try
        {
            Screen? target = Screens.Primary ?? Screens.All.FirstOrDefault();
            if (target is null)
                return;

            PixelRect work = target.WorkingArea;

            // At least this much must sit inside the working area, or the window counts as off-screen.
            const int minimumVisible = 80;

            bool visible =
                Position.X + minimumVisible < work.Right
                && Position.X + Width - minimumVisible > work.X
                && Position.Y + minimumVisible < work.Bottom
                && Position.Y + Height - minimumVisible > work.Y;

            if (visible)
                return;

            StartupDiagnostics.Record(
                $"窗口位置 ({Position.X}, {Position.Y}) 不在屏幕 {work} 内，已移回中央");

            double width = double.IsNaN(Width) ? 1400 : Width;
            double height = double.IsNaN(Height) ? 900 : Height;

            Position = new PixelPoint(
                work.X + (int)Math.Max(0, (work.Width - width) / 2),
                work.Y + (int)Math.Max(0, (work.Height - height) / 2));
        }
        catch (Exception exception)
        {
            // A failed position fix must not block the window; log it and move on.
            StartupDiagnostics.RecordException("修正窗口位置", exception);
        }
    }
}
