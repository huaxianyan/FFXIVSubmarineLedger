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
    public void ConfirmationLabelsNotifyAndProfileCountFollowsEditFields()
    {
        CharacterManagerViewModel manager = CreateManager();
        CharacterRowViewModel row = new(Sample.Character, manager);
        List<string> changed = [];
        row.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? string.Empty);

        row.IsPendingSaveConfirm = true;
        Assert.Equal(Application.Localization.Loc.Get("characters.confirmSave"), row.SaveLabel);
        Assert.Contains(nameof(CharacterRowViewModel.SaveLabel), changed);

        row.IsPendingDelete = true;
        Assert.Equal(Application.Localization.Loc.Get("characters.confirmDelete"), row.DeleteLabel);
        Assert.Contains(nameof(CharacterRowViewModel.DeleteLabel), changed);

        row.BeginEdit();
        changed.Clear();
        row.EditFreeCompanyName = string.Empty;
        row.EditFreeCompanyTag = string.Empty;
        Assert.Equal(Application.Localization.Loc.Format("characters.profileFilledCount", 2), row.ProfileCountLabel);
        Assert.Contains(nameof(CharacterRowViewModel.ProfileCountLabel), changed);

        changed.Clear();
        row.Relocalize();
        Assert.Contains(nameof(CharacterRowViewModel.ToggleLabel), changed);
        Assert.Contains(nameof(CharacterRowViewModel.SaveLabel), changed);
        Assert.Contains(nameof(CharacterRowViewModel.DeleteLabel), changed);

        row.SetSubmarines([new Submarine { CharacterId = row.Id, Name = "Blackberry" }]);
        SubmarineRowViewModel submarine = row.Submarines[0];
        List<string> submarineChanged = [];
        submarine.PropertyChanged += (_, e) => submarineChanged.Add(e.PropertyName ?? string.Empty);
        submarine.Relocalize();
        Assert.Contains(nameof(SubmarineRowViewModel.CountedName), submarineChanged);
    }

    [Fact]
    public async Task EditFieldsStartFromTheModel()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];
        row.BeginEdit();

        Assert.Equal("拂晓", row.EditFreeCompanyName);
        Assert.Equal("oops!", row.EditFreeCompanyTag);
        Assert.Equal("海边小屋", row.EditHouseName);
        Assert.Equal(HouseDistricts.Mist, row.EditHouseDistrict);
        Assert.Equal("12", row.EditHouseWard);
        Assert.Equal("24", row.EditHousePlot);
        Assert.Equal("海雾公寓", row.EditApartmentName);
        Assert.Equal(HouseDistricts.Mist, row.EditApartmentDistrict);
        Assert.Equal("12", row.EditApartmentWard);
        Assert.Equal("34", row.EditApartmentRoom);
    }

    [Fact]
    public async Task ToProfileReflectsEditsAndDropsBlanks()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];
        row.BeginEdit();

        row.EditFreeCompanyName = " 新部队 ";
        row.EditFreeCompanyTag = " OOPS ";
        row.EditHouseName = string.Empty;
        row.EditHouseDistrict = HouseDistricts.Shirogane;
        row.EditHouseWard = string.Empty;
        row.EditHousePlot = "7";
        row.EditApartmentName = " 新公寓 ";
        row.EditApartmentDistrict = HouseDistricts.Goblet;
        row.EditApartmentWard = "3";
        row.EditApartmentRoom = string.Empty;

        CharacterProfile profile = row.ToProfile();

        Assert.Equal(" 新部队 ", profile.FreeCompanyName);
        Assert.Equal(" OOPS ", profile.FreeCompanyTag);
        Assert.Equal(string.Empty, profile.HouseName);
        Assert.Equal(HouseDistricts.Shirogane, profile.HouseDistrict);
        Assert.Equal(0, profile.HouseWard);
        Assert.Equal(7, profile.HousePlot);
        Assert.Equal(" 新公寓 ", profile.ApartmentName);
        Assert.Equal(HouseDistricts.Goblet, profile.ApartmentDistrict);
        Assert.Equal(3, profile.ApartmentWard);
        Assert.Equal(0, profile.ApartmentRoom);
    }

    [Fact]
    public async Task CancelEditRestoresTheModelValues()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];
        row.BeginEdit();
        row.EditFreeCompanyName = "改过";
        row.EditFreeCompanyTag = "改过简写";
        row.EditHouseWard = "3";
        row.EditApartmentName = "改过公寓";
        row.IsProfileExpanded = true;

        row.CancelEditCommand.Execute(null);

        Assert.Equal("拂晓", row.EditFreeCompanyName);
        Assert.Equal("oops!", row.EditFreeCompanyTag);
        Assert.Equal("12", row.EditHouseWard);
        Assert.Equal("海雾公寓", row.EditApartmentName);
        Assert.False(row.IsProfileExpanded);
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
        Assert.Equal(91, row.RoomOptions.Count);
        Assert.Equal("0", row.RoomOptions[0].Value);
        Assert.Equal("90", row.RoomOptions[^1].Value);
    }

    [Fact]
    public void DetailsAreHiddenWhenNothingWasFilledIn()
    {
        CharacterManagerViewModel manager = CreateManager();
        CharacterRowViewModel row = new(new Character { Name = "P", World = "Titan" }, manager);

        Assert.False(row.HasDetails);
        Assert.Equal(string.Empty, row.DetailsLabel);
        Assert.Equal(string.Empty, row.ProfileFreeCompany);
        Assert.Equal(string.Empty, row.ProfileHouse);
        Assert.Equal(string.Empty, row.ProfileApartment);
        Assert.False(row.HasProfileFreeCompany);
        Assert.False(row.HasProfileHouse);
        Assert.False(row.HasProfileApartment);
    }

    [Fact]
    public async Task DetailsShowTheFilledFieldsOnly()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        CharacterRowViewModel row = manager.Rows[0];

        Assert.True(row.HasDetails);
        Assert.Contains("拂晓", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("«oops!»", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("海边小屋", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("海雾村", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("12", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("24", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("海雾公寓", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("34", row.DetailsLabel, StringComparison.Ordinal);
        Assert.Contains("海雾村 第 12 区 34 号室", row.ApartmentLabel, StringComparison.Ordinal);
        Assert.Equal(3, row.ProfileGroupCount);
        Assert.Equal("拂晓 «oops!»", row.ProfileFreeCompany);
        Assert.Equal("海边小屋 · 海雾村 第 12 区 24 号地", row.ProfileHouse);
        Assert.Equal("海雾公寓 · 海雾村 第 12 区 34 号室", row.ProfileApartment);
        Assert.True(row.HasProfileFreeCompany);
        Assert.True(row.HasProfileHouse);
        Assert.True(row.HasProfileApartment);
    }

    [Fact]
    public void FreeCompanyAndHouseWithTheSameNameStayInSeparateRows()
    {
        CharacterManagerViewModel manager = CreateManager();
        CharacterRowViewModel row = new(new Character
        {
            Name = "P",
            World = "Titan",
            FreeCompanyName = "Berry Paradise",
            FreeCompanyTag = "oops!",
            HouseName = "Berry Paradise",
            HouseDistrict = HouseDistricts.Goblet,
            HouseWard = 2,
            HousePlot = 10,
        }, manager);

        Assert.Equal("Berry Paradise «oops!»", row.ProfileFreeCompany);
        Assert.Equal("Berry Paradise · 高脚孤丘 第 2 区 10 号地", row.ProfileHouse);
        Assert.Equal(string.Empty, row.ProfileApartment);
    }

    [Fact]
    public void ApartmentAloneStillShowsOnlyItsOwnRow()
    {
        CharacterManagerViewModel manager = CreateManager();
        CharacterRowViewModel row = new(new Character
        {
            Name = "P",
            World = "Titan",
            ApartmentName = "海雾公寓",
            ApartmentDistrict = HouseDistricts.Mist,
            ApartmentWard = 12,
            ApartmentRoom = 34,
        }, manager);

        Assert.Equal("海雾公寓 · 海雾村 第 12 区 34 号室", row.ProfileApartment);
        Assert.Equal(string.Empty, row.ProfileFreeCompany);
        Assert.Equal(string.Empty, row.ProfileHouse);
        Assert.True(row.HasProfileApartment);
        Assert.False(row.HasProfileFreeCompany);
        Assert.False(row.HasProfileHouse);
    }

    [Fact]
    public void FreeCompanyTagAloneStillShowsItsProfileRow()
    {
        CharacterManagerViewModel manager = CreateManager();
        CharacterRowViewModel row = new(new Character
        {
            Name = "P",
            World = "Titan",
            FreeCompanyTag = "oops!",
        }, manager);

        Assert.Equal("«oops!»", row.ProfileFreeCompany);
        Assert.True(row.HasProfileFreeCompany);
        Assert.Equal("«oops!»", row.FreeCompanyLabel);

        row.BeginEdit();
        row.EditFreeCompanyTag = string.Empty;
        Assert.Equal(Application.Localization.Loc.Get("characters.profileUnfilled"), row.ProfileCountLabel);
    }

    [Fact]
    public async Task ProfilePanelsStartCollapsedInAddAndEdit()
    {
        CharacterManagerViewModel manager = CreateManager();
        await manager.LoadAsync();

        Assert.False(manager.IsAddProfileExpanded);
        manager.ToggleAddProfileCommand.Execute(null);
        Assert.True(manager.IsAddProfileExpanded);

        CharacterRowViewModel row = manager.Rows[0];
        Assert.False(row.IsProfileExpanded);
        row.BeginEdit();
        Assert.False(row.IsProfileExpanded);
        row.ToggleProfileCommand.Execute(null);
        Assert.True(row.IsProfileExpanded);
    }
}
