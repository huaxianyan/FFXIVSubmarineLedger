namespace FFXIVSubmarineLedger.Domain.Catalog;

/// <summary>
/// Vendor sell price conversion. HQ vendor price is NQ +10%, rounded UP.
/// Rounding direction was verified against real data: NQ 2 -> HQ 3, NQ 12 -> HQ 14.
/// Rounding-to-nearest would give 2 and 13; only ceiling matches every sample.
/// Kept in integer math to avoid floating-point drift of 1 gil.
/// </summary>
public static class ShopPrice
{
    public static int For(int shopPriceNq, bool highQuality)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(shopPriceNq);

        return highQuality ? ((shopPriceNq * 11) + 9) / 10 : shopPriceNq;
    }
}
