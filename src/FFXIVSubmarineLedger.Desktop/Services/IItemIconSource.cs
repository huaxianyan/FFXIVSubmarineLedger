using Avalonia.Media.Imaging;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>Item icon lookup. Null means "no icon"; callers fall back to the name alone.</summary>
public interface IItemIconSource
{
    Task<Bitmap?> GetAsync(uint itemId, CancellationToken ct = default);
}
