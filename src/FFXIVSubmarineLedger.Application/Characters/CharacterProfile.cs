using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Application.Characters;

/// <summary>Optional profile details on the character card; blank means not filled in.</summary>
public sealed record CharacterProfile(
    string FreeCompanyName,
    string HouseName,
    string HouseDistrict,
    int HouseWard,
    int HousePlot)
{
    public static CharacterProfile Empty { get; } = new(string.Empty, string.Empty, string.Empty, 0, 0);

    /// <summary>Trimmed copy, checked against the district list and the game's 30 wards / 60 plots.</summary>
    public CharacterProfile Normalized()
    {
        string freeCompany = FreeCompanyName?.Trim() ?? string.Empty;
        string houseName = HouseName?.Trim() ?? string.Empty;
        string district = HouseDistrict?.Trim() ?? string.Empty;

        if (district.Length > 0 && !HouseDistricts.All.Contains(district))
            throw new ValidationException(Loc.Get("validation.houseDistrictUnknown"));

        if (HouseWard is < 0 or > HouseDistricts.MaxWard || HousePlot is < 0 or > HouseDistricts.MaxPlot)
            throw new ValidationException(Loc.Get("validation.housePositionInvalid"));

        return new CharacterProfile(freeCompany, houseName, district, HouseWard, HousePlot);
    }
}
