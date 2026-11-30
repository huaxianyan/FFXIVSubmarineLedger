using FFXIVSubmarineLedger.Application.Backup;

namespace FFXIVSubmarineLedger.Application.Abstractions;

/// <summary>
/// Backup read/write port. Export reads everything at once; import replaces the whole dataset
/// and must leave no half-written state on failure.
/// </summary>
public interface IBackupStore
{
    Task<BackupDocument> ExportAsync(CancellationToken ct = default);

    Task ImportAsync(BackupDocument document, CancellationToken ct = default);
}
