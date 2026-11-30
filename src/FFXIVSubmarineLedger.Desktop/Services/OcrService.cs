using FFXIVSubmarineLedger.Infrastructure.Recognition;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Chains line detection, preprocessing and OCR for the UI.
///
/// The Tesseract engine is neither thread-safe nor cheap: one instance per process, serialized
/// access; recognition itself runs on the thread pool while the UI thread waits.
/// </summary>
internal sealed class OcrService : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private TesseractLineReader? _reader;

    /// <summary>Read lines in order; a failed line yields an empty string instead of aborting the batch.</summary>
    public async Task<IReadOnlyList<string>> ReadLinesAsync(GrayImage image, IReadOnlyList<TextLine> lines)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(lines);

        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _reader ??= new TesseractLineReader(TessdataLocator.Resolve());

            return await Task.Run<IReadOnlyList<string>>(() =>
            {
                var texts = new List<string>(lines.Count);
                foreach (TextLine line in lines)
                {
                    TextLineImage processed = LinePreprocessor.Process(image, line);

                    try
                    {
                        texts.Add(_reader.Read(processed).ReplaceLineEndings(" "));
                    }
                    catch (Exception exception) when (exception is not OutOfMemoryException)
                    {
                        // One failed line must not void the whole image; it shows as an empty row.
                        texts.Add(string.Empty);
                    }
                }

                return texts;
            }).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _reader?.Dispose();
        _gate.Dispose();
    }
}
