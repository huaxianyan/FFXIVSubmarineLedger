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
    int HousePlot,
    string ApartmentName = "",
    string ApartmentDistrict = "",
    int ApartmentWard = 0,
    int ApartmentRoom = 0,
    string FreeCompanyTag = "")
{
    public static CharacterProfile Empty { get; } = new(string.Empty, string.Empty, string.Empty, 0, 0, string.Empty, string.Empty, 0, 0, string.Empty);

    /// <summary>Trimmed copy, checked against the district list and the game's 30 wards / 60 plots / 90 rooms.</summary>
    public CharacterProfile Normalized()
    {
        string freeCompany = FreeCompanyName?.Trim() ?? string.Empty;
        string freeCompanyTag = FreeCompanyTag?.Trim() ?? string.Empty;
        string houseName = HouseName?.Trim() ?? string.Empty;
        string district = HouseDistrict?.Trim() ?? string.Empty;
        string apartmentName = ApartmentName?.Trim() ?? string.Empty;
        string apartmentDistrict = ApartmentDistrict?.Trim() ?? string.Empty;

        if (district.Length > 0 && !HouseDistricts.All.Contains(district))
            throw new ValidationException(Loc.Get("validation.houseDistrictUnknown"));
        if (apartmentDistrict.Length > 0 && !HouseDistricts.All.Contains(apartmentDistrict))
            throw new ValidationException(Loc.Get("validation.houseDistrictUnknown"));

        if (HouseWard is < 0 or > HouseDistricts.MaxWard || HousePlot is < 0 or > HouseDistricts.MaxPlot)
            throw new ValidationException(Loc.Get("validation.housePositionInvalid"));
        if (ApartmentWard is < 0 or > HouseDistricts.MaxWard || ApartmentRoom is < 0 or > HouseDistricts.MaxRoom)
            throw new ValidationException(Loc.Get("validation.apartmentPositionInvalid"));

        return new CharacterProfile(
            freeCompany, houseName, district, HouseWard, HousePlot,
            apartmentName, apartmentDistrict, ApartmentWard, ApartmentRoom, freeCompanyTag);
    }
}
