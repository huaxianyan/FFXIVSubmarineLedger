using System.Globalization;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// Choices for the optional house fields. Built from the current language on every call so a
/// language switch picks up new labels; "0" and "" are the "not filled in" entries.
/// </summary>
public static class HouseProfileOptions
{
    public const string UnsetCount = "0";
    public const string UnsetDistrict = "";

    private static readonly (string Value, string LocKey)[] DistrictKeys =
    [
        (HouseDistricts.Mist, "characters.district.mist"),
        (HouseDistricts.LavenderBeds, "characters.district.lavender"),
        (HouseDistricts.Goblet, "characters.district.goblet"),
        (HouseDistricts.Shirogane, "characters.district.shirogane"),
        (HouseDistricts.Empyreum, "characters.district.empyreum"),
    ];

    public static IReadOnlyList<HouseOption> Districts() =>
    [
        new HouseOption(UnsetDistrict, Loc.Get("characters.unset")),
        .. DistrictKeys.Select(entry => new HouseOption(entry.Value, Loc.Get(entry.LocKey))),
    ];

    public static IReadOnlyList<HouseOption> Wards() =>
    [
        new HouseOption(UnsetCount, Loc.Get("characters.unset")),
        .. Enumerable.Range(1, HouseDistricts.MaxWard)
            .Select(number => new HouseOption(
                number.ToString(CultureInfo.InvariantCulture),
                Loc.Format("characters.wardFormat", number))),
    ];

    public static IReadOnlyList<HouseOption> Plots() =>
    [
        new HouseOption(UnsetCount, Loc.Get("characters.unset")),
        .. Enumerable.Range(1, HouseDistricts.MaxPlot)
            .Select(number => new HouseOption(
                number.ToString(CultureInfo.InvariantCulture),
                Loc.Format("characters.plotFormat", number))),
    ];

    public static IReadOnlyList<HouseOption> Rooms() =>
    [
        new HouseOption(UnsetCount, Loc.Get("characters.unset")),
        .. Enumerable.Range(1, HouseDistricts.MaxRoom)
            .Select(number => new HouseOption(
                number.ToString(CultureInfo.InvariantCulture),
                Loc.Format("characters.roomFormat", number))),
    ];
}
