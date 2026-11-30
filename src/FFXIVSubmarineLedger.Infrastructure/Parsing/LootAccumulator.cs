namespace FFXIVSubmarineLedger.Infrastructure.Parsing;

/// <summary>
/// Remembers which loot lines already became records so replayed history is not added twice.
///
/// The key is "submarine name + raw line", not an occurrence count: the log is ordered and
/// attribution runs over the ordered buffer, so the same text under a different submarine is a
/// different record (the same item from two submarines in one voyage is common). Text-only
/// counting would merge them; count-based comparison would drop repeats within one submarine.
/// </summary>
public sealed class LootAccumulator
{
    private readonly Dictionary<string, int> _materialized = new(StringComparer.Ordinal);

    /// <summary>Pick the entries from a full ordered scan that have not become records yet.</summary>
    public IReadOnlyList<RecognizedLoot> TakeNew(IReadOnlyList<RecognizedLoot> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var fresh = new List<RecognizedLoot>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (RecognizedLoot entry in entries)
        {
            string key = Key(entry);
            int count = seen.GetValueOrDefault(key) + 1;
            seen[key] = count;

            if (count <= _materialized.GetValueOrDefault(key))
                continue;

            _materialized[key] = count;
            fresh.Add(entry);
        }

        return fresh;
    }

    private static string Key(RecognizedLoot entry) => $"{entry.SubmarineName}\u0001{entry.RawLine}";
}
