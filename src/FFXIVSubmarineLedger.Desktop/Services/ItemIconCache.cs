using System.Text.Json;
using Avalonia.Media.Imaging;

namespace FFXIVSubmarineLedger.Desktop.Services;

/// <summary>
/// Item icons for the manual-add picker. Picking by name alone is how a wrong item gets booked,
/// so every row shows the icon next to the name.
///
/// Icons are game assets and are not shipped with the repository: the first use downloads them
/// from XIVAPI and keeps them under the local data directory, so later runs work offline. A failed
/// download just leaves the row without an icon; it must never block picking or saving.
/// </summary>
public sealed class ItemIconCache : IItemIconSource
{
    private const string AssetBase = "https://v2.xivapi.com/api/asset?path=";

    private readonly object _gate = new();
    private readonly Func<HttpClient> _clientFactory;
    private readonly string _directory;
    private readonly Dictionary<uint, string> _paths = [];
    private readonly Dictionary<uint, Bitmap?> _memory = [];
    private readonly Dictionary<uint, Task<Bitmap?>> _pending = [];

    public ItemIconCache(Func<HttpClient> clientFactory, string dataDirectory)
    {
        _clientFactory = clientFactory;
        _directory = Path.Combine(dataDirectory, "icons");

        try
        {
            Directory.CreateDirectory(_directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A read-only data directory only costs the disk cache, not the feature.
        }

        string mapPath = Path.Combine(AppContext.BaseDirectory, "Data", "item-icons.json");

        if (!File.Exists(mapPath))
            return;

        try
        {
            Dictionary<string, string>? rows = JsonSerializer.Deserialize<Dictionary<string, string>>(
                File.ReadAllText(mapPath));

            if (rows is null)
                return;

            foreach ((string key, string path) in rows)
            {
                if (uint.TryParse(key, out uint itemId))
                    _paths[itemId] = path;
            }
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            // Without the map there are simply no icons.
        }
    }

    /// <summary>Null when the item has no icon or the download failed. Never throws.</summary>
    public Task<Bitmap?> GetAsync(uint itemId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_memory.TryGetValue(itemId, out Bitmap? cached))
                return Task.FromResult(cached);

            if (_pending.TryGetValue(itemId, out Task<Bitmap?>? running))
                return running;

            Task<Bitmap?> task = LoadAsync(itemId, ct);
            _pending[itemId] = task;
            return task;
        }
    }

    private async Task<Bitmap?> LoadAsync(uint itemId, CancellationToken ct)
    {
        try
        {
            string? local = Path.Combine(_directory, $"{itemId}.png");

            if (File.Exists(local))
            {
                Bitmap fromDisk = new(local);
                Remember(itemId, fromDisk);
                return fromDisk;
            }

            if (!_paths.TryGetValue(itemId, out string? asset))
                return Remember(itemId, null);

            using HttpClient client = _clientFactory();
            byte[] bytes = await client
                .GetByteArrayAsync($"{AssetBase}{asset}_hr1.tex&format=png", ct)
                .ConfigureAwait(false);

            using var stream = new MemoryStream(bytes);
            Bitmap bitmap = new(stream);

            try
            {
                await File.WriteAllBytesAsync(local, bytes, ct).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Cached in memory for this session; the next run retries the download.
            }

            Remember(itemId, bitmap);
            return bitmap;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Remember(itemId, null);
        }
        finally
        {
            lock (_gate)
                _pending.Remove(itemId);
        }
    }

    private Bitmap? Remember(uint itemId, Bitmap? bitmap)
    {
        lock (_gate)
            _memory[itemId] = bitmap;

        return bitmap;
    }
}
