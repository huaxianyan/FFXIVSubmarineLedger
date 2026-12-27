namespace FFXIVSubmarineLedger.Domain.Characters;

/// <summary>Housing districts a character's house can sit in. Empty string means not filled in.</summary>
public static class HouseDistricts
{
    public const string Mist = "mist";
    public const string LavenderBeds = "lavender";
    public const string Goblet = "goblet";
    public const string Shirogane = "shirogane";
    public const string Empyreum = "empyreum";

    public static readonly IReadOnlyList<string> All = [Mist, LavenderBeds, Goblet, Shirogane, Empyreum];

    /// <summary>Wards run 1 to 30 in every district.</summary>
    public const int MaxWard = 30;

    /// <summary>Plots run 1 to 60 in every district.</summary>
    public const int MaxPlot = 60;

    /// <summary>Apartment rooms run 1 to 90 per ward.</summary>
    public const int MaxRoom = 90;
}
