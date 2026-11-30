using System.ComponentModel;
using FFXIVSubmarineLedger.Application.Localization;

namespace FFXIVSubmarineLedger.Desktop.Localization;

/// <summary>
/// Binding source for one UI string: holds a key; <see cref="Value" /> reads it in the current language.
///
/// Why not bind the <see cref="Loc" /> indexer directly: Avalonia 12's binding engine does not
/// re-evaluate indexer paths on PropertyChanged("Item[]") (nor on an empty-property-name full
/// refresh), so the UI stays in the old language after a switch — a user reported "still Chinese
/// after switching to Japanese". Plain property notification is the reliable route.
/// </summary>
public sealed class LocalizedText : INotifyPropertyChanged
{
    internal static readonly List<WeakReference<LocalizedText>> Live = [];

    static LocalizedText() => Loc.Instance.LanguageChanged += (_, _) => RelocalizeAll();

    private readonly string _key;

    public LocalizedText(string key)
    {
        _key = key;

        lock (Live)
            Live.Add(new WeakReference<LocalizedText>(this));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Value => Loc.Get(_key);

    internal void Relocalize() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));

    /// <summary>Notify all live bindings after a language switch; weak references die with their views.</summary>
    private static void RelocalizeAll()
    {
        lock (Live)
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                if (Live[i].TryGetTarget(out LocalizedText? text))
                    text.Relocalize();
                else
                    Live.RemoveAt(i);
            }
        }
    }
}
