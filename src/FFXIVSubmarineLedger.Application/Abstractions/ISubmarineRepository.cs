using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Application.Abstractions;

public interface ISubmarineRepository
{
    Task<IReadOnlyList<Submarine>> ListAsync(Guid? characterId = null, CancellationToken ct = default);

    Task<Submarine?> FindByNameAsync(Guid characterId, string name, CancellationToken ct = default);

    Task AddAsync(Submarine submarine, CancellationToken ct = default);

    /// <summary>改已有那艘的名字（游戏里改过名之后同步过来）。</summary>
    Task UpdateAsync(Submarine submarine, CancellationToken ct = default);

    /// <summary>删掉一艘艇。调用方负责确认它下面没有记录。</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
