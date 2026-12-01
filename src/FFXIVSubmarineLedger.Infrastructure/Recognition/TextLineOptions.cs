namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>
/// Defaults come from real Japanese-client log screenshots (756 x 798). Band height is measured
/// from the image, so resolution and font size need no retuning; only the absolute luminance
/// thresholds may need adjusting for different in-game brightness.
/// </remarks>
public sealed class TextLineOptions
{
    /// <remarks>White glyphs with a black outline: 200 separates text from most scenery.</remarks>
    public byte BrightnessThreshold { get; init; } = 200;

    /// <remarks>
    /// A bright pixel must have something this dark within the radius to count as log text. Bright
    /// scenery (floors, signs) has no such dark pixels, which keeps it out.
    /// </remarks>
    public byte OutlineThreshold { get; init; } = 90;

    /// <remarks>Glyph strokes are 2-3 px; 2 is enough without mistaking line spacing for an outline.</remarks>
    public int OutlineRadius { get; init; } = 2;

    /// <remarks>Filters out stray highlights.</remarks>
    public int MinPixelsPerRow { get; init; } = 5;

    /// <remarks>Below this is noise; the log area's edges carry 2-4 px bright slivers.</remarks>
    public int MinBandHeight { get; init; } = 6;

    /// <remarks>Relative to the median band height; far shorter bands are not text lines.</remarks>
    public double HeightFloorRatio { get; init; } = 0.55;

    /// <remarks>Far taller bands are usually merged lines or bright scenery; dropping them is safer.</remarks>
    public double HeightCeilingRatio { get; init; } = 1.8;
}
