namespace FFXIVSubmarineLedger.Domain.Texts;

/// <summary>
/// Edit distance for item and submarine names, both of which suffer from OCR
/// misreads of one or two characters. Shared so the two features cannot drift
/// apart in threshold tuning.
/// </summary>
public static class TextDistance
{
    /// <summary>Levenshtein distance (insert/delete/substitute each cost 1).</summary>
    public static int Levenshtein(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (left.Length == 0)
            return right.Length;

        if (right.Length == 0)
            return left.Length;

        // Names number in the dozens at ~20 chars each; plain arrays beat buffer reuse.
        int[] previous = new int[right.Length + 1];
        int[] current = new int[right.Length + 1];

        for (int j = 0; j <= right.Length; j++)
            previous[j] = j;

        for (int i = 1; i <= left.Length; i++)
        {
            current[0] = i;

            for (int j = 1; j <= right.Length; j++)
            {
                int cost = left[i - 1] == right[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}
