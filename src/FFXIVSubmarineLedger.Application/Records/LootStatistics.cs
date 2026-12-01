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
/// <param name="AveragePerMonth">Per month = total / calendar months spanned; null until the span
/// reaches one full natural month (a few days of data would make the figure meaningless).</param>
/// <param name="AveragePerYear">Per year = total / calendar years spanned; null until the span
/// reaches one full natural year.</param>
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
    double? AveragePerMonth,
    double? AveragePerYear,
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
    public static LootStatisticsSnapshot Compute(IReadOnlyList<LootRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        if (records.Count == 0)
            return new LootStatisticsSnapshot(0, 0, 0, 0, null, null, 0, null, null, [], [], []);

        long total = records.Sum(x => x.TotalValue);
        DateOnly first = records.Min(x => x.Date);
        DateOnly last = records.Max(x => x.Date);

        int operatingDays = last.DayNumber - first.DayNumber + 1;
        int months = ((last.Year * 12) + last.Month) - ((first.Year * 12) + first.Month) + 1;
        int years = last.Year - first.Year + 1;

        // A natural month means the same day next month: monthly and yearly averages only mean
        // something once the span has actually covered one. AddMonths clamps month-end dates
        // (Jan 31 + 1 month = Feb 28), which is the intended "one month later" reading.
        bool hasFullMonth = last >= first.AddMonths(1);
        bool hasFullYear = last >= first.AddYears(1);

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
            hasFullMonth ? (double)total / months : null,
            hasFullYear ? (double)total / years : null,
            items,
            byCharacter,
            bySubmarine);
    }
}
