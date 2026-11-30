using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using FFXIVSubmarineLedger.Infrastructure.Recognition;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Bridges Avalonia bitmaps and the recognition algorithms: read pixels, grayscale, detect text
/// lines, build the overlay preview.
///
/// Creates a WriteableBitmap, so it must run on the UI thread. Log screenshots are usually under
/// 1000px square and the whole flow is millisecond-scale; running it synchronously never stalls the UI.
/// </summary>
internal static class ScreenshotAnalyzer
{
    /// <summary>Detection result with the overlay preview.</summary>
    /// <param name="Lines">Detected text lines, top to bottom.</param>
    /// <param name="Overlay">Preview with line boxes drawn.</param>
    /// <param name="Gray">Grayscale image for the OCR pass.</param>
    /// <param name="Width">Source pixel width.</param>
    /// <param name="Height">Source pixel height.</param>
    public sealed record AnalyzedScreenshot(
        IReadOnlyList<TextLine> Lines,
        Bitmap Overlay,
        GrayImage Gray,
        int Width,
        int Height);

    public static AnalyzedScreenshot Analyze(Bitmap source, TextLineOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        PixelSize size = source.PixelSize;
        int width = size.Width;
        int height = size.Height;
        byte[] bgra = ReadBgra(source, width, height);

        GrayImage gray = ToGrayImage(bgra, width, height);
        IReadOnlyList<TextLine> lines = TextLineLocator.Locate(gray, options);

        byte[] overlayPixels = (byte[])bgra.Clone();
        TextLineOverlay.Draw(overlayPixels, width, height, lines);

        return new AnalyzedScreenshot(lines, CreateBitmap(overlayPixels, width, height), gray, width, height);
    }

    private static byte[] ReadBgra(Bitmap source, int width, int height)
    {
        var buffer = new byte[width * height * 4];

        // CopyPixels only accepts ILockedFramebuffer; borrow a temp bitmap as the buffer.
        using WriteableBitmap staging = new(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Unpremul);

        using (ILockedFramebuffer framebuffer = staging.Lock())
        {
            source.CopyPixels(framebuffer);

            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(
                    IntPtr.Add(framebuffer.Address, y * framebuffer.RowBytes),
                    buffer,
                    y * width * 4,
                    width * 4);
            }
        }

        return buffer;
    }

    private static GrayImage ToGrayImage(byte[] bgra, int width, int height)
    {
        var gray = new byte[width * height];

        for (int i = 0; i < gray.Length; i++)
        {
            int index = i * 4;
            double blue = bgra[index];
            double green = bgra[index + 1];
            double red = bgra[index + 2];
            double alpha = bgra[index + 3] / 255.0;

            // BT.601 luma weights; composite transparent images onto black first so no meaningless backdrop is read.
            double luminance = ((red * 299) + (green * 587) + (blue * 114)) / 1000.0;
            gray[i] = (byte)Math.Clamp(luminance * alpha, 0, 255);
        }

        return new GrayImage(width, height, gray);
    }

    private static WriteableBitmap CreateBitmap(byte[] bgra, int width, int height)
    {
        WriteableBitmap bitmap = new(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Opaque);

        using (ILockedFramebuffer framebuffer = bitmap.Lock())
        {
            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(
                    bgra,
                    y * width * 4,
                    IntPtr.Add(framebuffer.Address, y * framebuffer.RowBytes),
                    width * 4);
            }
        }

        return bitmap;
    }
}
