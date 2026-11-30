using FFXIVSubmarineLedger.Infrastructure.Recognition;

namespace FFXIVSubmarineLedger.Domain.Tests.Recognition;

public sealed class TextLineLocatorTests
{
    private const byte Background = 20;
    private const byte Ink = 255;

    [Fact]
    public void Locate_FindsEachTextBandInOrder()
    {
        GrayImage image = Canvas(width: 400, height: 220, ["9,25", "39,25", "69,24", "99,25", "129,25"]);

        IReadOnlyList<TextLine> lines = TextLineLocator.Locate(image);

        Assert.Equal(5, lines.Count);
        Assert.Equal([9, 39, 69, 99, 129], lines.Select(x => x.Top));
        Assert.Equal([0, 1, 2, 3, 4], lines.Select(x => x.Index));
    }

    [Fact]
    public void Locate_ReportsTheInkExtentOfEachLine()
    {
        GrayImage image = Canvas(width: 400, height: 80, ["10,20"], left: 13, inkWidth: 200);

        TextLine line = Assert.Single(TextLineLocator.Locate(image));

        Assert.Equal(13, line.Left);
        Assert.Equal(212, line.Right);
        Assert.Equal(20, line.Height);
    }

    [Fact]
    public void Locate_IgnoresBandsFarShorterThanALine()
    {
        // Real samples mix 2-4 px of bright edge into the log area's top/bottom; not a line.
        GrayImage image = Canvas(width: 400, height: 220, ["0,4", "9,25", "39,25", "69,25", "210,3"]);

        IReadOnlyList<TextLine> lines = TextLineLocator.Locate(image);

        Assert.Equal(3, lines.Count);
        Assert.Equal([9, 39, 69], lines.Select(x => x.Top));
    }

    [Fact]
    public void Locate_ReturnsNothingWhenTheImageHasNoText()
    {
        GrayImage image = Canvas(width: 200, height: 100, []);

        Assert.Empty(TextLineLocator.Locate(image));
    }

    [Fact]
    public void Locate_SplitsBandsGluedTogetherByABrightBackground()
    {
        // Real screenshot from 2026-11-22: the log's lower half sits on a bright floor, and a solid bright
        // background glued three lines into one 89 px band; the height cap dropped the whole block and the
        // last loot line vanished. After splitting, all three must return.
        GrayImage image = BrightBackgroundCanvas();

        IReadOnlyList<TextLine> lines = TextLineLocator.Locate(image);

        Assert.Equal(5, lines.Count);
        Assert.Equal(5, lines[0].Top);
        Assert.Equal(165, lines[^1].Top);

        // The three lines inside the bright background: split boundaries may overshoot by a line or two
// (stroke-outline margins), but must not drift further.
        foreach ((int expected, int index) in new[] { (50, 1), (90, 2), (130, 3) })
            Assert.InRange(lines[index].Top, expected - 2, expected + 2);

        Assert.All(lines, line => Assert.InRange(line.Height, 11, 15));
    }

    /// <summary>
    /// Normal dark rows above and below; the middle is a solid bright background (no outlines, yet
    /// above the brightness threshold) holding three rows of "text".
    /// The "text" is drawn as diagonal stripes: each row has enough bright pixels (the brightness
    /// projection connects into a band) and every bright pixel has dark pixels within two rows above
    /// or below (the outline projection recognizes this). Log text is white with a black outline —
    /// exactly this shape; a solid bright background fails both tests.
    /// </summary>
    private static GrayImage BrightBackgroundCanvas()
    {
        const int width = 400;
        const int height = 200;
        var pixels = new byte[width * height];
        Array.Fill(pixels, Background);

        for (int y = 40; y < 150; y++)
        {
            for (int x = 0; x < width; x++)
                pixels[(y * width) + x] = 210;
        }

        foreach (int top in new[] { 5, 50, 90, 130, 165 })
        {
            for (int y = top; y < top + 11; y++)
            {
                for (int x = 13; x < 313; x++)
                    pixels[(y * width) + x] = (x + y) % 5 < 3 ? Ink : Background;
            }
        }

        return new GrayImage(width, height, pixels);
    }

    /// <summary>
    /// Build a dark-background white-text image. Each <paramref name="bands"/> entry is "top,height";
    /// text blocks start at <paramref name="left"/>, width <paramref name="inkWidth"/> — wide enough to
    /// beat the per-row pixel threshold.
    /// </summary>
    private static GrayImage Canvas(
        int width,
        int height,
        string[] bands,
        int left = 13,
        int inkWidth = 300)
    {
        var pixels = new byte[width * height];
        Array.Fill(pixels, Background);

        foreach (string band in bands)
        {
            string[] parts = band.Split(',');
            int top = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
            int tall = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);

            for (int y = top; y < top + tall && y < height; y++)
            {
                for (int x = left; x < left + inkWidth && x < width; x++)
                    pixels[(y * width) + x] = Ink;
            }
        }

        return new GrayImage(width, height, pixels);
    }
}
