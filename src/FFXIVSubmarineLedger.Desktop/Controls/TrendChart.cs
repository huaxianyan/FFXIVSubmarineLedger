using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using FFXIVSubmarineLedger.Application.Records;

namespace FFXIVSubmarineLedger.Desktop.Controls;

/// <summary>
/// 收益走势折线。自绘而不引图表库：只需要一条折线加几个刻度，
/// 图表库的坐标轴、主题、包体积成本都不划算。
///
/// 数据里的空档由 <see cref="LootTrend"/> 补 0，所以折线不会把「那天没收益」画成斜线。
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

    /// <summary>鼠标当前指着的点，-1 表示没有。</summary>
    private int _hoverIndex = -1;

    /// <summary>
    /// 横坐标落在哪个点上。图很窄的时候点距不到一个像素，但仍然按最近的点算——
    /// 折线本身已经看不出单个点了，至少指针指哪儿能报哪儿的值。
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

    /// <summary>把指针位置换算成「指到哪个点」，渲染探针也走这条路，看到的和真实操作一致。</summary>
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

        // 三条水平参考线，最高那条对应最大值。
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

        // 只有一个点时折线画不出来，补一个点。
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
    /// 悬停时画一条竖线、点上的圆点，再给一个写着日期和精确金额的小框。
    /// 框贴着点上方，顶到边就翻到下方，左右夹在绘图区里。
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

    /// <summary>坐标轴上的金额：大数用紧凑写法（99.5 万），小数照常。<summary>
    private static string FormatValue(long value) => GilFormat.CompactNumber(value);

    private static string FormatPeriod(DateOnly period, TrendGranularity granularity) =>
        period.ToString(granularity == TrendGranularity.Day ? "MM-dd" : "yyyy-MM", CultureInfo.InvariantCulture);
}
