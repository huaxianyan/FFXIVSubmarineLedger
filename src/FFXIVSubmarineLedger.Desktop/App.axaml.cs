using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            // Show the window first, open the database after.
            // When another process holds the DB (a previous instance that did not exit cleanly), opening
            // waits on the lock — with the original order the user saw "process running, no window". This
            // order at least puts the UI up where the status bar can talk.
            StartupDiagnostics.Record("OnFrameworkInitializationCompleted：准备建窗口");
            MainWindow window = new();
            StartupDiagnostics.Record("主窗口已建，交给生命周期");
            desktop.MainWindow = window;

            window.Opened += async (_, _) =>
            {
                StartupDiagnostics.Record("窗口已显示，开始初始化");

                ApplicationComposition composition;
                MainWindowViewModel viewModel;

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

                try
                {
                    // Pages need the clipboard and file pickers, which exist only after the window does — hence the deferred accessor.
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
            };
        }

        base.OnFrameworkInitializationCompleted();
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
