using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Ledger page layout: the amount must not cover the delete button, and the character name (with
/// world) must not be ellipsized away.
///
/// Both were caught too late by eyeballing screenshots; here the real laid-out bounds are measured.
/// </summary>
public sealed class LedgerLayoutTests
{
    [AvaloniaFact]
    public void AmountDoesNotOverlapTheDeleteButton()
    {
        (Window window, _) = Show();

        var deleteButton = window.GetVisualDescendants().OfType<Button>()
            .First(x => x.Content as string is "删除");
        TextBlock amount = Label(window, x => x.Text?.Contains("万 Gil", StringComparison.Ordinal) == true
                                               || x.Text?.EndsWith(" Gil", StringComparison.Ordinal) == true);

        Rect button = Bounds(window, deleteButton);
        Rect money = Bounds(window, amount);

        Assert.True(amount.Bounds.Width > 0, "金额没被渲染出来");
        Assert.True(money.Right <= button.Left,
            $"金额右边缘 {money.Right:0.#} 越过了删除按钮左边缘 {button.Left:0.#}");
        Assert.True(money.Intersects(button) == false, "金额和删除按钮重叠了");

        window.Close();
    }

    [AvaloniaFact]
    public void CharacterLabelShowsBothNameAndWorld()
    {
        (Window window, _) = Show();

        // Two-line block: submarine name, then "character @ world". The second line must not truncate.
        TextBlock character = Label(window, x => x.Text?.Contains(" @ ", StringComparison.Ordinal) == true);

        string full = character.Text!;
        double needed = Measure(character, full);

        Assert.True(character.Bounds.Width + 1 >= needed,
            $"角色行宽 {character.Bounds.Width:0.#} 放不下「{full}」需要的 {needed:0.#}，会被省略号截掉");

        window.Close();
    }

    [AvaloniaFact]
    public void SubmarineNameIsAboveTheCharacterLine()
    {
        (Window window, _) = Show();

        TextBlock submarine = Label(window, x => x.Text == "Blackberry");
        TextBlock character = Label(window, x => x.Text?.Contains(" @ ", StringComparison.Ordinal) == true);

        Assert.True(submarine.Bounds.Top < character.Bounds.Top, "艇名应该在角色行上方");

        window.Close();
    }

    [AvaloniaFact]
    public void NewestRecordComesFirst()
    {
        (Window window, LedgerPageViewModel ledger) = Show();

        List<DateOnly> dates = [.. ledger.Records.Select(x => DateOnly.Parse(x.DateLabel))];
        Assert.Equal(dates.OrderByDescending(x => x), dates);

        window.Close();
    }

    private static double Measure(TextBlock reference, string text)
    {
        var formatted = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(reference.FontFamily, reference.FontStyle, reference.FontWeight),
            reference.FontSize,
            Brushes.Black);

        return formatted.Width;
    }

    private static TextBlock Label(Window window, Func<TextBlock, bool> predicate) =>
        window.GetVisualDescendants().OfType<TextBlock>().First(predicate);

    /// <summary>Control position in its own window's coordinates, for cross-layer comparison.</summary>
    private static Rect Bounds(Window window, Control control)
    {
        Point origin = control.TranslatePoint(default, window) ?? default;
        return new Rect(origin, control.Bounds.Size);
    }

    private static (Window Window, LedgerPageViewModel Ledger) Show()
    {
        var ledger = new LedgerPageViewModel(
            Sample.RecordRepository, Sample.SubmarineRepository, Sample.Characters, () => null,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()));

        ledger.LoadAsync().GetAwaiter().GetResult();

        var window = new Window
        {
            Content = new Views.LedgerPageView { DataContext = ledger },
            Width = 1200,
            Height = 700,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, ledger);
    }
}
