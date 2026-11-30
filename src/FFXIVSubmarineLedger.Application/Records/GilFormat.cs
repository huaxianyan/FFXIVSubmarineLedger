using System.Globalization;
using FFXIVSubmarineLedger.Application.Localization;

namespace FFXIVSubmarineLedger.Application.Records;

/// <summary>
/// Money display. Primary: rounded magnitude with a unit ("173-man Gil"), no decimals;
/// exact value ("1,730,883 Gil") is the secondary line for when a check is needed.
///
/// Units: "man" (10k) from 10k up; "oku" (100M) only from 100M up.
/// </summary>
public static class GilFormat
{
    private const long Unit = 10_000;

    /// <summary>Switch unit at 100M; below that it is 10k units.</summary>
    private const long HundredMillion = 100_000_000;

    /// <summary>Exact form: thousands separators + unit, the secondary line ("995,392 Gil").</summary>
    public static string Full(long value) =>
        string.Create(CultureInfo.InvariantCulture, $"{value:N0} Gil");

    public static string Full(double value) =>
        string.Create(CultureInfo.InvariantCulture, $"{value:N0} Gil");

    /// <summary>
    /// Rounded form for the primary display: 363,215,608 -> "3-oku Gil", 995,392 -> "99-man Gil".
    /// Below 10k, show as-is (it is short anyway). At most one decimal.
    /// </summary>
    public static string Compact(long value)
    {
        long magnitude = Math.Abs(value);

        if (magnitude < Unit)
            return Full(value);

        return magnitude < HundredMillion
            ? string.Create(CultureInfo.InvariantCulture, $"{Trim(magnitude / (double)Unit):0.#} {Loc.Get("money.tenThousand")} Gil")
            : string.Create(CultureInfo.InvariantCulture, $"{Trim(magnitude / (double)HundredMillion):0.#} {Loc.Get("money.hundredMillion")} Gil");
    }

    /// <summary>Rounded value only, no unit; for chart axes and similar spots.</summary>
    public static string CompactNumber(long value)
    {
        long magnitude = Math.Abs(value);

        if (magnitude < Unit)
            return value.ToString("N0", CultureInfo.InvariantCulture);

        return magnitude < HundredMillion
            ? string.Create(CultureInfo.InvariantCulture, $"{Trim(magnitude / (double)Unit):0.#} {Loc.Get("money.tenThousand")}")
            : string.Create(CultureInfo.InvariantCulture, $"{Trim(magnitude / (double)HundredMillion):0.#} {Loc.Get("money.hundredMillion")}");
    }

    /// <summary>Whether rounded and exact differ; identical (below 10k) means no secondary line.</summary>
    public static bool HasDetail(long value) => Math.Abs(value) >= Unit;

    /// <summary>
    // Truncate to one decimal, never round: 99,999,999 would round to "10000-man", which is
    // neither 100M nor a correct magnitude.
    /// </summary>
    private static double Trim(double value) => Math.Truncate(value * 10) / 10;
}
