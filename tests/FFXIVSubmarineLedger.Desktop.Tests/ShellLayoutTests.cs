using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

        Assert.DoesNotContain(
            window.GetVisualDescendants().OfType<ComboBox>(),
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

    private static (Window Window, MainWindowViewModel Shell) Show()
    {
        var shell = new MainWindowViewModel(ApplicationComposition.Create(), () => null);
        var window = new Views.MainWindow { DataContext = shell };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, shell);
    }
}
