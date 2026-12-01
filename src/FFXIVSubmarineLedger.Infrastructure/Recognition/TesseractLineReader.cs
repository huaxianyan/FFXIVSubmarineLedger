using Tesseract;

namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>Single Japanese log line. Engine and model ship with the program.</remarks>
public sealed class TesseractLineReader : IDisposable
{
    private readonly TesseractEngine _engine;


    public TesseractLineReader(string tessdataDirectory, string language = "jpn")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tessdataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        _engine = new TesseractEngine(tessdataDirectory, language, EngineMode.LstmOnly);
        _engine.DefaultPageSegMode = PageSegMode.SingleLine;
    }

    public string Read(TextLineImage line)
    {
        ArgumentNullException.ThrowIfNull(line);

        byte[] bmp = EncodeBmp(line);
        using Pix pix = Pix.LoadFromMemory(bmp);
        using Page page = _engine.Process(pix, PageSegMode.SingleLine);

        return page.GetText().Trim();
    }

    public void Dispose() => _engine.Dispose();

    /// <summary>
    /// <remarks>BMP because Tesseract takes BMP/PNG bytes and BMP needs no image library.</remarks>
    /// </summary>
    private static byte[] EncodeBmp(TextLineImage image)
    {
        int rowSize = ((image.Width * 3) + 3) / 4 * 4;
        int pixelBytes = rowSize * image.Height;
        int fileSize = 54 + pixelBytes;

        var buffer = new byte[fileSize];
        buffer[0] = (byte)'B';
        buffer[1] = (byte)'M';
        WriteInt32(buffer, 2, fileSize);
        WriteInt32(buffer, 10, 54);
        WriteInt32(buffer, 14, 40);
        WriteInt32(buffer, 18, image.Width);
        WriteInt32(buffer, 22, image.Height);
        WriteInt16(buffer, 26, 1);
        WriteInt16(buffer, 28, 24);
        WriteInt32(buffer, 34, pixelBytes);

        for (int y = 0; y < image.Height; y++)
        {
            // BMP stores rows bottom-up.
            int rowStart = 54 + ((image.Height - 1 - y) * rowSize);
            for (int x = 0; x < image.Width; x++)
            {
                byte value = image.Pixels[(y * image.Width) + x];
                int offset = rowStart + (x * 3);
                buffer[offset] = value;
                buffer[offset + 1] = value;
                buffer[offset + 2] = value;
            }
        }

        return buffer;
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }

    private static void WriteInt16(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
    }
}
