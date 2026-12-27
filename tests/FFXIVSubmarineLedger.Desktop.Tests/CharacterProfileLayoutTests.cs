using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>Add and edit keep optional profile inputs collapsed; the display card shows its two lines directly.</summary>
public sealed class CharacterProfileLayoutTests
{
    [AvaloniaFact]
    public async Task ProfileFieldsAreCollapsedInAddAndEditWhileDisplayShowsTwoLines()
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
            Assert.Equal(1, VisibleProfileTitles(window));
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == "拂晓 · 海边小屋 · 海雾村 第 12 区 24 号地");
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == "海雾公寓 · 海雾村 第 12 区 34 号室");

            manager.ToggleAddProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(6, VisibleCombos(window).Count);

            manager.ToggleAddProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(VisibleCombos(window));

            CharacterRowViewModel row = manager.Rows[0];
            row.BeginEdit();
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(VisibleCombos(window));
            Assert.Equal(2, VisibleProfileTitles(window));
            Assert.DoesNotContain(VisibleTextBlocks(window), x => x.Text == row.ProfileLine1);
            Assert.DoesNotContain(VisibleTextBlocks(window), x => x.Text == row.ProfileLine2);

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

    private static List<TextBlock> VisibleTextBlocks(Window window) =>
        [.. window.GetVisualDescendants().OfType<TextBlock>().Where(x => x.IsEffectivelyVisible)];

    private static int VisibleProfileTitles(Window window) =>
        VisibleTextBlocks(window).Count(x => x.Text == "角色资料（选填）");
}
