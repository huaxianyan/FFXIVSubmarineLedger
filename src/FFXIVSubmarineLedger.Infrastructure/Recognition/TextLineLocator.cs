namespace FFXIVSubmarineLedger.Infrastructure.Recognition;

/// <remarks>
/// Row projection plus band-height normalization. Left-edge clustering is deliberately skipped:
/// keeping one extra line the user can delete is cheaper than losing one and forcing a re-shot,
/// which the old icon-matching route paid for.
///
/// Log text over bright scenery is common and glues neighbouring lines into one tall band. Such a
/// band is not dropped but re-scanned for bright pixels with a dark outline: white glyphs with thin
/// black edges are distinguishable from a flat bright background.
/// </remarks>
public static class TextLineLocator
{
    public static IReadOnlyList<TextLine> Locate(GrayImage image, TextLineOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        options ??= new TextLineOptions();

        List<(int Top, int Height)> bands = FindBands(image, options);

        // 1-2 px slivers stay out of the median: they are stroke-edge leftovers that would drag the
        // typical height down, lowering the ceiling until real text lines get dropped as too tall.
        List<(int Top, int Height)> candidates = [.. bands.Where(band => band.Height >= options.MinBandHeight)];
        if (candidates.Count == 0)
            return [];

        int median = Median([.. candidates.Select(x => x.Height)]);
        int minHeight = Math.Max(options.MinBandHeight, (int)(median * options.HeightFloorRatio));
        int maxHeight = Math.Max(minHeight, (int)Math.Ceiling(median * options.HeightCeilingRatio));

        var lines = new List<TextLine>(candidates.Count);
        foreach ((int top, int height) in candidates)
        {
            foreach ((int lineTop, int lineHeight, bool tighten) in Resolve(image, top, height, options, minHeight, maxHeight))
            {
                (int left, int right) = HorizontalExtent(image, lineTop, lineHeight, options, tighten);
                lines.Add(new TextLine(lines.Count, lineTop, lineHeight, left, right));
            }
        }

        return lines;
    }

    /// <remarks>
    /// A normal-height band is kept as is, a tall one is split, a short one is dropped. Split lines
    /// carry <c>tighten</c>: their surroundings are bright, so the horizontal bounds must be pulled
    /// in on outline pixels or the bright block joins the crop and skews the threshold.
    /// </remarks>
    private static List<(int Top, int Height, bool Tighten)> Resolve(
        GrayImage image,
        int top,
        int height,
        TextLineOptions options,
        int minHeight,
        int maxHeight)
    {
        if (height < minHeight)
            return [];

        if (height <= maxHeight)
            return [(top, height, false)];

        return [.. FindOutlinedBands(image, top, height, options)
            .Where(band => band.Height >= minHeight && band.Height <= maxHeight)
            .Select(band => (band.Top, band.Height, true))];
    }

    private static List<(int Top, int Height)> FindBands(GrayImage image, TextLineOptions options) =>
        ScanBands(image, 0, image.Height, options, CountBrightPixelsInRow);

    /// <remarks>Re-scans a tall band for bright pixels with a dark outline.</remarks>
    private static List<(int Top, int Height)> FindOutlinedBands(
        GrayImage image,
        int top,
        int height,
        TextLineOptions options) =>
        ScanBands(image, top, top + height, options, CountOutlinedPixelsInRow);

    /// <remarks>Counts text pixels per row and joins consecutive rows into bands.</remarks>
    private static List<(int Top, int Height)> ScanBands(
        GrayImage image,
        int from,
        int to,
        TextLineOptions options,
        Func<GrayImage, int, TextLineOptions, int> countRow)
    {
        var bands = new List<(int Top, int Height)>();

        int runTop = -1;
        for (int y = from; y < to; y++)
        {
            bool isText = countRow(image, y, options) >= options.MinPixelsPerRow;

            if (isText && runTop < 0)
            {
                runTop = y;
            }
            else if (!isText && runTop >= 0)
            {
                bands.Add((runTop, y - runTop));
                runTop = -1;
            }
        }

        if (runTop >= 0)
            bands.Add((runTop, to - runTop));

        return bands;
    }

    private static int CountBrightPixelsInRow(GrayImage image, int y, TextLineOptions options)
    {
        int count = 0;
        int offset = y * image.Width;

        for (int x = 0; x < image.Width; x++)
        {
            if (image.Pixels[offset + x] >= options.BrightnessThreshold)
                count++;
        }

        return count;
    }

    private static int CountOutlinedPixelsInRow(GrayImage image, int y, TextLineOptions options)
    {
        int count = 0;
        int offset = y * image.Width;

        for (int x = 0; x < image.Width; x++)
        {
            if (image.Pixels[offset + x] >= options.BrightnessThreshold && HasDarkNeighbour(image, x, y, options))
                count++;
        }

        return count;
    }

    /// <remarks>Dark outline within <see cref="TextLineOptions.OutlineRadius" /> pixels above or below.</remarks>
    private static bool HasDarkNeighbour(GrayImage image, int x, int y, TextLineOptions options)
    {
        for (int dy = -options.OutlineRadius; dy <= options.OutlineRadius; dy++)
        {
            if (dy == 0)
                continue;

            int neighbour = y + dy;
            if (neighbour < 0 || neighbour >= image.Height)
                continue;

            if (image.Pixels[(neighbour * image.Width) + x] <= options.OutlineThreshold)
                return true;
        }

        return false;
    }

    private static (int Left, int Right) HorizontalExtent(
        GrayImage image,
        int top,
        int height,
        TextLineOptions options,
        bool requireOutline)
    {
        int left = image.Width;
        int right = -1;

        for (int y = top; y < top + height; y++)
        {
            int offset = y * image.Width;
            for (int x = 0; x < image.Width; x++)
            {
                if (image.Pixels[offset + x] < options.BrightnessThreshold)
                    continue;

                if (requireOutline && !HasDarkNeighbour(image, x, y, options))
                    continue;

                if (x < left)
                    left = x;

                if (x > right)
                    right = x;
            }
        }

        // A candidate band has at least one bright pixel; guard anyway so an empty band cannot yield -1.
        return right < 0 ? (0, 0) : (left, right);
    }

    private static int Median(int[] values)
    {
        int[] sorted = [.. values.Order()];
        int middle = sorted.Length / 2;

        return sorted.Length % 2 == 1
            ? sorted[middle]
            : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
