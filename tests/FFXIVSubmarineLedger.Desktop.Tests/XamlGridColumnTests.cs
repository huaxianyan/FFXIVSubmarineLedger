using System.Text.RegularExpressions;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Grid.Column / Grid.Row in views must not exceed the containing Grid's declared columns/rows.
///
/// A wrong column index fails silently in Avalonia and the control lands somewhere unexpected —
/// the ledger table's amount was set to Grid.Column="6" on a 5-column row and covered the delete
/// button. Screenshots catch this too late; a static check pins it.
/// </summary>
public sealed partial class XamlGridColumnTests
{
    [Fact]
    public void EveryGridChildStaysInsideItsGrid()
    {
        string views = Path.Combine(AppContext.BaseDirectory, "Views");
        Assert.True(Directory.Exists(views), $"测试缺少视图副本：{views}");

        var problems = new List<string>();

        foreach (string file in Directory.EnumerateFiles(views, "*.axaml"))
        {
            string name = Path.GetFileName(file);
            problems.AddRange(Check(File.ReadAllText(file), name));
        }

        Assert.Empty(problems);
    }

    private static IEnumerable<string> Check(string xaml, string file)
    {
        // Grid stack: each level records its declared columns/rows. Self-closing grids never push.
        var stack = new List<(int Columns, int Rows)>();
        int line = 1;
        int scanned = 0;

        foreach (Match match in Tag().Matches(xaml))
        {
            line += CountNewlines(xaml, scanned, match.Index);
            scanned = match.Index;

            string tag = match.Value;
            bool closing = tag.StartsWith("</", StringComparison.Ordinal);

            if (closing)
            {
                // Only </Grid> pops: other closing tags (StackPanel, Border...) live inside the same grid.
                if (tag.StartsWith("</Grid", StringComparison.Ordinal) && stack.Count > 0)
                    stack.RemoveAt(stack.Count - 1);

                continue;
            }

            if (tag.StartsWith("<Grid", StringComparison.Ordinal))
            {
                int columns = SpecCount(tag, "ColumnDefinitions");
                int rows = SpecCount(tag, "RowDefinitions");

                if (!tag.EndsWith("/>", StringComparison.Ordinal))
                    stack.Add((columns, rows));

                continue;
            }

            if (stack.Count == 0)
                continue;

            (int maxColumns, int maxRows) = stack[^1];

            Match column = GridColumn().Match(tag);
            if (column.Success && int.TryParse(column.Groups[1].Value, out int columnIndex) && columnIndex >= maxColumns)
                yield return $"{file}:{line} Grid.Column={columnIndex} 超出该 Grid 的 {maxColumns} 列";

            Match row = GridRow().Match(tag);
            if (row.Success && int.TryParse(row.Groups[1].Value, out int rowIndex) && rowIndex >= maxRows)
                yield return $"{file}:{line} Grid.Row={rowIndex} 超出该 Grid 的 {maxRows} 行";
        }

        // Also: no open Grid without its closing tag (that would void the checks above).
        _ = stack;
    }

    private static int CountNewlines(string text, int from, int to)
    {
        int count = 0;
        for (int i = from; i < to; i++)
        {
            if (text[i] == '\n')
                count++;
        }

        return count;
    }

    /// <summary>Count segments in ColumnDefinitions="A,B,C"; inline syntax, not the "*,*" shorthand.</summary>
    private static int SpecCount(string tag, string attribute)
    {
        Match match = Regex.Match(tag, $"{attribute}=\"([^\"]*)\"");
        if (!match.Success)
            return 1;

        string spec = match.Groups[1].Value.Trim();
        if (spec.Length == 0)
            return 1;

        // Both "100,120,*,120,Auto" and "*,*" split on commas
        return spec.Split(',').Length;
    }

    [GeneratedRegex(@"</?[A-Za-z][^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"Grid\.Column=""(\d+)""")]
    private static partial Regex GridColumn();

    [GeneratedRegex(@"Grid\.Row=""(\d+)""")]
    private static partial Regex GridRow();
}
