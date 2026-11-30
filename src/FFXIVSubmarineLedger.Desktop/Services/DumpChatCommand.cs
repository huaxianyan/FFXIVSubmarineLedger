using System.Globalization;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using FFXIVSubmarineLedger.Platform.Windows.GameChat;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Dev command: read the game chat box once into a text file to verify real line formats.
///
/// Usage: FFXIVSubmarineLedger.exe --dump-chat &lt;output.txt&gt; (privilege must match the game's).
/// </summary>
internal static class DumpChatCommand
{
    public static bool TryParse(string[] args, out string outputPath)
    {
        outputPath = string.Empty;

        if (args.Length < 2 || args[0] is not "--dump-chat")
            return false;

        outputPath = args[1];
        return true;
    }

    public static void Run(string outputPath)
    {
        var text = new System.Text.StringBuilder();

        using var reader = new SharlayanChatReader();

        if (!reader.TryAttach(out string message))
        {
            text.AppendLine(message);
            File.WriteAllText(outputPath, text.ToString());
            return;
        }

        IReadOnlyList<string> lines = reader.ReadNewLines();

        // Read again immediately: tells whether the reader delivers increments or replays the whole history.
        // Incremental means round 2 is near zero; replay means round 2 is nearly as large as round 1.
        Thread.Sleep(1000);
        IReadOnlyList<string> second = reader.ReadNewLines();

        text.AppendLine(CultureInfo.InvariantCulture, $"已连接 {reader.IsAttached}");
        text.AppendLine(CultureInfo.InvariantCulture, $"首轮 {lines.Count} 行 / 第二轮 {second.Count} 行");

        foreach (string line in lines)
            text.AppendLine(line);

        // Also list recognized loot lines, verifying the whole chain with one command.
        IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(lines, ItemCatalog.Load());
        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"入手 {loot.Count} 条");

        foreach (RecognizedLoot entry in loot)
        {
            string name = entry.IsHighQuality ? $"{entry.ItemName}(HQ)" : entry.ItemName;
            string submarine = entry.SubmarineName is { Length: > 0 } sub ? $"[{sub}] " : "[未标明艇] ";
            string suffix = entry.IsKnown ? string.Empty : "  [未命中词表]";
            text.AppendLine(
                CultureInfo.InvariantCulture,
                $"#{entry.LineNumber:00} {submarine}{name} ×{entry.Quantity} @{entry.UnitPrice} = {entry.Subtotal}{suffix}");
        }

        File.WriteAllText(outputPath, text.ToString());
    }
}
