using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Desktop.Views;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Ctrl+V must reach text boxes. The records page registers a window-level hook to grab screenshots
/// from the clipboard; it used IsVisible, which stays true while a parent panel hides the page, and
/// its tunnel handler swallowed the key in every box of every page.
/// </summary>
public sealed class PasteShortcutTests
{
    private sealed class NoIconSource : FFXIVSubmarineLedger.Desktop.Services.IItemIconSource
    {
        public Task<Bitmap?> GetAsync(uint itemId, CancellationToken ct = default) =>
            Task.FromResult<Bitmap?>(null);
    }

    private static CharacterManagerViewModel CreateCharacters() =>
        new(Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);

    private static RecordsPageViewModel CreateRecords(CharacterManagerViewModel characters) =>
        new(
            () => null,
            characters,
            Sample.Characters,
            Sample.RecordRepository,
            Sample.SubmarineRepository,
            new Lazy<ItemCatalog>(() => ItemCatalog.Load()),
            new NoIconSource(),
            new ChatLogDump(Path.Combine(Path.GetTempPath(), "subledger-tests-" + Guid.NewGuid().ToString("N"))));

    [AvaloniaFact]
    public void HiddenRecordsPage_DoesNotSwallowCtrlVInTextBox()
    {
        TextBox box = new();
        var hidden = new Panel { IsVisible = false, Children = { new RecordsPageView() } };
        var window = new Window { Content = new Grid { Children = { hidden, box } }, Width = 600, Height = 400 };

        try
        {
            window.Show();
            box.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.True(CtrlVIsUnhandled(box), "Ctrl+V was swallowed with the records page hidden");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void VisibleRecordsPage_LeavesCtrlVToFocusedTextBox()
    {
        TextBox box = new();
        var page = new Panel { Children = { new RecordsPageView() } };
        var window = new Window { Content = new Grid { Children = { page, box } }, Width = 600, Height = 400 };

        try
        {
            window.Show();
            box.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.True(CtrlVIsUnhandled(box), "Ctrl+V was swallowed while a text box held focus");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void VisibleRecordsPage_TakesCtrlVWhenFocusIsNotText()
    {
        CharacterManagerViewModel characters = CreateCharacters();
        var page = new Panel { Children = { new RecordsPageView { DataContext = CreateRecords(characters) } } };
        Button button = new() { Content = "pick" };
        var window = new Window { Content = new Grid { Children = { page, button } }, Width = 600, Height = 400 };

        try
        {
            window.Show();
            button.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.False(CtrlVIsUnhandled(button), "Ctrl+V should still read the clipboard when no box has focus");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void CharactersPage_LeavesCtrlVToSubmarineNameBox()
    {
        CharacterManagerViewModel characters = CreateCharacters();
        var view = new CharacterManagerView { DataContext = characters };
        var window = new Window { Content = view, Width = 900, Height = 700 };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            TextBox slot = view.GetVisualDescendants().OfType<TextBox>()
                .First(box => !ReferenceEquals(box, view.FindControl<TextBox>("NewNameBox"))
                    && !ReferenceEquals(box, view.FindControl<TextBox>("NewWorldBox")));

            slot.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.True(CtrlVIsUnhandled(slot), "Ctrl+V was swallowed in the submarine name box");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void CharactersPage_TakesCtrlVForAddNameBox()
    {
        CharacterManagerViewModel characters = CreateCharacters();
        var view = new CharacterManagerView { DataContext = characters };
        var window = new Window { Content = view, Width = 900, Height = 700 };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            TextBox nameBox = view.FindControl<TextBox>("NewNameBox")!;
            nameBox.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.False(CtrlVIsUnhandled(nameBox), "Ctrl+V in the add-area name box should split name@world");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void CharactersPage_TakesCtrlVWhenFocusIsButton()
    {
        CharacterManagerViewModel characters = CreateCharacters();
        var view = new CharacterManagerView { DataContext = characters };
        var window = new Window { Content = view, Width = 900, Height = 700 };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Button button = view.GetVisualDescendants().OfType<Button>().First();
            button.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.False(CtrlVIsUnhandled(button), "Ctrl+V off any text box should still fill the add area");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Raised on the source control itself. The probe sits on that control's tunnel phase, which runs
    /// after every ancestor hook (window included), so it sees the final Handled state regardless of
    /// who registered first.
    /// </summary>
    private static bool CtrlVIsUnhandled(Control source)
    {
        bool handled = false;
        bool visited = false;

        source.AddHandler(
            InputElement.KeyDownEvent,
            (_, e) =>
            {
                if (e.Key == Key.V)
                {
                    visited = true;
                    handled = e.Handled;
                }
            },
            RoutingStrategies.Tunnel,
            handledEventsToo: true);

        var args = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.V,
            KeyModifiers = KeyModifiers.Control,
        };
        source.RaiseEvent(args);
        Dispatcher.UIThread.RunJobs();

        Assert.True(visited, "Ctrl+V never reached the probe");
        return !handled;
    }
}
