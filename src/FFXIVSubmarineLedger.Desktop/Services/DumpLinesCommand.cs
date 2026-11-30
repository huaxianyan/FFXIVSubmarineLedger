using System.Globalization;
using Avalonia;
using Avalonia.Media.Imaging;
using FFXIVSubmarineLedger.Infrastructure.Recognition;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Dev command: dump the text lines cut from a screenshot to a file, no window.
///
/// For verifying line detection against real samples — boxes on the preview are judged by eye,
/// geometry by these numbers against measured expectations. Usage:
/// FFXIVSubmarineLedger.exe --dump-lines &lt;image&gt; &lt;output.txt&gt;.
/// </summary>
internal static class DumpLinesCommand
{
    public static bool TryParse(string[] args, out string imagePath, out string outputPath)
    {
        imagePath = string.Empty;
        outputPath = string.Empty;

        if (args.Length < 3 || args[0] is not "--dump-lines")
            return false;

        imagePath = args[1];
        outputPath = args[2];
        return true;
    }

    public static void Run(string imagePath, string outputPath)
    {
        // Decoding a bitmap needs the platform imaging pipeline: init the platform, skip the window.
        AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();

        using var bitmap = new Bitmap(imagePath);
        ScreenshotAnalyzer.AnalyzedScreenshot analyzed = ScreenshotAnalyzer.Analyze(bitmap);

        var text = new System.Text.StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"尺寸 {analyzed.Width} × {analyzed.Height}");
        text.AppendLine(CultureInfo.InvariantCulture, $"行数 {analyzed.Lines.Count}");

        foreach (TextLine line in analyzed.Lines)
        {
            text.AppendLine(
                CultureInfo.InvariantCulture,
                $"#{line.Index + 1:00} top={line.Top} 高={line.Height} 左={line.Left} 右={line.Right}");
        }

        File.WriteAllText(outputPath, text.ToString());
    }
}
