using System.Text.Json;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Updates;
using FFXIVSubmarineLedger.Domain.Settings;
using Microsoft.Data.Sqlite;

namespace FFXIVSubmarineLedger.Infrastructure.Persistence;

/// <summary>Settings are one JSON row, so adding a setting never changes the schema.</summary>
public sealed class SqliteSettingsStore(SqliteDatabase database) : ISettingsStore
{
    private const string SettingsKey = "app";

    public Task<AppSettings> LoadAsync(CancellationToken ct = default)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM settings WHERE key = $key;";
        command.Parameters.AddWithValue("$key", SettingsKey);

        object? value = command.ExecuteScalar();
        if (value is not string json || json.Length == 0)
            return Task.FromResult(new AppSettings());

        AppSettings settings;
        try
        {
            settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch (JsonException)
        {
            // Broken settings must not take the ledger down. Startup reads this synchronously, so
            // throwing would only surface as "the program failed to start".
            return Task.FromResult(new AppSettings());
        }

        try
        {
            return Task.FromResult(MigrateLegacyProxyUrl(settings, json));
        }
        catch (JsonException)
        {
            return Task.FromResult(settings);
        }
    }

    /// <summary>
    /// Older versions stored the proxy as one URL string (<c>ProxyUrl</c>); now it is
    /// protocol/host/port. Without carrying the old value over, the proxy silently dies
    /// after an upgrade and the user only sees "update check failed".
    /// </summary>
    private static AppSettings MigrateLegacyProxyUrl(AppSettings settings, string json)
    {
        if (settings.ProxyHost.Length > 0)
            return settings;

        using JsonDocument document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("ProxyUrl", out JsonElement legacy))
            return settings;

        if (legacy.ValueKind != JsonValueKind.String
            || legacy.GetString() is not { Length: > 0 } url
            || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return settings;
        }

        settings.ProxyProtocol = uri.Scheme.ToLowerInvariant() switch
        {
            "socks5" => ProxyProtocol.Socks5,
            "socks4" => ProxyProtocol.Socks4,
            "socks4a" => ProxyProtocol.Socks4a,
            _ => ProxyProtocol.Http,
        };

        settings.ProxyHost = uri.Host;
        settings.ProxyPort = uri.IsDefaultPort ? ProxySelector.DefaultPort(settings.ProxyProtocol) : uri.Port;
        return settings;
    }

    public Task SaveAsync(AppSettings settings, CancellationToken ct = default)
    {
        string json = JsonSerializer.Serialize(settings);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO settings (key, value) VALUES ($key, $value)
            ON CONFLICT (key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$key", SettingsKey);
        command.Parameters.AddWithValue("$value", json);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }
}
