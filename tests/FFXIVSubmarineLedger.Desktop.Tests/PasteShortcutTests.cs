using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FFXIVSubmarineLedger.Desktop.Views;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Ctrl+V must reach text boxes. The records page registers a window-level hook to grab screenshots
/// from the clipboard; it used IsVisible, which stays true while a parent panel hides the page, and
/// its tunnel handler swallowed the key in every box of every page.
/// </summary>
public sealed class PasteShortcutTests
{
    [AvaloniaFact]
    public void HiddenRecordsPage_DoesNotSwallowCtrlVInTextBox()
    {
        TextBox box = new();
        var hidden = new Panel { IsVisible = false, Children = { new RecordsPageView() } };
        var window = new Window { Content = new Grid { Children = { hidden, box } }, Width = 600, Height = 400 };

        try
        {
            window.Show();
            window.Activate();
            box.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.True(CtrlVReachedUnhandled(window, box), "Ctrl+V was swallowed with the records page hidden");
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
            window.Activate();
            box.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.True(CtrlVReachedUnhandled(window, box), "Ctrl+V was swallowed while a text box held focus");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>True when the key event reached the bubble phase without being marked handled.</summary>
    private static bool CtrlVReachedUnhandled(Window window, TextBox box)
    {
        bool handled = false;
        bool visited = false;

        // Registered after the records page hooked the window, so this tunnel handler runs after it
        // and sees whatever it did to the event. Bubble is useless here: the TextBox marks the key
        // handled itself when it pastes.
        window.AddHandler(
            InputElement.KeyDownEvent,
            (_, e) =>
            {
                if (e.Key == Key.V)
                {
                    visited = true;
                    handled = e.Handled;
                }
            },
            RoutingStrategies.Tunnel);

        var args = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.V,
            KeyModifiers = KeyModifiers.Control,
        };
        box.RaiseEvent(args);
        Dispatcher.UIThread.RunJobs();

        Assert.True(visited, "Ctrl+V never reached the tunnel handler");
        return !handled;
    }
}
