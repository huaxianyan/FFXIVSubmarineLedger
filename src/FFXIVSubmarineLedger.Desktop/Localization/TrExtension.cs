using Avalonia.Data;
using Avalonia.Markup.Xaml;
using FFXIVSubmarineLedger.Application.Localization;

namespace FFXIVSubmarineLedger.Desktop.Localization;

/// <summary>
/// UI strings in XAML: Text="{loc:Tr Records.Save}".
///
/// Each binding gets its own <see cref="LocalizedText" />; a language switch notifies each one
/// via <see cref="Loc" />, refreshing the UI without rebuilding the window.
/// </summary>
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string key) => Key = key;

    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => new Binding
    {
        Path = nameof(LocalizedText.Value),
        Source = new LocalizedText(Key),
        Mode = BindingMode.OneWay,
    };
}
