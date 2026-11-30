namespace FFXIVSubmarineLedger.Domain.Characters;

/// <summary>
/// Rename a submarine to this name. Batch renames are committed together so no
/// half-renamed state hits the unique index (swapping names of two submarines).
/// </summary>
public sealed record SubmarineRename(Guid Id, string Name);
