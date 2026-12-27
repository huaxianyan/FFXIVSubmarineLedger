using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Desktop.Services;

namespace FFXIVSubmarineLedger.Desktop.Controls;

/// <summary>
/// Value trend line. Hand-drawn instead of a chart library: one line plus a few ticks is all we
/// need, and a library's axes, theming and payload are not worth it.
///
/// Data gaps are zero-filled by <see cref="LootTrend"/>, so the line never draws "no loot that day" as a slope.
/// </summary>
public sealed class TrendChart : Control
{
    private const double PaddingLeft = 10;
    private const double PaddingRight = 10;
    private const double PaddingTop = 14;
    private const double PaddingBottom = 20;

    public static readonly StyledProperty<TrendSeries?> SeriesProperty =
        AvaloniaProperty.Register<TrendChart, TrendSeries?>(nameof(Series));

    static TrendChart()
    {
        AffectsRender<TrendChart>(SeriesProperty);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ThemeManager.ThemeChanged += OnThemeChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnThemeChanged(object? sender, EventArgs e) => InvalidateVisual();

    public TrendSeries? Series
    {
        get => GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    /// <summary>Point under the mouse, -1 for none.</summary>
    private int _hoverIndex = -1;

    /// <summary>
    /// Which point the pointer x lands on. In a narrow chart point spacing drops below a pixel,
    /// but nearest-point still wins: the line hides individual points, yet the pointer readout
    /// should always name a real value.
    /// </summary>
    public int IndexAt(double x)
    {
        if (Series is not { Points.Count: > 0 } series)
            return -1;

        double plotWidth = Bounds.Width - PaddingLeft - PaddingRight;
        if (plotWidth <= 4)
            return -1;

        int count = series.Points.Count;
        if (count == 1)
            return 0;

        double ratio = (x - PaddingLeft) / plotWidth;
        return Math.Clamp((int)Math.Round(ratio * (count - 1)), 0, count - 1);
    }

    /// <summary>Map pointer position to a point; the render probe uses the same path, so what it sees matches real interaction.</summary>
    public void HoverAt(double x)
    {
        int index = x < PaddingLeft - 8 || x > Bounds.Width - PaddingRight + 8 ? -1 : IndexAt(x);

        if (index == _hoverIndex)
            return;

        _hoverIndex = index;
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        HoverAt(e.GetPosition(this).X);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);

        if (_hoverIndex < 0)
            return;

        _hoverIndex = -1;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        TrendSeries? series = Series;
        if (series is null || series.Points.Count == 0)
            return;

        double width = Bounds.Width;
        double height = Bounds.Height;
        double plotWidth = width - PaddingLeft - PaddingRight;
        double plotHeight = height - PaddingTop - PaddingBottom;

        if (plotWidth <= 4 || plotHeight <= 4)
            return;

        IBrush barBrush = ThemeManager.GetBrush("AccentBrush");
        IBrush gridBrush = ThemeManager.GetBrush("HairlineBrush");
        IBrush textBrush = ThemeManager.GetBrush("MutedBrush");

        // Three horizontal reference lines; the top one marks the maximum.
        for (int i = 0; i < 3; i++)
        {
            double y = PaddingTop + (plotHeight * i / 2.0);
            context.DrawLine(new Pen(gridBrush, 1), new Point(PaddingLeft, y), new Point(width - PaddingRight, y));
        }

        long max = Math.Max(1, series.MaxValue);
        int count = series.Points.Count;
        double step = plotWidth / count;
        double barWidth = Math.Min(48, Math.Max(2, step * 0.62));

        Point Top(int index)
        {
            double x = PaddingLeft + (step * index) + (step / 2);
            double value = series.Points[index].TotalValue;
            double y = PaddingTop + plotHeight - (plotHeight * value / max);
            return new Point(x, y);
        }

        for (int i = 0; i < count; i++)
        {
            if (series.Points[i].TotalValue <= 0)
                continue;

            Point top = Top(i);
            double barHeight = Math.Max(1, PaddingTop + plotHeight - top.Y);
            var rect = new Rect(top.X - (barWidth / 2), top.Y, barWidth, barHeight);
            context.DrawRectangle(barBrush, null, new RoundedRect(rect, Math.Min(2, barWidth / 2)));
        }

        DrawCaption(context, textBrush, FormatValue(max), new Point(PaddingLeft, 0));
        DrawCaption(context, textBrush, FormatPeriod(series.Points[0].Period, series.Granularity), new Point(PaddingLeft, height - PaddingBottom + 4));
        DrawCaption(
            context,
            textBrush,
            FormatPeriod(series.Points[count - 1].Period, series.Granularity),
            new Point(width - PaddingRight, height - PaddingBottom + 4),
            alignRight: true);

        if (_hoverIndex >= 0 && _hoverIndex < count)
            DrawHover(context, barBrush, series, Top(_hoverIndex), _hoverIndex, width, plotHeight);
    }

    /// <summary>
    /// On hover draw a vertical guide, a dot on the point, and a small box with date and exact value.
    /// The box sits above the point, flips below when clipped, and stays inside the plot area horizontally.
    /// </summary>
    private static void DrawHover(
        DrawingContext context,
        IBrush barBrush,
        TrendSeries series,
        Point point,
        int index,
        double width,
        double plotHeight)
    {
        IBrush ink = ThemeManager.GetBrush("AccentInkBrush");
        var guide = new Pen(ThemeManager.GetBrush("ChartGuideBrush"), 1, new DashStyle([3, 3], 0));
        context.DrawLine(guide, new Point(point.X, PaddingTop), new Point(point.X, PaddingTop + plotHeight));
        context.DrawEllipse(barBrush, new Pen(ink, 1.5), point, 3.5, 3.5);

        TrendPoint target = series.Points[index];
        string text = string.Create(
            CultureInfo.CurrentCulture,
            $"{FormatPeriod(target.Period, series.Granularity)}  {GilFormat.Full(target.TotalValue)}");

        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            Typeface.Default,
            11,
            ink);

        double boxWidth = formatted.Width + 16;
        double boxHeight = formatted.Height + 8;
        double left = Math.Clamp(point.X - (boxWidth / 2), 2, Math.Max(2, width - boxWidth - 2));
        double top = point.Y - boxHeight - 8;
        if (top < 2)
            top = point.Y + 10;

        var box = new Rect(left, top, boxWidth, boxHeight);
        context.DrawRectangle(ThemeManager.GetBrush("ChartHoverBoxBrush"), null, new RoundedRect(box, 4));
        context.DrawText(formatted, new Point(left + 8, top + 4));
    }

    private static void DrawCaption(DrawingContext context, IBrush brush, string text, Point origin, bool alignRight = false)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            Typeface.Default,
            11,
            brush);

        Point position = alignRight
            ? new Point(origin.X - formatted.Width, origin.Y)
            : origin;

        context.DrawText(formatted, position);
    }

    /// <summary>Axis money: compact for large values ("99.5-man"), plain for small ones.<summary>
    private static string FormatValue(long value) => GilFormat.CompactNumber(value);

    private static string FormatPeriod(DateOnly period, TrendGranularity granularity) =>
        period.ToString(granularity == TrendGranularity.Day ? "MM-dd" : "yyyy-MM", CultureInfo.InvariantCulture);
}
