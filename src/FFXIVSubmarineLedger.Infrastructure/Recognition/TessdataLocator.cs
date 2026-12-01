namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>Models ship with the program; nothing depends on a system OCR install.</remarks>
public static class TessdataLocator
{
    public const string ModelFileName = "jpn.traineddata";

    /// <remarks><c>Data/tessdata</c> next to the executable.</remarks>
    public static string DefaultDirectory => Path.Combine(AppContext.BaseDirectory, "Data", "tessdata");

    /// <remarks>The message reaches the user, so a missing directory or model names the expected path.</remarks>
    public static string Resolve(string? directory = null)
    {
        string resolved = string.IsNullOrWhiteSpace(directory) ? DefaultDirectory : directory;

        if (!Directory.Exists(resolved))
            throw new DirectoryNotFoundException($"找不到 OCR 模型目录：{resolved}");

        string model = Path.Combine(resolved, ModelFileName);
        if (!File.Exists(model))
            throw new FileNotFoundException($"OCR 模型目录里缺少 {ModelFileName}：{resolved}", model);

        return resolved;
    }
}
