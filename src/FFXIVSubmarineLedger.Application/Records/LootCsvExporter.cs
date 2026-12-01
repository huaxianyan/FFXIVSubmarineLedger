using System.Globalization;
using System.Text;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Application.Records;

/// <remarks>
/// Written with a UTF-8 BOM; without it Excel renders Japanese and Chinese as garbage.
/// </remarks>
public static class LootCsvExporter
{
    /// <param name="resolveItemName">Without it the stored name passes through.</param>
    public static string ToCsv(
        IReadOnlyList<LootRecord> records,
        IReadOnlyDictionary<Guid, string> characterNames,
        Func<uint, string, string>? resolveItemName = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(characterNames);

        resolveItemName ??= static (_, stored) => stored;

        var builder = new StringBuilder();

        foreach (string column in Header())
            builder.Append(Escape(column)).Append(',');
        builder.Length -= 1;
        builder.Append("\r\n");

        foreach (LootRecord record in records)
        {
            string character = characterNames.GetValueOrDefault(
                record.CharacterId,
                Loc.Get("stats.unknownCharacter"));

            foreach (LootItem item in record.Items)
            {
                builder
                    .Append(record.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                    .Append(Escape(character)).Append(',')
                    .Append(Escape(record.FreeCompanyId is null ? string.Empty : record.FreeCompanyId.Value.ToString())).Append(',')
                    .Append(Escape(resolveItemName(item.ItemId, item.ItemName))).Append(',')
                    .Append(item.Quantity.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(item.IsHighQuality ? "HQ" : "NQ").Append(',')
                    .Append(item.UnitPrice.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(item.Subtotal.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(Escape(record.Note))
                    .Append("\r\n");
            }
        }

        return builder.ToString();
    }

    /// <summary>Write with BOM so Excel detects UTF-8.</summary>
    public static async Task WriteAsync(string path, string csv, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        await File.WriteAllTextAsync(path, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), ct)
            .ConfigureAwait(false);
    }

    /// <summary>Escape commas, quotes and newlines per CSV rules.</summary>
    private static string[] Header() =>
    [
        Loc.Get("csv.date"),
        Loc.Get("csv.character"),
        Loc.Get("csv.freeCompany"),
        Loc.Get("csv.item"),
        Loc.Get("csv.quantity"),
        Loc.Get("csv.quality"),
        Loc.Get("csv.unitPrice"),
        Loc.Get("csv.subtotal"),
        Loc.Get("csv.note"),
    ];

    private static string Escape(string value)
    {
        if (value.Length == 0)
            return value;

        bool needsQuotes = value.Contains(',', StringComparison.Ordinal)
            || value.Contains('"', StringComparison.Ordinal)
            || value.Contains('\n', StringComparison.Ordinal)
            || value.Contains('\r', StringComparison.Ordinal);

        return needsQuotes
            ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : value;
    }
}
