namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>Black on white, ready for the OCR engine.</remarks>
public sealed class TextLineImage
{
    public TextLineImage(int width, int height, byte[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(pixels);

        if (pixels.Length != width * height)
            throw new ArgumentException($"像素数据长度应为 {width * height}，实际 {pixels.Length}。", nameof(pixels));

        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    /// <remarks>Row-major, one byte per pixel: 0 is text, 255 is background.</remarks>
    public byte[] Pixels { get; }
}
