using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using FFXIVSubmarineLedger.Domain.Settings;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Applies one of the two colour palettes at runtime. Layout, control geometry and styles stay
/// unchanged: brushes are replaced at the application resource level and every XAML reference uses
/// DynamicResource, so a switch repaints the whole window without recreating views.
/// </summary>
public static class ThemeManager
{
    public static UiTheme Current { get; private set; } = UiTheme.Classic;

    public static event EventHandler? ThemeChanged;

    private static readonly Dictionary<string, Color> ClassicBrushColors = new(StringComparer.Ordinal)
    {
        ["PaperBrush"] = Color.Parse("#FFFFFF"),
        ["SideBrush"] = Color.Parse("#FFFFFF"),
        ["CardBrush"] = Color.Parse("#FAFAFA"),
        ["CardSoftBrush"] = Color.Parse("#F2F2F2"),
        ["HairlineBrush"] = Color.Parse("#DFDFDF"),
        ["FieldBrush"] = Color.Parse("#FFFFFF"),
        ["FieldBorderBrush"] = Color.Parse("#C8C8C8"),
        ["InkBrush"] = Color.Parse("#000000"),
        ["MutedBrush"] = Color.Parse("#666666"),
        ["AccentBrush"] = Color.Parse("#0078D4"),
        ["AccentHoverBrush"] = Color.Parse("#106EBE"),
        ["AccentPressedBrush"] = Color.Parse("#005A9E"),
        ["AccentSoftBrush"] = Color.Parse("#E6F2FC"),
        ["AccentBorderBrush"] = Color.Parse("#A8CEEE"),
        ["AccentDisabledBrush"] = Color.Parse("#B3D1EA"),
        ["TrackBrush"] = Color.Parse("#E5E5E5"),
        ["WarnBrush"] = Color.Parse("#C08030"),
        ["DangerBrush"] = Color.Parse("#E05555"),
        ["DangerSoftBrush"] = Color.Parse("#FBE9E9"),
        ["DangerHoverBrush"] = Color.Parse("#F7DEDE"),
        ["DangerPressedBrush"] = Color.Parse("#F2D2D2"),
        ["DangerStrongPressedBrush"] = Color.Parse("#B83A3A"),
        ["DisabledBorderBrush"] = Color.Parse("#E0E0E0"),
        ["FaintBrush"] = Color.Parse("#A6A6A6"),
        ["OutOfMonthBrush"] = Color.Parse("#B3B3B3"),
        ["ChartGuideBrush"] = Color.Parse("#66808080"),
        ["ChartHoverBoxBrush"] = Color.Parse("#E62B2B2B"),

        ["TextControlBackground"] = Color.Parse("#FFFFFF"),
        ["TextControlBackgroundPointerOver"] = Color.Parse("#F3F3F3"),
        ["TextControlBackgroundFocused"] = Color.Parse("#FFFFFF"),
        ["TextControlBackgroundDisabled"] = Color.Parse("#F0F0F0"),
        ["TextControlBorderBrush"] = Color.Parse("#C8C8C8"),
        ["TextControlBorderBrushPointerOver"] = Color.Parse("#A6A6A6"),
        ["TextControlBorderBrushFocused"] = Color.Parse("#0078D4"),
        ["TextControlBorderBrushDisabled"] = Color.Parse("#E0E0E0"),
        ["TextControlForeground"] = Color.Parse("#000000"),
        ["TextControlForegroundPointerOver"] = Color.Parse("#000000"),
        ["TextControlForegroundFocused"] = Color.Parse("#000000"),
        ["TextControlForegroundDisabled"] = Color.Parse("#A6A6A6"),
        ["TextControlPlaceholderForeground"] = Color.Parse("#666666"),
        ["TextControlPlaceholderForegroundPointerOver"] = Color.Parse("#666666"),
        ["TextControlPlaceholderForegroundFocused"] = Color.Parse("#666666"),
        ["TextControlPlaceholderForegroundDisabled"] = Color.Parse("#A6A6A6"),

        ["ComboBoxBackground"] = Color.Parse("#FFFFFF"),
        ["ComboBoxBackgroundPointerOver"] = Color.Parse("#F3F3F3"),
        ["ComboBoxBackgroundPressed"] = Color.Parse("#EAEAEA"),
        ["ComboBoxBackgroundDisabled"] = Color.Parse("#F0F0F0"),
        ["ComboBoxBackgroundUnfocused"] = Color.Parse("#FFFFFF"),
        ["ComboBoxBackgroundBorderBrushFocused"] = Color.Parse("#0078D4"),
        ["ComboBoxBorderBrush"] = Color.Parse("#C8C8C8"),
        ["ComboBoxBorderBrushPointerOver"] = Color.Parse("#A6A6A6"),
        ["ComboBoxBorderBrushPressed"] = Color.Parse("#A6A6A6"),
        ["ComboBoxBorderBrushDisabled"] = Color.Parse("#E0E0E0"),
        ["ComboBoxForeground"] = Color.Parse("#000000"),
        ["ComboBoxForegroundPointerOver"] = Color.Parse("#000000"),
        ["ComboBoxForegroundPressed"] = Color.Parse("#000000"),
        ["ComboBoxForegroundFocused"] = Color.Parse("#000000"),
        ["ComboBoxForegroundFocusedPressed"] = Color.Parse("#000000"),
        ["ComboBoxForegroundDisabled"] = Color.Parse("#A6A6A6"),
        ["ComboBoxPlaceHolderForeground"] = Color.Parse("#666666"),
        ["ComboBoxPlaceHolderForegroundFocusedPressed"] = Color.Parse("#666666"),
        ["ComboBoxDropDownGlyphForeground"] = Color.Parse("#666666"),
        ["ComboBoxDropDownGlyphForegroundFocused"] = Color.Parse("#0078D4"),
        ["ComboBoxDropDownGlyphForegroundFocusedPressed"] = Color.Parse("#0078D4"),
        ["ComboBoxDropDownGlyphForegroundDisabled"] = Color.Parse("#A6A6A6"),
        ["ComboBoxDropDownBackground"] = Color.Parse("#FFFFFF"),
        ["ComboBoxDropDownBorderBrush"] = Color.Parse("#C8C8C8"),
        ["ComboBoxItemBackgroundPointerOver"] = Color.Parse("#F2F2F2"),
        ["ComboBoxItemBackgroundSelected"] = Color.Parse("#E6F2FC"),
        ["ComboBoxItemBackgroundSelectedPointerOver"] = Color.Parse("#D9EAF9"),
        ["ComboBoxItemForeground"] = Color.Parse("#000000"),
        ["ComboBoxItemForegroundPointerOver"] = Color.Parse("#000000"),
        ["ComboBoxItemForegroundSelected"] = Color.Parse("#005A9E"),
        ["ComboBoxItemForegroundSelectedPointerOver"] = Color.Parse("#005A9E"),

        ["CalendarViewBackground"] = Color.Parse("#FFFFFF"),
        ["CalendarViewBorderBrush"] = Color.Parse("#C8C8C8"),
        ["CalendarViewForeground"] = Color.Parse("#666666"),
        ["CalendarViewCalendarItemForeground"] = Color.Parse("#000000"),
        ["CalendarViewTodayForeground"] = Color.Parse("#005A9E"),
        ["CalendarViewOutOfScopeForeground"] = Color.Parse("#B3B3B3"),
        ["CalendarViewBlackoutForeground"] = Color.Parse("#B3B3B3"),
        ["CalendarViewWeekDayForegroundDisabled"] = Color.Parse("#A6A6A6"),
        ["CalendarViewNavigationButtonBorderBrushPointerOver"] = Color.Parse("#C8C8C8"),
        ["CalendarViewNavigationButtonForegroundPointerOver"] = Color.Parse("#000000"),
        ["CalendarViewNavigationButtonForegroundPressed"] = Color.Parse("#0078D4"),

        ["CaptionButtonForeground"] = Color.Parse("#000000"),
        ["CaptionButtonBackground"] = Color.Parse("#F3F3F3"),
        ["CaptionButtonBorderBrush"] = Color.Parse("#DFDFDF"),
    };

    private static readonly Dictionary<string, Color> ClassicPalette = new(StringComparer.Ordinal)
    {
        ["Accent"] = Color.Parse("#0078D4"),
        ["RegionColor"] = Color.Parse("#FFFFFF"),
        ["AltHigh"] = Color.Parse("#FFFFFF"),
        ["AltLow"] = Color.Parse("#33FFFFFF"),
        ["AltMedium"] = Color.Parse("#99FFFFFF"),
        ["AltMediumHigh"] = Color.Parse("#CCFFFFFF"),
        ["AltMediumLow"] = Color.Parse("#66FFFFFF"),
        ["BaseHigh"] = Color.Parse("#000000"),
        ["BaseLow"] = Color.Parse("#33000000"),
        ["BaseMedium"] = Color.Parse("#99000000"),
        ["BaseMediumHigh"] = Color.Parse("#CC000000"),
        ["BaseMediumLow"] = Color.Parse("#66000000"),
        ["ChromeAltLow"] = Color.Parse("#171717"),
        ["ChromeBlackHigh"] = Color.Parse("#000000"),
        ["ChromeBlackLow"] = Color.Parse("#33000000"),
        ["ChromeBlackMedium"] = Color.Parse("#CC000000"),
        ["ChromeBlackMediumLow"] = Color.Parse("#66000000"),
        ["ChromeDisabledHigh"] = Color.Parse("#CCCCCC"),
        ["ChromeDisabledLow"] = Color.Parse("#7A7A7A"),
        ["ChromeGray"] = Color.Parse("#767676"),
        ["ChromeHigh"] = Color.Parse("#CCCCCC"),
        ["ChromeLow"] = Color.Parse("#F2F2F2"),
        ["ChromeMedium"] = Color.Parse("#E6E6E6"),
        ["ChromeMediumLow"] = Color.Parse("#F2F2F2"),
        ["ListLow"] = Color.Parse("#19000000"),
        ["ListMedium"] = Color.Parse("#33000000"),
    };

    private static readonly string[] PaletteKeys =
    [
        "RegionColor", "AltHigh", "AltLow", "AltMedium", "AltMediumHigh", "AltMediumLow",
        "BaseHigh", "BaseLow", "BaseMedium", "BaseMediumHigh", "BaseMediumLow",
        "ChromeAltLow", "ChromeBlackHigh", "ChromeBlackLow", "ChromeBlackMedium", "ChromeBlackMediumLow",
        "ChromeDisabledHigh", "ChromeDisabledLow", "ChromeGray", "ChromeHigh", "ChromeLow", "ChromeMedium", "ChromeMediumLow",
        "ListLow", "ListMedium",
    ];

    private static Dictionary<string, Color>? _paperBrushColors;
    private static Dictionary<string, Color>? _paperPaletteColors;

    /// <summary>Apply the requested palette to the running application (no-op when resources are unavailable).</summary>
    public static void Apply(UiTheme theme)
    {
        if (Avalonia.Application.Current is { } app)
        {
            CapturePaper(app);

            foreach ((string key, Color classicColor) in ClassicBrushColors)
            {
                Color color = theme == UiTheme.Classic ? classicColor : _paperBrushColors![key];
                app.Resources[key] = new SolidColorBrush(color);
            }

            ApplyPalette(app, theme);
            app.Resources["FocusRingShadow"] = BoxShadows.Parse(
                theme == UiTheme.Classic ? "0 0 0 2 #CCE4F7" : "0 0 0 2 #E4EEE7");
            app.Resources["PopupShadow"] = BoxShadows.Parse(
                theme == UiTheme.Classic ? "0 8 24 #22000000" : "0 8 24 #211F1B1A");
        }

        Current = theme;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Resolve a theme brush for controls that draw directly in code.</summary>
    public static IBrush GetBrush(string key)
    {
        if (Avalonia.Application.Current is { } app
            && app.TryGetResource(key, ThemeVariant.Light, out object? value)
            && value is IBrush brush)
            return brush;

        return Brushes.Transparent;
    }

    private static void CapturePaper(Avalonia.Application app)
    {
        if (_paperBrushColors is not null)
            return;

        Dictionary<string, Color> brushes = new(StringComparer.Ordinal);
        foreach (string key in ClassicBrushColors.Keys)
        {
            if (app.TryGetResource(key, ThemeVariant.Light, out object? value)
                && value is SolidColorBrush brush)
                brushes[key] = brush.Color;
            else
                brushes[key] = Color.Parse("#FF00FF");
        }

        Dictionary<string, Color> palette = new(StringComparer.Ordinal);
        FluentTheme? fluent = app.Styles.OfType<FluentTheme>().FirstOrDefault();
        if (fluent is not null && fluent.Palettes.TryGetValue(ThemeVariant.Light, out ColorPaletteResources? p))
        {
            foreach (string key in PaletteKeys)
                palette[key] = ReadPaletteColor(p, key);
            palette["Accent"] = p.Accent;
        }
        else
        {
            foreach (string key in PaletteKeys)
                palette[key] = default;
            palette["Accent"] = Color.Parse("#3C7A5E");
        }

        _paperBrushColors = brushes;
        _paperPaletteColors = palette;
    }

    private static void ApplyPalette(Avalonia.Application app, UiTheme theme)
    {
        FluentTheme? fluent = app.Styles.OfType<FluentTheme>().FirstOrDefault();
        if (fluent is null)
            return;

        if (!fluent.Palettes.TryGetValue(ThemeVariant.Light, out ColorPaletteResources? palette))
        {
            palette = new ColorPaletteResources();
            fluent.Palettes[ThemeVariant.Light] = palette;
        }

        Dictionary<string, Color> colors = theme == UiTheme.Classic ? ClassicPalette : _paperPaletteColors!;
        foreach (string key in PaletteKeys)
            WritePaletteColor(palette, key, colors[key]);

        // Accent raises the palette's ResourcesChanged event; set it last so every palette key refreshes.
        palette.Accent = colors["Accent"];
    }

    private static Color ReadPaletteColor(ColorPaletteResources palette, string key) => key switch
    {
        "RegionColor" => palette.RegionColor,
        "AltHigh" => palette.AltHigh,
        "AltLow" => palette.AltLow,
        "AltMedium" => palette.AltMedium,
        "AltMediumHigh" => palette.AltMediumHigh,
        "AltMediumLow" => palette.AltMediumLow,
        "BaseHigh" => palette.BaseHigh,
        "BaseLow" => palette.BaseLow,
        "BaseMedium" => palette.BaseMedium,
        "BaseMediumHigh" => palette.BaseMediumHigh,
        "BaseMediumLow" => palette.BaseMediumLow,
        "ChromeAltLow" => palette.ChromeAltLow,
        "ChromeBlackHigh" => palette.ChromeBlackHigh,
        "ChromeBlackLow" => palette.ChromeBlackLow,
        "ChromeBlackMedium" => palette.ChromeBlackMedium,
        "ChromeBlackMediumLow" => palette.ChromeBlackMediumLow,
        "ChromeDisabledHigh" => palette.ChromeDisabledHigh,
        "ChromeDisabledLow" => palette.ChromeDisabledLow,
        "ChromeGray" => palette.ChromeGray,
        "ChromeHigh" => palette.ChromeHigh,
        "ChromeLow" => palette.ChromeLow,
        "ChromeMedium" => palette.ChromeMedium,
        "ChromeMediumLow" => palette.ChromeMediumLow,
        "ListLow" => palette.ListLow,
        "ListMedium" => palette.ListMedium,
        _ => default,
    };

    private static void WritePaletteColor(ColorPaletteResources palette, string key, Color value)
    {
        switch (key)
        {
            case "RegionColor": palette.RegionColor = value; break;
            case "AltHigh": palette.AltHigh = value; break;
            case "AltLow": palette.AltLow = value; break;
            case "AltMedium": palette.AltMedium = value; break;
            case "AltMediumHigh": palette.AltMediumHigh = value; break;
            case "AltMediumLow": palette.AltMediumLow = value; break;
            case "BaseHigh": palette.BaseHigh = value; break;
            case "BaseLow": palette.BaseLow = value; break;
            case "BaseMedium": palette.BaseMedium = value; break;
            case "BaseMediumHigh": palette.BaseMediumHigh = value; break;
            case "BaseMediumLow": palette.BaseMediumLow = value; break;
            case "ChromeAltLow": palette.ChromeAltLow = value; break;
            case "ChromeBlackHigh": palette.ChromeBlackHigh = value; break;
            case "ChromeBlackLow": palette.ChromeBlackLow = value; break;
            case "ChromeBlackMedium": palette.ChromeBlackMedium = value; break;
            case "ChromeBlackMediumLow": palette.ChromeBlackMediumLow = value; break;
            case "ChromeDisabledHigh": palette.ChromeDisabledHigh = value; break;
            case "ChromeDisabledLow": palette.ChromeDisabledLow = value; break;
            case "ChromeGray": palette.ChromeGray = value; break;
            case "ChromeHigh": palette.ChromeHigh = value; break;
            case "ChromeLow": palette.ChromeLow = value; break;
            case "ChromeMedium": palette.ChromeMedium = value; break;
            case "ChromeMediumLow": palette.ChromeMediumLow = value; break;
            case "ListLow": palette.ListLow = value; break;
            case "ListMedium": palette.ListMedium = value; break;
        }
    }
}
