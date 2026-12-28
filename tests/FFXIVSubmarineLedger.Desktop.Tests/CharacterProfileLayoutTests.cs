using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>Add and edit keep optional profile inputs collapsed; the display card shows its three labeled profile rows directly.</summary>
public sealed class CharacterProfileLayoutTests
{
    [AvaloniaFact]
    public async Task ProfileFieldsAreCollapsedInAddAndEditWhileDisplayShowsThreeLabeledRows()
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

            CharacterRowViewModel row = manager.Rows[0];
            Assert.Empty(VisibleCombos(window));
            Assert.Equal(1, VisibleProfileTitles(window));
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == "部队");
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == "房屋");
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == "公寓");
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == "拂晓 «oops!»");
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == row.ProfileFreeCompany);
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == row.ProfileHouse);
            Assert.Contains(VisibleTextBlocks(window), x => x.Text == row.ProfileApartment);
            Assert.DoesNotContain(VisibleTextBoxes(window), x => x.PlaceholderText == "简写（可留空）");
            Assert.DoesNotContain(VisibleTextBlocks(window), x => x.Text == "拂晓 · 海边小屋 · 海雾村 第 12 区 24 号地");
            Assert.Single(VisibleWorldIcons(window));

            manager.ToggleAddProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(6, VisibleCombos(window).Count);
            Assert.Single(VisibleTextBoxes(window), x => x.PlaceholderText == "简写（可留空）");

            manager.ToggleAddProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(VisibleCombos(window));
            Assert.DoesNotContain(VisibleTextBoxes(window), x => x.PlaceholderText == "简写（可留空）");

            row.BeginEdit();
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(VisibleCombos(window));
            Assert.Equal(2, VisibleProfileTitles(window));
            Assert.DoesNotContain(VisibleTextBoxes(window), x => x.PlaceholderText == "简写（可留空）");
            Assert.DoesNotContain(VisibleTextBlocks(window), x => x.Text == row.ProfileFreeCompany);
            Assert.DoesNotContain(VisibleTextBlocks(window), x => x.Text == row.ProfileHouse);
            Assert.DoesNotContain(VisibleTextBlocks(window), x => x.Text == row.ProfileApartment);
            Assert.Empty(VisibleWorldIcons(window));

            row.ToggleProfileCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(6, VisibleCombos(window).Count);
            Assert.Single(VisibleTextBoxes(window), x => x.PlaceholderText == "简写（可留空）");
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

    private static List<TextBox> VisibleTextBoxes(Window window) =>
        [.. window.GetVisualDescendants().OfType<TextBox>().Where(x => x.IsEffectivelyVisible)];

    private static List<Avalonia.Controls.Shapes.Path> VisibleWorldIcons(Window window) =>
        [.. window.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()
            .Where(x => x.Classes.Contains("world-icon") && x.IsEffectivelyVisible)];

    private static int VisibleProfileTitles(Window window) =>
        VisibleTextBlocks(window).Count(x => x.Text == "角色资料（选填）");
}
