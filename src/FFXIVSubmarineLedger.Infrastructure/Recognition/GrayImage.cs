namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>8-bit grayscale: recognition only needs luminance structure, so colour stops here.</remarks>
public sealed class GrayImage
{
    public GrayImage(int width, int height, byte[] pixels)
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

    /// <remarks>Row-major, <see cref="Width" /> bytes per row.</remarks>
    public byte[] Pixels { get; }

    public byte this[int x, int y] => Pixels[(y * Width) + x];
}
