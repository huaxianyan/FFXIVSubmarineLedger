using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Records;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// 日期范围筛选。记录页和统计页共用这一份条件，选完区间两边的数字都要跟着变。
/// </summary>
public sealed class RecordFilterTests
{
    [Fact]
    public void NoRangeKeepsEverything()
    {
        RecordFilter filter = new();

        Assert.Equal(3, filter.Apply(Records()).Count);
        Assert.Equal("全部日期", filter.RangeLabel);
    }

    [Fact]
    public void RangeKeepsOnlyTheDaysInside()
    {
        RecordFilter filter = new()
        {
            RangeStart = new DateTime(2026, 11, 10),
            RangeEnd = new DateTime(2026, 11, 20),
        };

        IReadOnlyList<LootRecord> kept = filter.Apply(Records());

        Assert.Equal([new DateOnly(2026, 11, 15)], kept.Select(x => x.Date));
        Assert.Equal("2026-11-10 ~ 2026-11-20", filter.RangeLabel);
    }

    [Fact]
    public void OnlyOneEndMeansThatSideIsOpen()
    {
        RecordFilter fromOnly = new() { RangeStart = new DateTime(2026, 11, 15) };
        Assert.Equal([new DateOnly(2026, 11, 15), new DateOnly(2026, 11, 25)],
            fromOnly.Apply(Records()).Select(x => x.Date));

        RecordFilter toOnly = new() { RangeEnd = new DateTime(2026, 11, 15) };
        Assert.Equal([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 15)],
            toOnly.Apply(Records()).Select(x => x.Date));
    }

    [Fact]
    public void ReversedRangeIsReadAsTheSameInterval()
    {
        RecordFilter filter = new()
        {
            RangeStart = new DateTime(2026, 11, 20),
            RangeEnd = new DateTime(2026, 11, 10),
        };

        Assert.Equal([new DateOnly(2026, 11, 15)], filter.Apply(Records()).Select(x => x.Date));
    }

    [Fact]
    public void ClearingTheRangeBringsEverythingBack()
    {
        RecordFilter filter = new()
        {
            RangeStart = new DateTime(2026, 11, 15),
            RangeEnd = new DateTime(2026, 11, 15),
        };

        Assert.Single(filter.Apply(Records()));

        filter.ClearRangeCommand.Execute(null);

        Assert.Equal(3, filter.Apply(Records()).Count);
        Assert.Null(filter.RangeStart);
        Assert.Null(filter.RangeEnd);
    }

    /// <summary>
    /// 日历控件给的是 DateTime，属性如果写成 DateTimeOffset? 绑定会当场报
    /// InvalidCastException，界面上就是两行红字。这条测试盯住类型别跑偏。
    /// </summary>
    [AvaloniaFact]
    public void CalendarPickerWritesStraightIntoTheFilter()
    {
        RecordFilter filter = new();
        CalendarDatePicker picker = new() { DataContext = filter };
        picker.Bind(CalendarDatePicker.SelectedDateProperty, new Binding(nameof(RecordFilter.RangeStart)));

        picker.SelectedDate = new DateTime(2026, 11, 1);

        Assert.Equal(new DateTime(2026, 11, 1), filter.RangeStart);
        Assert.Equal("2026-11-01 ~ …", filter.RangeLabel);
    }

    private static List<LootRecord> Records() =>
    [
        new() { Date = new DateOnly(2026, 11, 1) },
        new() { Date = new DateOnly(2026, 11, 15) },
        new() { Date = new DateOnly(2026, 11, 25) },
    ];
}
