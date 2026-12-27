using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Desktop.Views;
using FFXIVSubmarineLedger.Platform.Windows;

namespace FFXIVSubmarineLedger.Desktop;

// Fully qualified on purpose: this project's FFXIVSubmarineLedger.Application namespace shadows Avalonia.Application.
public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        StartupDiagnostics.Record("App.Initialize 开始（XAML 载入前）");
        AvaloniaXamlLoader.Load(this);
        // 先用原版配色铺底，后续读到设置再切到用户选定的配色；首次 Apply 前会先捕获 LedgerTheme 的暖纸值。
        ThemeManager.Apply(FFXIVSubmarineLedger.Domain.Settings.UiTheme.Classic);
        StartupDiagnostics.Record("App.Initialize 完成");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 窗口等到数据库、设置和首屏数据都就绪后再创建并显示，第一帧就是正常界面，
            // 避免先出现空白框再跳加载页。无窗口期间用 OnExplicitShutdown 让 UI 循环继续运行。
            StartupDiagnostics.Record("OnFrameworkInitializationCompleted：等待数据与主窗口");
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Dispatcher.UIThread.Post(async () => await CreateAndShowMainWindowAsync(desktop));
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static async Task CreateAndShowMainWindowAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        ApplicationComposition composition;
        try
        {
            composition = await Task.Run(ApplicationComposition.Create).ConfigureAwait(true);
            var startupSettings = await composition.Settings.GetAsync().ConfigureAwait(true);
            ThemeManager.Apply(startupSettings.UiTheme);
            StartupDiagnostics.Record("数据库就绪");
        }
        catch (Exception exception)
        {
            StartupDiagnostics.RecordException("初始化数据", exception);
            StartupDiagnostics.ShowError(
                "FFXIV Submarine Ledger",
                $"启动失败，数据没能读出来。\n\n{exception.Message}\n\n日志：{StartupDiagnostics.LogPath}");
            desktop.Shutdown(1);
            return;
        }

        MainWindow window = new();
        StartupDiagnostics.Record("主窗口已建");
        MainWindowViewModel? viewModel = null;

        try
        {
            // Pages need the clipboard and file pickers, which exist only once the window does — hence the deferred accessor.
            viewModel = new MainWindowViewModel(composition, () => window);
            window.DataContext = viewModel;

            await viewModel.InitializeAsync().ConfigureAwait(true);

            // Dev convenience: --image <path> feeds a screenshot at startup, avoiding repeated manual drags.
            if (PreloadImagePath(desktop.Args) is { } preload)
                viewModel.Records.LoadFromPath(preload);
        }
        catch (Exception exception)
        {
            StartupDiagnostics.RecordException("加载界面数据", exception);
            StartupDiagnostics.ShowError(
                "FFXIV Submarine Ledger",
                $"界面数据加载失败。\n\n{exception.Message}\n\n日志：{StartupDiagnostics.LogPath}");
        }

        desktop.MainWindow = window;
        desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
        // 显示前先让 DWM cloak 隐藏窗口，Show() 不会露出系统白框；等首帧渲染回调后再取消 cloak。
        bool hidden = WindowReveal.Hide(window);
        StartupDiagnostics.Record($"主窗口已隐藏（DWM cloak：{hidden}）");
        window.Show();
        StartupDiagnostics.Record("主窗口已显示，等待首帧");
        bool framesRendered = await WindowReveal.WaitForFramesAsync(window, 2, TimeSpan.FromSeconds(2));
        bool revealed = WindowReveal.Reveal(window);
        if (!revealed && hidden)
        {
            await Task.Delay(50).ConfigureAwait(true);
            revealed = WindowReveal.Reveal(window);
        }

        bool windowVisible = !hidden || revealed;
        if (windowVisible)
        {
            Program.MainWindowVisible = true;
            viewModel?.StartStartupUpdateCheck();
        }
        else
        {
            StartupDiagnostics.Record("主窗口未能显形：DWM cloak 无法解除");
        }

        StartupDiagnostics.Record(framesRendered
            ? $"首帧已呈现，主窗口显形结果（{revealed}）"
            : $"等待首帧超时，主窗口显形结果（{revealed}）");
    }

    private static string? PreloadImagePath(string[]? args)
    {
        if (args is null)
            return null;

        for (int index = 0; index < args.Length - 1; index++)
        {
            if (args[index] is "--image" or "-i")
                return args[index + 1];
        }

        return null;
    }
}
