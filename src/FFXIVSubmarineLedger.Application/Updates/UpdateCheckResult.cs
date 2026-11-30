namespace FFXIVSubmarineLedger.Application.Updates;

/// <summary>The useful fields of a GitHub Release.</summary>
/// <param name="Version">Version without the "v" prefix, e.g. 0.2.0.</param>
/// <param name="TagName">Raw tag, e.g. v0.2.0.</param>
/// <param name="HtmlUrl">Release page; the "open release page" button goes here.</param>
/// <param name="PublishedAt">Publish time, null when absent.</param>
/// <param name="PackageUrl">Update package (zip) URL; null when this release ships none.</param>
/// <param name="ChecksumUrl">Checksum file URL; null when this release ships none.</param>
public sealed record ReleaseInfo(
    string Version,
    string TagName,
    string HtmlUrl,
    DateTimeOffset? PublishedAt,
    string? PackageUrl = null,
    string? ChecksumUrl = null)
{
    /// <summary>Auto-update possible: package and checksum both present.</summary>
    public bool CanUpdate => PackageUrl is not null && ChecksumUrl is not null;
}

public enum UpdateStatus
{
    /// <summary>Already up to date (including "no release ever published").</summary>
    UpToDate,

    /// <summary>A newer version exists.</summary>
    Available,

    /// <summary>Check failed; see <see cref="UpdateCheckResult.Failure" /> for the reason.</summary>
    Failed,
}

/// <summary>Why the check failed. The UI picks wording from it; raw exceptions are never shown.</summary>
public enum UpdateFailure
{
    /// <summary>No failure.</summary>
    None,

    /// <summary>Could not connect: offline, proxy dead, timeout.</summary>
    Network,

    /// <summary>GitHub answered with a non-2xx status.</summary>
    HttpStatus,

    /// <summary>Got a response but it is unreadable (no version number and so on).</summary>
    BadResponse,
}

/// <summary>The outcome of one update check.</summary>
public sealed record UpdateCheckResult(
    UpdateStatus Status,
    Version Current,
    ReleaseInfo? Release = null,
    UpdateFailure Failure = UpdateFailure.None,
    int? HttpStatus = null,
    string? Detail = null)
{
    public static UpdateCheckResult UpToDate(Version current) => new(UpdateStatus.UpToDate, current);

    public static UpdateCheckResult Available(Version current, ReleaseInfo release) =>
        new(UpdateStatus.Available, current, release);

    public static UpdateCheckResult NetworkFailed(Version current, string detail) =>
        new(UpdateStatus.Failed, current, Failure: UpdateFailure.Network, Detail: detail);

    public static UpdateCheckResult HttpFailed(Version current, int status) =>
        new(UpdateStatus.Failed, current, Failure: UpdateFailure.HttpStatus, HttpStatus: status);

    public static UpdateCheckResult BadResponse(Version current) =>
        new(UpdateStatus.Failed, current, Failure: UpdateFailure.BadResponse);
}
