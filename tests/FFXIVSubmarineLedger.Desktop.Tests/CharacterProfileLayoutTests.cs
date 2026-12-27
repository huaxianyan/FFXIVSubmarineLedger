using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>Optional profile inputs stay hidden until the user opens the collapsed bar in every state.</summary>
public sealed class CharacterProfileLayoutTests
{
    [AvaloniaFact]
    public async Task ProfileFieldsAreHiddenUntilExpandedInAddDisplayAndEdit()
    {
        var manager = new CharacterManagerViewModel(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);
        await manager.LoadAsync();
        var window = new Window
        {
            Content = new Views.CharacterManagerView { DataContext = manager },
            Width = 1100,
            Height = 900,
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.Empty(VisibleCombos(window));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<TextBlock>(),
                x => x.IsEffectivelyVisible && (x.Text ?? string.Empty).Contains("海雾公寓", StringComparison.Ordinal));

            manager.ToggleAddProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(6, VisibleCombos(window).Count);

            manager.ToggleAddProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(VisibleCombos(window));

            CharacterRowViewModel row = manager.Rows[0];
            row.ToggleProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(
                window.GetVisualDescendants().OfType<TextBlock>(),
                x => x.IsEffectivelyVisible
                     && (x.Text ?? string.Empty).Contains("海雾公寓 · 海雾村 第 12 区 34 号室", StringComparison.Ordinal));

            row.ToggleProfileCommand.Execute(null);
            row.BeginEdit();
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(VisibleCombos(window));

            row.ToggleProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(6, VisibleCombos(window).Count);
        }
        finally
        {
            window.Close();
        }
    }

    private static List<ComboBox> VisibleCombos(Window window) =>
        [.. window.GetVisualDescendants().OfType<ComboBox>().Where(x => x.IsEffectivelyVisible)];
}
