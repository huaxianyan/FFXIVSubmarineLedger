using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Application.Records;

/// <summary>Per-item share row.</summary>
/// <param name="ItemId">Catalog id; 0 for unknown items.</param>
/// <param name="ItemName">Name as stored (log language), re-mapped to the UI language on display.</param>
/// <param name="Quantity">Total quantity, HQ and NQ combined.</param>
/// <param name="TotalValue">Total value.</param>
/// <param name="SharePercent">Percent of total value, 0-100.</param>
public sealed record LootStatisticsItem(uint ItemId, string ItemName, int Quantity, long TotalValue, double SharePercent);

/// <summary>Per-character share.</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="RecordCount">Voyage count for the character.</param>
/// <param name="TotalValue">Total value for the character.</param>
/// <param name="SharePercent">Percent of total value, 0-100.</param>
public sealed record LootStatisticsCharacter(Guid CharacterId, int RecordCount, long TotalValue, double SharePercent);

/// <summary>Per-submarine share.</summary>
/// <param name="SubmarineId">Submarine id; null for loot whose attribution never arrived.</param>
/// <param name="RecordCount">Voyage count for the submarine.</param>
/// <param name="TotalValue">Total value for the submarine.</param>
/// <param name="SharePercent">Percent of total value, 0-100.</param>
public sealed record LootStatisticsSubmarine(Guid? SubmarineId, int RecordCount, long TotalValue, double SharePercent);

/// <summary>Everything the statistics page shows.</summary>
/// <param name="TotalValue">All-time total value.</param>
/// <param name="RecordCount">Voyage count, i.e. record rows.</param>
/// <param name="ItemCount">Distinct item kinds.</param>
/// <param name="OperatingDays">Days spanned by first..last record, inclusive.</param>
/// <param name="FirstDate">Earliest record date.</param>
/// <param name="LastDate">Latest record date.</param>
/// <param name="AveragePerDay">Per day = total / operating days.</param>
/// <param name="AveragePerMonthExpected">Extrapolated from the current pace: total divided by the
/// fraction of each month the range covers. Null until the span reaches one full natural month.</param>
/// <param name="AveragePerYearExpected">Same extrapolation over years.</param>
/// <param name="AveragePerMonthActual">Only complete natural months count, and only their own
/// records: what the user actually earned per full month. Null until one month is complete.</param>
/// <param name="AveragePerYearActual">Same restriction to complete natural years.</param>
/// <param name="ItemsByValue">Item shares, value descending.</param>
/// <param name="ByCharacter">Character shares, value descending.</param>
/// <param name="BySubmarine">Submarine shares, value descending.</param>
public sealed record LootStatisticsSnapshot(
    long TotalValue,
    int RecordCount,
    int ItemCount,
    int OperatingDays,
    DateOnly? FirstDate,
    DateOnly? LastDate,
    double AveragePerDay,
    double? AveragePerMonthExpected,
    double? AveragePerYearExpected,
    double? AveragePerMonthActual,
    double? AveragePerYearActual,
    IReadOnlyList<LootStatisticsItem> ItemsByValue,
    IReadOnlyList<LootStatisticsCharacter> ByCharacter,
    IReadOnlyList<LootStatisticsSubmarine> BySubmarine);

/// <remarks>
/// Only stored records count, never an unconfirmed screenshot. The daily average divides by the
/// calendar span, empty days included: a voyage is a once-a-day job, so a gap means no sail or a
/// missed entry, and skipping it would inflate the average.
/// </remarks>
public static class LootStatistics
{
    /// <summary>Accuracy of a one-year extrapolation drops fast below this; see <see cref="Compute" />.</summary>
    private const int MinDaysForYearEstimate = 45;

    public static LootStatisticsSnapshot Compute(IReadOnlyList<LootRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        if (records.Count == 0)
            return new LootStatisticsSnapshot(0, 0, 0, 0, null, null, 0, null, null, null, null, [], [], []);

        long total = records.Sum(x => x.TotalValue);
        DateOnly first = records.Min(x => x.Date);
        DateOnly last = records.Max(x => x.Date);

        int operatingDays = last.DayNumber - first.DayNumber + 1;

        // Counting each touched month as one charged four days of October as a whole month and
        // deflated the average. A partial month now contributes only the fraction of it covered.
        double months = FractionalMonths(first, last);
        double years = FractionalYears(first, last);

        // A natural month means the same day next month: the monthly estimate needs the span to
        // cover one. AddMonths clamps month-end dates (Jan 31 + 1 month = Feb 28), which is the
        // intended "one month later" reading.
        bool hasFullMonth = last >= first.AddMonths(1);

        // The yearly estimate is extrapolation, not history: 45 days is enough of a pace to
        // extrapolate from, and waiting a full year would leave the card empty for most users.
        bool hasYearEstimate = operatingDays >= MinDaysForYearEstimate;

        (int Count, long Value) actualMonths = CompleteMonths(records, first, last);
        (int Count, long Value) actualYears = CompleteYears(records, first, last);

        // Aggregate by ItemId: the same item is spelled differently per language, so the name is not a key.
        var items = records
            .SelectMany(x => x.Items)
            .GroupBy(x => x.ItemId != 0 ? $"i:{x.ItemId}" : $"u:{x.ItemName}", StringComparer.Ordinal)
            .Select(group => new LootStatisticsItem(
                group.First().ItemId,
                group.First().ItemName,
                group.Sum(x => x.Quantity),
                group.Sum(x => x.Subtotal),
                total == 0 ? 0 : group.Sum(x => x.Subtotal) * 100.0 / total))
            .OrderByDescending(x => x.TotalValue)
            .ThenBy(x => x.ItemName, StringComparer.Ordinal)
            .ToList();

        var byCharacter = records
            .GroupBy(x => x.CharacterId)
            .Select(group => new LootStatisticsCharacter(
                group.Key,
                group.Count(),
                group.Sum(x => x.TotalValue),
                total == 0 ? 0 : group.Sum(x => x.TotalValue) * 100.0 / total))
            .OrderByDescending(x => x.TotalValue)
            .ToList();

        var bySubmarine = records
            .GroupBy(x => x.SubmarineId)
            .Select(group => new LootStatisticsSubmarine(
                group.Key,
                group.Count(),
                group.Sum(x => x.TotalValue),
                total == 0 ? 0 : group.Sum(x => x.TotalValue) * 100.0 / total))
            .OrderByDescending(x => x.TotalValue)
            .ToList();

        return new LootStatisticsSnapshot(
            total,
            records.Count,
            items.Count,
            operatingDays,
            first,
            last,
            (double)total / operatingDays,
            hasFullMonth ? total / months : null,
            hasYearEstimate ? total / years : null,
            actualMonths.Count == 0 ? null : (double)actualMonths.Value / actualMonths.Count,
            actualYears.Count == 0 ? null : (double)actualYears.Value / actualYears.Count,
            items,
            byCharacter,
            bySubmarine);
    }

    /// <summary>Months fully inside the range, and what was earned inside them.</summary>
    private static (int Count, long Value) CompleteMonths(
        IReadOnlyList<LootRecord> records,
        DateOnly first,
        DateOnly last)
    {
        Dictionary<(int Year, int Month), long> byMonth = records
            .GroupBy(x => (x.Date.Year, x.Date.Month))
            .ToDictionary(group => group.Key, group => group.Sum(x => x.TotalValue));

        int count = 0;
        long value = 0;

        for (var cursor = new DateOnly(first.Year, first.Month, 1); cursor <= last; cursor = cursor.AddMonths(1))
        {
            var monthEnd = new DateOnly(cursor.Year, cursor.Month, DateTime.DaysInMonth(cursor.Year, cursor.Month));

            if (cursor >= first && monthEnd <= last)
            {
                count++;
                value += byMonth.GetValueOrDefault((cursor.Year, cursor.Month));
            }
        }

        return (count, value);
    }

    /// <summary>Years fully inside the range, and what was earned inside them.</summary>
    private static (int Count, long Value) CompleteYears(
        IReadOnlyList<LootRecord> records,
        DateOnly first,
        DateOnly last)
    {
        Dictionary<int, long> byYear = records
            .GroupBy(x => x.Date.Year)
            .ToDictionary(group => group.Key, group => group.Sum(x => x.TotalValue));

        int count = 0;
        long value = 0;

        for (int year = first.Year; year <= last.Year; year++)
        {
            var yearStart = new DateOnly(year, 1, 1);
            var yearEnd = new DateOnly(year, 12, 31);

            if (yearStart >= first && yearEnd <= last)
            {
                count++;
                value += byYear.GetValueOrDefault(year);
            }
        }

        return (count, value);
    }

    /// <summary>
    /// Months covered between two dates, counting a whole month as 1 and a partial month as the
    /// fraction of it the range actually covers.
    /// </summary>
    private static double FractionalMonths(DateOnly first, DateOnly last)
    {
        double total = 0;
        var cursor = new DateOnly(first.Year, first.Month, 1);

        while (cursor <= last)
        {
            int daysInMonth = DateTime.DaysInMonth(cursor.Year, cursor.Month);
            var monthEnd = new DateOnly(cursor.Year, cursor.Month, daysInMonth);

            DateOnly from = first > cursor ? first : cursor;
            DateOnly to = last < monthEnd ? last : monthEnd;

            total += (double)(to.DayNumber - from.DayNumber + 1) / daysInMonth;
            cursor = monthEnd.AddDays(1);
        }

        return total;
    }

    /// <summary>Years covered, with partial years weighted by the days they actually cover.</summary>
    private static double FractionalYears(DateOnly first, DateOnly last)
    {
        double total = 0;

        for (int year = first.Year; year <= last.Year; year++)
        {
            var yearStart = new DateOnly(year, 1, 1);
            var yearEnd = new DateOnly(year, 12, 31);

            DateOnly from = first > yearStart ? first : yearStart;
            DateOnly to = last < yearEnd ? last : yearEnd;

            int daysInYear = yearEnd.DayNumber - yearStart.DayNumber + 1;
            total += (double)(to.DayNumber - from.DayNumber + 1) / daysInYear;
        }

        return total;
    }
}
