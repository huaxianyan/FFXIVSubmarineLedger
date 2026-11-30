using System.Globalization;
using System.Reflection;
using System.Text.Json;
using FFXIVSubmarineLedger.Domain.Settings;

namespace FFXIVSubmarineLedger.Application.Localization;

/// <summary>An available language; <paramref name="Name" /> comes from the file's own <c>language.name</c>.</summary>
public sealed record LanguageInfo(string Tag, string Name);

/// <summary>
/// UI strings, one JSON per language shipped as embedded resources (language-*.json), keyed lookup.
///
/// Adding a language requires no code changes: drop in a language-&lt;anything&gt;.json carrying its own
/// language.tag (e.g. "en") and language.name (e.g. "English"), with keys aligned to the existing
/// languages (a test compares the key sets).
///
/// Display only: log parsing language is decided by the parser, not here.
/// </summary>
public sealed class Loc : System.ComponentModel.INotifyPropertyChanged
{
    private static readonly Dictionary<string, Dictionary<string, string>> Tables = LoadTables();

    private string _language = ItemDisplayLanguage.Fallback;

    private Loc()
    {
    }

    public static Loc Instance { get; } = new();

    /// <summary>All shipped languages, sorted by file name.</summary>
    public static IReadOnlyList<LanguageInfo> Available { get; } =
    [
        .. Tables.Select(x => new LanguageInfo(x.Key, x.Value.GetValueOrDefault("language.name", x.Key))),
    ];

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? LanguageChanged;

    /// <summary>Key sets of all languages, for the alignment tests.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> KeySets =>
        Tables.ToDictionary(x => x.Key, x => (IReadOnlyCollection<string>)[.. x.Value.Keys]);

    /// <summary>Current language tag.</summary>
    public string Language => _language;

    /// <summary>String for the current language; missing keys fall back to English, then the default language, then the key itself.</summary>
    public string this[string key]
    {
        get
        {
            foreach (string language in FallbackChain())
            {
                if (Tables.TryGetValue(language, out Dictionary<string, string>? table)
                    && table.TryGetValue(key, out string? value))
                {
                    return value;
                }
            }

            return key;
        }
    }

    /// <summary>Switch language. Unknown tags are ignored rather than blanking the UI.</summary>
    public bool SetLanguage(string language)
    {
        if (!Tables.ContainsKey(language) || _language == language)
            return Tables.ContainsKey(language);

        _language = language;
        ItemDisplayLanguage.Current = language;
        // Notify the language change only: Avalonia 12's binding engine does not re-evaluate indexer
        // paths on "Item[]", so XAML binds one LocalizedText per spot (plain property notification).
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Language)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public static string Get(string key) => Instance[key];

    public static string Format(string key, params object[] args) =>
        string.Format(CultureInfo.InvariantCulture, Instance[key], args);

    /// <summary>Current language, then English, then the default; the fallback chain for missing keys.</summary>
    private IEnumerable<string> FallbackChain()
    {
        yield return _language;

        if (_language != "en")
            yield return "en";

        if (_language != ItemDisplayLanguage.Fallback)
            yield return ItemDisplayLanguage.Fallback;

        foreach (string other in Tables.Keys)
        {
            if (other != _language)
                yield return other;
        }
    }

    private static Dictionary<string, Dictionary<string, string>> LoadTables()
    {
        var tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        Assembly assembly = typeof(Loc).Assembly;

        string[] resources =
        [
            .. assembly.GetManifestResourceNames()
                .Where(x => x.Contains("language-", StringComparison.Ordinal)
                            && x.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal),
        ];

        if (resources.Length == 0)
            throw new InvalidOperationException("没有找到任何语言资源，检查 csproj 的 EmbeddedResource。");

        foreach (string resource in resources)
        {
            Dictionary<string, string> table = ReadTable(assembly, resource)
                ?? throw new InvalidOperationException($"语言资源 {resource} 不是合法的键值表。");

            if (!table.TryGetValue("language.tag", out string? tag) || string.IsNullOrWhiteSpace(tag))
                throw new InvalidOperationException($"语言资源 {resource} 缺少 language.tag，无法确定它是哪种语言。");

            if (!tables.TryAdd(tag, table))
                throw new InvalidOperationException($"语言标签 {tag} 重复了（{resource}）。");
        }

        return tables;
    }

    private static Dictionary<string, string>? ReadTable(Assembly assembly, string resource)
    {
        using Stream stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"读不到语言资源 {resource}。");

        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
    }
}
