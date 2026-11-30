using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using FFXIVSubmarineLedger.Application.Records;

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

    private static readonly IBrush LineBrush = new SolidColorBrush(Color.Parse("#5B8DEF"));
    private static readonly IBrush FillBrush = new SolidColorBrush(Color.Parse("#265B8DEF"));
    private static readonly IBrush GridBrush = new SolidColorBrush(Color.Parse("#22808080"));
    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#8C808080"));
    private static readonly IBrush HoverGuideBrush = new SolidColorBrush(Color.Parse("#66808080"));
    private static readonly IBrush HoverBoxBrush = new SolidColorBrush(Color.Parse("#E62B2B2B"));

    public static readonly StyledProperty<TrendSeries?> SeriesProperty =
        AvaloniaProperty.Register<TrendChart, TrendSeries?>(nameof(Series));

    static TrendChart()
    {
        AffectsRender<TrendChart>(SeriesProperty);
    }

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

        // Three horizontal reference lines; the top one marks the maximum.
        for (int i = 0; i < 3; i++)
        {
            double y = PaddingTop + (plotHeight * i / 2.0);
            context.DrawLine(new Pen(GridBrush, 1), new Point(PaddingLeft, y), new Point(width - PaddingRight, y));
        }

        long max = Math.Max(1, series.MaxValue);
        int count = series.Points.Count;

        Point Position(int index)
        {
            double x = count == 1
                ? PaddingLeft + (plotWidth / 2)
                : PaddingLeft + (plotWidth * index / (count - 1.0));

            double value = series.Points[index].TotalValue;
            double y = PaddingTop + plotHeight - (plotHeight * value / max);
            return new Point(x, y);
        }

        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(Position(0).X, PaddingTop + plotHeight), isFilled: true);
            for (int i = 0; i < count; i++)
                ctx.LineTo(Position(i));

            ctx.LineTo(new Point(Position(count - 1).X, PaddingTop + plotHeight));
            ctx.EndFigure(isClosed: true);
        }

        context.DrawGeometry(FillBrush, null, geometry);

        var line = new StreamGeometry();
        using (StreamGeometryContext ctx = line.Open())
        {
            ctx.BeginFigure(Position(0), isFilled: false);
            for (int i = 1; i < count; i++)
                ctx.LineTo(Position(i));
            ctx.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, new Pen(LineBrush, 2), line);

        // A single point draws no line; duplicate it.
        if (count == 1)
            context.DrawEllipse(LineBrush, null, Position(0), 3, 3);

        DrawCaption(context, FormatValue(max), new Point(PaddingLeft, 0));
        DrawCaption(context, FormatPeriod(series.Points[0].Period, series.Granularity), new Point(PaddingLeft, height - PaddingBottom + 4));
        DrawCaption(
            context,
            FormatPeriod(series.Points[count - 1].Period, series.Granularity),
            new Point(width - PaddingRight, height - PaddingBottom + 4),
            alignRight: true);

        if (_hoverIndex >= 0 && _hoverIndex < count)
            DrawHover(context, series, Position(_hoverIndex), _hoverIndex, width, plotHeight);
    }

    /// <summary>
    /// On hover draw a vertical guide, a dot on the point, and a small box with date and exact value.
    /// The box sits above the point, flips below when clipped, and stays inside the plot area horizontally.
    /// </summary>
    private void DrawHover(
        DrawingContext context,
        TrendSeries series,
        Point point,
        int index,
        double width,
        double plotHeight)
    {
        var guide = new Pen(HoverGuideBrush, 1, new DashStyle([3, 3], 0));
        context.DrawLine(guide, new Point(point.X, PaddingTop), new Point(point.X, PaddingTop + plotHeight));
        context.DrawEllipse(LineBrush, new Pen(Brushes.White, 1.5), point, 4, 4);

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
            Brushes.White);

        double boxWidth = formatted.Width + 16;
        double boxHeight = formatted.Height + 8;
        double left = Math.Clamp(point.X - (boxWidth / 2), 2, Math.Max(2, width - boxWidth - 2));
        double top = point.Y - boxHeight - 8;
        if (top < 2)
            top = point.Y + 10;

        var box = new Rect(left, top, boxWidth, boxHeight);
        context.DrawRectangle(HoverBoxBrush, null, new RoundedRect(box, 4));
        context.DrawText(formatted, new Point(left + 8, top + 4));
    }

    private static void DrawCaption(DrawingContext context, string text, Point origin, bool alignRight = false)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            Typeface.Default,
            11,
            TextBrush);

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
