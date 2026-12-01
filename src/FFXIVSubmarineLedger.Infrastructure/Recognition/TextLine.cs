namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>Coordinates are relative to the full screenshot; <see cref="Right" /> and
/// <see cref="Bottom" /> are inclusive.</remarks>
public readonly record struct TextLine(int Index, int Top, int Height, int Left, int Right)
{
    public int Bottom => Top + Height - 1;

    public int Width => Right - Left + 1;
}
