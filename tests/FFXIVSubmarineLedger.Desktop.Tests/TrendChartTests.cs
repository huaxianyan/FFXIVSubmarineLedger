using Avalonia;
using Avalonia.Headless.XUnit;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Desktop.Controls;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// 趋势图的指针换算。图是自绘的，没有内建 tooltip：
/// 鼠标落在哪个点上要能算出下标，不然用户只能看到坐标轴上的最大值。
/// </summary>
public sealed class TrendChartTests
{
    [AvaloniaFact]
    public void PointerMapsToTheNearestPoint()
    {
        TrendChart chart = new()
        {
            Series = new TrendSeries(TrendGranularity.Day, [
                new TrendPoint(new DateOnly(2026, 11, 1), 1),
                new TrendPoint(new DateOnly(2026, 11, 2), 2),
                new TrendPoint(new DateOnly(2026, 11, 3), 3),
            ]),
        };

        chart.Measure(new Size(220, 170));
        chart.Arrange(new Rect(0, 0, 220, 170));

        Assert.Equal(0, chart.IndexAt(10));
        Assert.Equal(1, chart.IndexAt(110));
        Assert.Equal(2, chart.IndexAt(210));
        Assert.Equal(0, chart.IndexAt(-50));
        Assert.Equal(2, chart.IndexAt(900));
    }

    [AvaloniaFact]
    public void SinglePointIsAlwaysTheAnswer()
    {
        TrendChart chart = new()
        {
            Series = new TrendSeries(TrendGranularity.Month, [new TrendPoint(new DateOnly(2026, 11, 1), 1)]),
        };

        chart.Measure(new Size(220, 170));
        chart.Arrange(new Rect(0, 0, 220, 170));

        Assert.Equal(0, chart.IndexAt(10));
        Assert.Equal(0, chart.IndexAt(200));
    }

    [AvaloniaFact]
    public void EmptySeriesHasNothingToPointAt()
    {
        TrendChart chart = new() { Series = new TrendSeries(TrendGranularity.Day, []) };

        chart.Measure(new Size(220, 170));
        chart.Arrange(new Rect(0, 0, 220, 170));

        Assert.Equal(-1, chart.IndexAt(110));
    }
}
