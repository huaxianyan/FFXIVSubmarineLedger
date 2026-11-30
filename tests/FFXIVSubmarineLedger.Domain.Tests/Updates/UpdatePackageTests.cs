using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using FFXIVSubmarineLedger.Application.Updates;

namespace FFXIVSubmarineLedger.Domain.Tests.Updates;

/// <summary>
/// Update download and extraction: checksum mismatch, bad package structure and path escapes
/// must all be rejected before anything touches disk. These checks are auto-update's only safety
/// boundary — one bad package through, and the install directory is ruined.
/// </summary>
public sealed class UpdatePackageTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "subledger-update-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task AcceptsAWellFormedPackage()
    {
        byte[] zip = BuildZip(
            (UpdatePackage.ExecutableName, Encoding.UTF8.GetBytes("exe")),
            (UpdatePackage.CoreAssemblyName, Encoding.UTF8.GetBytes("dll")),
            ("tessdata/jpn.traineddata", Encoding.UTF8.GetBytes("data")));

        PreparedUpdate update = await PrepareAsync(zip, Hash(zip));

        Assert.True(File.Exists(update.ExecutablePath));
        Assert.True(File.Exists(Path.Combine(update.PackageDirectory, "tessdata", "jpn.traineddata")));
        Assert.Equal("0.2.0", update.Version);
    }

    [Fact]
    public async Task RejectsAChecksumMismatch()
    {
        byte[] zip = BuildZip(
            (UpdatePackage.ExecutableName, Encoding.UTF8.GetBytes("exe")),
            (UpdatePackage.CoreAssemblyName, Encoding.UTF8.GetBytes("dll")));

        // The release page advertises a different hash: what we downloaded is not that package.
        await Assert.ThrowsAsync<InvalidDataException>(() => PrepareAsync(zip, new string('a', 64)));
    }

    [Fact]
    public async Task RejectsAPackageWithoutTheMainExecutable()
    {
        byte[] zip = BuildZip((UpdatePackage.CoreAssemblyName, Encoding.UTF8.GetBytes("dll")));

        await Assert.ThrowsAsync<InvalidDataException>(() => PrepareAsync(zip, Hash(zip)));
    }

    [Fact]
    public async Task RejectsAPathThatEscapesThePackage()
    {
        byte[] zip = BuildZip(
            (UpdatePackage.ExecutableName, Encoding.UTF8.GetBytes("exe")),
            (UpdatePackage.CoreAssemblyName, Encoding.UTF8.GetBytes("dll")),
            ("../evil.txt", Encoding.UTF8.GetBytes("nope")));

        await Assert.ThrowsAsync<InvalidDataException>(() => PrepareAsync(zip, Hash(zip)));
    }

    [Fact]
    public async Task RejectsAnAbsolutePathInThePackage()
    {
        byte[] zip = BuildZip(
            (UpdatePackage.ExecutableName, Encoding.UTF8.GetBytes("exe")),
            (UpdatePackage.CoreAssemblyName, Encoding.UTF8.GetBytes("dll")),
            ("C:/Windows/evil.txt", Encoding.UTF8.GetBytes("nope")));

        await Assert.ThrowsAsync<InvalidDataException>(() => PrepareAsync(zip, Hash(zip)));
    }

    [Fact]
    public async Task AcceptsAChecksumFileThatNamesTheAlgorithm()
    {
        byte[] zip = BuildZip(
            (UpdatePackage.ExecutableName, Encoding.UTF8.GetBytes("exe")),
            (UpdatePackage.CoreAssemblyName, Encoding.UTF8.GetBytes("dll")));

        // "SHA-256  <hash>  <filename>": the early release script wrote this form; the first token is not the hash.
        using HttpClient client = new(new FakeHandler(zip, Hash(zip), prefix: "SHA-256  "));
        ReleaseInfo release = new("0.2.0", "v0.2.0", "https://example.invalid", null,
            "https://example.invalid/pkg.zip", "https://example.invalid/pkg.zip.sha256");

        PreparedUpdate update = await UpdatePackage.PrepareAsync(
            client,
            release,
            Path.Combine(_directory, Guid.NewGuid().ToString("N")));

        Assert.True(File.Exists(update.ExecutablePath));
    }

    [Fact]
    public void ReadsAssetsFromAReleasePayload()
    {
        string json = """
        {
          "tag_name": "v0.2.0",
          "html_url": "https://github.com/huaxianyan/FFXIVSubmarineLedger/releases/tag/v0.2.0",
          "assets": [
            { "name": "FFXIVSubmarineLedger-0.2.0.zip", "browser_download_url": "https://example.invalid/pkg.zip" },
            { "name": "FFXIVSubmarineLedger-0.2.0.zip.sha256", "browser_download_url": "https://example.invalid/pkg.zip.sha256" }
          ]
        }
        """;

        ReleaseInfo? release = UpdateChecker.Parse(json);

        Assert.NotNull(release);
        Assert.True(release!.CanUpdate);
        Assert.Equal("https://example.invalid/pkg.zip", release.PackageUrl);
        Assert.Equal("https://example.invalid/pkg.zip.sha256", release.ChecksumUrl);
    }

    [Fact]
    public void DoesNotOfferUpdateWhenOnlyTheArchiveIsPublished()
    {
        string json = """
        {
          "tag_name": "v0.2.0",
          "html_url": "https://example.invalid/tag",
          "assets": [
            { "name": "FFXIVSubmarineLedger-0.2.0.zip", "browser_download_url": "https://example.invalid/pkg.zip" }
          ]
        }
        """;

        ReleaseInfo? release = UpdateChecker.Parse(json);

        Assert.NotNull(release);
        Assert.False(release!.CanUpdate);
    }

    private async Task<PreparedUpdate> PrepareAsync(byte[] zip, string checksum)
    {
        using HttpClient client = new(new FakeHandler(zip, checksum));
        ReleaseInfo release = new("0.2.0", "v0.2.0", "https://example.invalid", null,
            "https://example.invalid/pkg.zip", "https://example.invalid/pkg.zip.sha256");

        return await UpdatePackage.PrepareAsync(client, release, Path.Combine(_directory, Guid.NewGuid().ToString("N")));
    }

    private static string Hash(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static byte[] BuildZip(params (string Name, byte[] Content)[] entries)
    {
        using MemoryStream stream = new();
        using (ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, byte[] content) in entries)
            {
                ZipArchiveEntry entry = archive.CreateEntry(name);
                using Stream target = entry.Open();
                target.Write(content);
            }
        }

        return stream.ToArray();
    }

    /// <summary>Answer by URL: checksum files as text, everything else as the update package.</summary>
    private sealed class FakeHandler(byte[] zip, string checksum, string prefix = "") : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;

            HttpResponseMessage response = url.EndsWith(".sha256", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        $"{prefix}{checksum}  {UpdatePackage.ArchiveName(new Version(0, 2, 0))}\n",
                        Encoding.UTF8,
                        "text/plain"),
                }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) };

            return Task.FromResult(response);
        }
    }
}
