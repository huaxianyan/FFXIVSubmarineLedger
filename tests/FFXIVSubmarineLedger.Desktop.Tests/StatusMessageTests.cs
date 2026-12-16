using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Repeated identical feedback must still raise the toast: the generated property setter used
/// to swallow the second assignment, so the same action twice stayed silent.
/// </summary>
public sealed class StatusMessageTests
{
    [Fact]
    public async Task RepeatedSameText_NotifiesEveryTime()
    {
        CharacterManagerViewModel manager = new(
            Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);

        await manager.LoadAsync();

        int notifications = 0;
        manager.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CharacterManagerViewModel.StatusMessage))
                notifications++;
        };

        manager.StatusMessage = "已保存";
        manager.StatusMessage = "已保存";

        Assert.Equal(2, notifications);
    }
}
