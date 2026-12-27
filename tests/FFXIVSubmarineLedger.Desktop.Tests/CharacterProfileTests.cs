using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Characters;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Optional profile details on the character card: the edit fields start from the model, the
/// dropdowns carry the full game ranges, and the display line stays hidden until something is filled in.
/// </summary>
public sealed class CharacterProfileTests
{
    private static CharacterManagerViewModel CreateManager() =>
        new(Sample.Characters, Sample.Roster, Sample.SubmarineRepository, Sample.RecordRepository, () => null);

    [Fact]
    public async Task EditFieldsStartFromTheModel()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];
        row.BeginEdit();

        Assert.Equal("拂晓", row.EditFreeCompanyName);
        Assert.Equal("海边小屋", row.EditHouseName);
        Assert.Equal(HouseDistricts.Mist, row.EditHouseDistrict);
        Assert.Equal("12", row.EditHouseWard);
        Assert.Equal("24", row.EditHousePlot);
    }

    [Fact]
    public async Task ToProfileReflectsEditsAndDropsBlanks()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];
        row.BeginEdit();

        row.EditFreeCompanyName = " 新部队 ";
        row.EditHouseName = string.Empty;
        row.EditHouseDistrict = HouseDistricts.Shirogane;
        row.EditHouseWard = string.Empty;
        row.EditHousePlot = "7";

        CharacterProfile profile = row.ToProfile();

        Assert.Equal(" 新部队 ", profile.FreeCompanyName);
        Assert.Equal(string.Empty, profile.HouseName);
        Assert.Equal(HouseDistricts.Shirogane, profile.HouseDistrict);
        Assert.Equal(0, profile.HouseWard);
        Assert.Equal(7, profile.HousePlot);
    }

    [Fact]
    public async Task CancelEditRestoresTheModelValues()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];
        row.BeginEdit();
        row.EditFreeCompanyName = "改过";
        row.EditHouseWard = "3";

        row.CancelEditCommand.Execute(null);

        Assert.Equal("拂晓", row.EditFreeCompanyName);
        Assert.Equal("12", row.EditHouseWard);
        Assert.False(row.IsEditing);
    }

    [Fact]
    public void DropdownsCoverTheFullRangesWithAnUnsetChoice()
    {
        CharacterManagerViewModel manager = CreateManager();
        CharacterRowViewModel row = new(new Character { Name = "P", World = "Titan" }, manager);

        Assert.Equal(6, row.DistrictOptions.Count);
        Assert.Equal(string.Empty, row.DistrictOptions[0].Value);
        Assert.Equal(HouseDistricts.Mist, row.DistrictOptions[1].Value);
        Assert.Equal(31, row.WardOptions.Count);
        Assert.Equal("0", row.WardOptions[0].Value);
        Assert.Equal("30", row.WardOptions[^1].Value);
        Assert.Equal(61, row.PlotOptions.Count);
        Assert.Equal("0", row.PlotOptions[0].Value);
        Assert.Equal("60", row.PlotOptions[^1].Value);
    }

    [Fact]
    public void DetailsAreHiddenWhenNothingWasFilledIn()
    {
        CharacterManagerViewModel manager = CreateManager();
        CharacterRowViewModel row = new(new Character { Name = "P", World = "Titan" }, manager);

        Assert.False(row.HasDetails);
        Assert.Equal(string.Empty, row.DetailsLabel);
    }

    [Fact]
    public async Task DetailsShowTheFilledFieldsOnly()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];

        Assert.True(row.HasDetails);
        Assert.Contains("拂晓", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("海边小屋", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("海雾村", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("12", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("24", row.DetailsLabel, StringComparison.Ordinal);
    }
}
