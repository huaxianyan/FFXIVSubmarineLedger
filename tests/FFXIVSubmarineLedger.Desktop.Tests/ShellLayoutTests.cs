using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Threading;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using NavigationPage = FFXIVSubmarineLedger.Desktop.ViewModels.NavigationPage;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Main window skeleton: navigation order, filter bar placement.
///
/// The filter bar is a row inside the title bar: present on the ledger and statistics pages,
/// absent on the rest. Reading code to guess this is error-prone; inspect the rendered control tree instead.
/// </summary>
public sealed class ShellLayoutTests
{
    /// <summary>
    /// The window is shown before the database opens. Until the load finishes, the shell must stay
    /// behind the loading overlay: without it the five page panels each default to IsVisible = true
    /// and flash stacked for a frame.
    /// </summary>
    [AvaloniaFact]
    public void LoadingOverlayCoversTheShellUntilInitialized()
    {
        var shell = new MainWindowViewModel(ApplicationComposition.Create(), () => null);
        var window = new Views.MainWindow { DataContext = shell };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            TextBlock overlay = window.GetVisualDescendants().OfType<TextBlock>()
                .First(x => x.Text == FFXIVSubmarineLedger.Application.Localization.Loc.Get("main.loading"));
            Assert.True(overlay.IsEffectivelyVisible);

            TextBlock title = window.GetVisualDescendants().OfType<TextBlock>()
                .First(x => x.Classes.Contains("page-title"));
            Assert.False(title.IsEffectivelyVisible);

            shell.IsLoading = false;
            Dispatcher.UIThread.RunJobs();

            Assert.False(overlay.IsEffectivelyVisible);
            Assert.True(title.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void StatisticsComesBeforeTheLedgerPage()
    {
        (Window window, MainWindowViewModel shell) = Show();

        List<string> labels =
        [
            .. window.GetVisualDescendants().OfType<Button>()
                .Where(x => x.Classes.Contains("nav"))
                .Select(x => x.Content?.ToString() ?? string.Empty),
        ];

        Assert.Equal(
            ["收艇记账", "收益统计", "收艇记录", "角色管理", "设置"],
            labels);

        window.Close();
        _ = shell;
    }

    [AvaloniaTheory]
    [InlineData(NavigationPage.Ledger)]
    [InlineData(NavigationPage.Statistics)]
    public void FilterSitsInTheTitleBar(NavigationPage page)
    {
        (Window window, MainWindowViewModel shell) = Show();
        shell.CurrentPage = page;
        Dispatcher.UIThread.RunJobs();

        // Title bar = the Border wrapping the page title; both filter dropdowns belong inside it.
        TextBlock title = window.GetVisualDescendants().OfType<TextBlock>()
            .First(x => x.Classes.Contains("page-title"));
        Border header = title.GetVisualAncestors().OfType<Border>().First();

        List<ComboBox> filters =
        [
            .. window.GetVisualDescendants().OfType<ComboBox>()
                .Where(x => x.Bounds.Width > 0),
        ];

        Assert.Equal(2, filters.Count);
        foreach (ComboBox filter in filters)
        {
            Assert.Contains(filter, header.GetVisualDescendants().OfType<ComboBox>());
        }

        window.Close();
    }

    [AvaloniaFact]
    public void OtherPagesHaveNoFilter()
    {
        (Window window, MainWindowViewModel shell) = Show();
        shell.CurrentPage = NavigationPage.Characters;
        Dispatcher.UIThread.RunJobs();

        // The character page has its own combo boxes (house district/ward/plot); the filter bar
        // is the pair inside the title bar, and those must stay collapsed outside the two pages.
        TextBlock title = window.GetVisualDescendants().OfType<TextBlock>()
            .First(x => x.Classes.Contains("page-title"));
        Border header = title.GetVisualAncestors().OfType<Border>().First();

        Assert.DoesNotContain(
            header.GetVisualDescendants().OfType<ComboBox>(),
            x => x.Bounds.Width > 0);

        window.Close();
    }

    /// <summary>
    /// The window icon must actually load: a wrong resource path makes Avalonia throw while building
    /// the window, reading as "double-click does nothing" — far worse than an ugly icon.
    /// </summary>
    [AvaloniaFact]
    public void WindowIconLoads()
    {
        (Window window, _) = Show();

        Assert.NotNull(window.Icon);

        window.Close();
    }


    /// <summary>
    /// The whole title bar row must hit-test, not just the title glyphs: dragging or double-clicking
    /// the empty space left of the caption buttons has to move / maximize the window too.
    /// </summary>
    [AvaloniaFact]
    public void TitleBarBlankAreaIsHitTestableAndButtonsStillClick()
    {
        (Window window, _) = Show();
        try
        {
            Views.TitleBar bar = window.GetVisualDescendants().OfType<Views.TitleBar>().First();
            Point blank = bar.TranslatePoint(new Point(bar.Bounds.Width - 150, bar.Bounds.Height / 2), window)!.Value;

            object? hit = window.InputHitTest(blank);
            Assert.NotNull(hit);

            Button max = bar.GetVisualDescendants().OfType<Button>().First(x => x.Name == "MaxButton");
            Point center = max.TranslatePoint(new Point(max.Bounds.Width / 2, max.Bounds.Height / 2), window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(WindowState.Maximized, window.WindowState);
        }
        finally
        {
            window.Close();
        }
    }

    private static (Window Window, MainWindowViewModel Shell) Show()
    {
        // The loading overlay hides the shell until InitializeAsync finishes; these tests build the
        // view model directly, so lift the gate by hand.
        var shell = new MainWindowViewModel(ApplicationComposition.Create(), () => null) { IsLoading = false };
        var window = new Views.MainWindow { DataContext = shell };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, shell);
    }
}
