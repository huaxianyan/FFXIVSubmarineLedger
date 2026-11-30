using FFXIVSubmarineLedger.Infrastructure.Recognition;

namespace FFXIVSubmarineLedger.Domain.Tests.Recognition;

public sealed class LinePreprocessorTests
{
    private const byte Background = 20;
    private const byte Ink = 255;

    [Fact]
    public void Process_ScalesTheLineUpForOcr()
    {
        GrayImage image = InkOnDark(width: 40, height: 20);
        var line = new TextLine(0, Top: 5, Height: 10, Left: 10, Right: 29);

        TextLineImage processed = LinePreprocessor.Process(image, line, scale: 3);

        // 2 px margins on each side of the band: (29 - 10 + 1 + 4) x 3.
        Assert.Equal(72, processed.Width);
        Assert.Equal((10 + 4) * 3, processed.Height);
    }

    [Fact]
    public void Process_LeavesBlackGlyphsOnWhiteBackground()
    {
        GrayImage image = InkOnDark(width: 40, height: 20);
        var line = new TextLine(0, Top: 5, Height: 10, Left: 10, Right: 29);

        TextLineImage processed = LinePreprocessor.Process(image, line, scale: 1);

        // The first row is the band margin: background color (white after inversion).
        Assert.Equal(255, processed.Pixels[0]);

        // Text pixels inside the band invert to black.
        int inkOffset = (6 * processed.Width) + 12;
        Assert.Equal(0, processed.Pixels[inkOffset]);
    }

    private static GrayImage InkOnDark(int width, int height)
    {
        var pixels = new byte[width * height];
        Array.Fill(pixels, Background);

        for (int y = 5; y < 15; y++)
        {
            for (int x = 10; x < 30; x++)
                pixels[(y * width) + x] = Ink;
        }

        return new GrayImage(width, height, pixels);
    }
}
