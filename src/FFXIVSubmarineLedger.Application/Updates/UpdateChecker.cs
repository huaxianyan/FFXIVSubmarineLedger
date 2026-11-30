using System.Net.Http.Headers;
using System.Text.Json;
using FFXIVSubmarineLedger.Domain.Settings;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <summary>
/// 查 GitHub 上最新的正式版，跟当前版本比。
///
/// 只用公开 API、不要 token：未认证每小时 60 次，一天手动点几下完全够用。
/// 网络失败一律归为「检查失败」并把原因带回去，不抛异常——更新检查不该影响记账。
/// </summary>
public sealed class UpdateChecker(
    string repository,
    Func<ProxyMode, ProxyProtocol, string?, int, HttpClient> clientFactory)
{
    // 10 seconds with no answer counts as "network is down".
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public async Task<UpdateCheckResult> CheckAsync(
        Version current,
        ProxyMode proxyMode,
        ProxyProtocol proxyProtocol,
        string? proxyHost,
        int proxyPort,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(current);

        string url = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"https://api.github.com/repos/{repository}/releases/latest");

        try
        {
            using HttpClient client = clientFactory(proxyMode, proxyProtocol, proxyHost, proxyPort);
            client.Timeout = Timeout;
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FFXIVSubmarineLedger", AppVersion.Describe(current)));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            using HttpResponseMessage response = await client.GetAsync(url, ct).ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            // A repo with no stable release yet answers 404. Not an error — just "nothing newer".
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return UpdateCheckResult.UpToDate(current);

            if (!response.IsSuccessStatusCode)
                return UpdateCheckResult.HttpFailed(current, (int)response.StatusCode);

            ReleaseInfo? release = Parse(body);

            if (release is null)
                return UpdateCheckResult.BadResponse(current);

            return AppVersion.IsNewer(release.Version, current)
                ? UpdateCheckResult.Available(current, release)
                : UpdateCheckResult.UpToDate(current);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Offline, dead proxy and timeout all land here; to the user it is one thing: this check found nothing.
            return UpdateCheckResult.NetworkFailed(current, exception.Message);
        }
    }

    /// <summary>Parse a GitHub Release response; null when fields are missing or the version is unreadable.</summary>
    public static ReleaseInfo? Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
            return null;

        string? tag = root.TryGetProperty("tag_name", out JsonElement tagElement) ? tagElement.GetString() : null;
        if (tag is null || !AppVersion.TryParse(tag, out Version version))
            return null;

        string? htmlUrl = root.TryGetProperty("html_url", out JsonElement urlElement) ? urlElement.GetString() : null;
        if (string.IsNullOrWhiteSpace(htmlUrl))
            return null;

        DateTimeOffset? publishedAt = null;
        if (root.TryGetProperty("published_at", out JsonElement publishedElement)
            && publishedElement.ValueKind == JsonValueKind.String
            && publishedElement.TryGetDateTimeOffset(out DateTimeOffset parsed))
        {
            publishedAt = parsed;
        }

        (string? packageUrl, string? checksumUrl) = ParseAssets(root, version);

        return new ReleaseInfo(AppVersion.Describe(version), tag, htmlUrl, publishedAt, packageUrl, checksumUrl);
    }

    /// <summary>
    /// Pick the package and its checksum file from assets. Names must match exactly: if the
    /// release process renames artifacts, the outcome is "no auto-update" — never downloading
    /// something else.
    /// </summary>
    private static (string? PackageUrl, string? ChecksumUrl) ParseAssets(JsonElement root, Version version)
    {
        if (!root.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            return (null, null);

        string expected = UpdatePackage.ArchiveName(version);
        string? packageUrl = null;
        string? checksumUrl = null;

        foreach (JsonElement asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object)
                continue;

            string? name = asset.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString() : null;
            string? url = asset.TryGetProperty("browser_download_url", out JsonElement urlElement)
                ? urlElement.GetString()
                : null;

            if (name is null || url is null)
                continue;

            if (name.Equals(expected, StringComparison.Ordinal))
                packageUrl = url;
            else if (name.Equals(expected + ".sha256", StringComparison.Ordinal))
                checksumUrl = url;
        }

        // A half-published release (zip only) does not count as auto-updatable; manual download is safer.
        return packageUrl is not null && checksumUrl is not null ? (packageUrl, checksumUrl) : (null, null);
    }
}
