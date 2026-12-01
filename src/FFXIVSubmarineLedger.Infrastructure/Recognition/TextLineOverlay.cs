namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>
/// Draws line boxes onto a BGRA buffer for the preview. A saturated stroke is used because the log
/// background is not a flat colour, so dimming it would not make the boxes visible.
/// </remarks>
public static class TextLineOverlay
{
    private const byte LineRed = 0x4D;
    private const byte LineGreen = 0xC3;
    private const byte LineBlue = 0xFF;

    public static void Draw(byte[] bgra, int width, int height, IReadOnlyList<TextLine> lines)
    {
        ArgumentNullException.ThrowIfNull(bgra);
        ArgumentNullException.ThrowIfNull(lines);

        if (bgra.Length != width * height * 4)
            throw new ArgumentException($"像素数据长度应为 {width * height * 4}，实际 {bgra.Length}。", nameof(bgra));

        foreach (TextLine line in lines)
        {
            int left = Math.Max(0, line.Left - 2);
            int right = Math.Min(width - 1, line.Right + 2);
            int top = Math.Max(0, line.Top);
            int bottom = Math.Min(height - 1, line.Bottom);

            for (int x = left; x <= right; x++)
            {
                SetPixel(bgra, width, x, top);
                SetPixel(bgra, width, x, bottom);
            }

            for (int y = top; y <= bottom; y++)
            {
                SetPixel(bgra, width, left, y);
                SetPixel(bgra, width, right, y);
            }
        }
    }

    private static void SetPixel(byte[] bgra, int width, int x, int y)
    {
        int offset = ((y * width) + x) * 4;
        bgra[offset] = LineBlue;
        bgra[offset + 1] = LineGreen;
        bgra[offset + 2] = LineRed;
        bgra[offset + 3] = 255;
    }
}
