using System.Globalization;
using Avalonia;
using Avalonia.Media.Imaging;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using FFXIVSubmarineLedger.Infrastructure.Recognition;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Dev command: dump per-line OCR results to a file, no window, for measuring accuracy.
///
/// Usage: FFXIVSubmarineLedger.exe --dump-ocr &lt;image&gt; &lt;output.txt&gt; &lt;tessdata dir&gt;.
/// </summary>
internal static class DumpOcrCommand
{
    public static bool TryParse(string[] args, out string imagePath, out string outputPath, out string tessdataPath)
    {
        imagePath = string.Empty;
        outputPath = string.Empty;
        tessdataPath = string.Empty;

        if (args.Length < 3 || args[0] is not "--dump-ocr")
            return false;

        imagePath = args[1];
        outputPath = args[2];

        // Without an argument, use the model next to the executable — same path as the UI.
        tessdataPath = args.Length >= 4 ? args[3] : string.Empty;
        return true;
    }

    public static void Run(string imagePath, string outputPath, string tessdataPath)
    {
        AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();

        using var bitmap = new Bitmap(imagePath);
        ScreenshotAnalyzer.AnalyzedScreenshot analyzed = ScreenshotAnalyzer.Analyze(bitmap);

        var text = new System.Text.StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"行数 {analyzed.Lines.Count}");

        var recognized = new List<string>(analyzed.Lines.Count);
        using var reader = new TesseractLineReader(TessdataLocator.Resolve(tessdataPath));
        foreach (TextLine line in analyzed.Lines)
        {
            TextLineImage processed = LinePreprocessor.Process(analyzed.Gray, line);
            string lineText = reader.Read(processed).ReplaceLineEndings(" ");
            recognized.Add(lineText);

            text.AppendLine(
                CultureInfo.InvariantCulture,
                $"#{line.Index + 1:00} | {lineText}");
        }

        // Also list recognized loot lines, verifying the whole chain with one command.
        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(recognized, ItemCatalog.Load());
        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"入手 {loot.Count} 条");

        foreach (RecognizedLoot entry in loot)
        {
            string name = entry.IsHighQuality ? $"{entry.ItemName}(HQ)" : entry.ItemName;
            string submarine = entry.SubmarineName is { Length: > 0 } sub ? $"[{sub}] " : "[未标明艇] ";
            string suffix = entry.IsKnown ? string.Empty : "  [未命中词表]";
            if (entry.IsAmbiguous)
                suffix += $"  [候选 {entry.Candidates.Count}: {string.Join(" / ", entry.Candidates.Select(x => x.CanonicalName))}]";

            text.AppendLine(
                CultureInfo.InvariantCulture,
                $"#{entry.LineNumber:00} {submarine}{name} ×{entry.Quantity} @{entry.UnitPrice} = {entry.Subtotal}{suffix}");
        }

        text.AppendLine(CultureInfo.InvariantCulture, $"合计 {loot.Sum(x => x.Subtotal)}");

        File.WriteAllText(outputPath, text.ToString());
    }
}
