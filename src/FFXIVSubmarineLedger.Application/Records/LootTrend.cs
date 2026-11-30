using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Application.Records;

/// <summary>Trend chart granularity.</summary>
public enum TrendGranularity
{
    /// <summary>By calendar day.</summary>
    Day,

    /// <summary>By calendar month.</summary>
    Month,
}

/// <summary>One point on the trend chart.</summary>
/// <param name="Period">The day or month this point covers (month granularity uses the 1st).</param>
/// <param name="TotalValue">Value total for that span.</param>
public sealed record TrendPoint(DateOnly Period, long TotalValue);

/// <summary>
/// 趋势序列。中间没有记录的区间会补 0——不补的话折线会把「那天没收益」
/// 画成「从上一笔直接连到下一笔」，看起来像连续产出，与事实不符。
/// </summary>
/// <param name="Granularity">粒度。</param>
/// <param name="Points">从最早到最晚，无缺口的点序列。</param>
public sealed record TrendSeries(TrendGranularity Granularity, IReadOnlyList<TrendPoint> Points)
{
    public long MaxValue => Points.Count == 0 ? 0 : Points.Max(x => x.TotalValue);
}

public static class LootTrend
{
    /// <summary>
    /// 按日或按月汇总。中间没有记录的区间补 0。
    /// </summary>
    /// <param name="records">已经筛过的记录。</param>
    /// <param name="granularity">按日还是按月。</param>
    /// <param name="maxPoints">
    /// Keep only the last N points, 0 for all. Affects the chart display only — totals and
    /// per-character/per-submarine statistics run on the raw records and ignore this.
    /// </param>
    public static TrendSeries Compute(
        IReadOnlyList<LootRecord> records,
        TrendGranularity granularity,
        int maxPoints = 0)
    {
        ArgumentNullException.ThrowIfNull(records);

        if (records.Count == 0)
            return new TrendSeries(granularity, []);

        DateOnly first = records.Min(x => x.Date);
        DateOnly last = records.Max(x => x.Date);

        Dictionary<DateOnly, long> totals = records
            .GroupBy(x => Key(x.Date, granularity))
            .ToDictionary(group => group.Key, group => group.Sum(x => x.TotalValue));

        var points = new List<TrendPoint>();
        foreach (DateOnly period in Periods(first, last, granularity))
        {
            points.Add(new TrendPoint(period, totals.GetValueOrDefault(period)));
        }

        // The window trims the display-only point sequence: the start moves forward, the end stays at the latest entry.
        if (maxPoints > 0 && points.Count > maxPoints)
            points = [.. points.TakeLast(maxPoints)];

        return new TrendSeries(granularity, points);
    }

    private static DateOnly Key(DateOnly date, TrendGranularity granularity) =>
        granularity == TrendGranularity.Day ? date : new DateOnly(date.Year, date.Month, 1);

    private static IEnumerable<DateOnly> Periods(DateOnly first, DateOnly last, TrendGranularity granularity)
    {
        DateOnly current = Key(first, granularity);
        DateOnly end = Key(last, granularity);

        while (current <= end)
        {
            yield return current;
            current = granularity == TrendGranularity.Day
                ? current.AddDays(1)
                : current.AddMonths(1);
        }
    }
}
