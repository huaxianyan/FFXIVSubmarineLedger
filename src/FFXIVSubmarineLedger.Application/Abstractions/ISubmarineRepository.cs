using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Application.Abstractions;

public interface ISubmarineRepository
{
    Task<IReadOnlyList<Submarine>> ListAsync(Guid? characterId = null, CancellationToken ct = default);

    Task<Submarine?> FindByNameAsync(Guid characterId, string name, CancellationToken ct = default);

    Task AddAsync(Submarine submarine, CancellationToken ct = default);

    /// <summary>改已有那艘的名字（游戏里改过名之后同步过来）。</summary>
    Task UpdateAsync(Submarine submarine, CancellationToken ct = default);

    /// <summary>按给定的顺序重排（下标就是新的显示顺序）。</summary>
    Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default);

    /// <summary>
    /// 角色卡整张保存：角色行 + 删艇 + 改名 + 建艇，全部收进一个事务。
    /// 拆成多次写的话，中途失败（另一个进程占库超时最常见）会存半张卡。
    /// </summary>
    /// <param name="character">要写的角色行。<paramref name="updateCharacter" /> 为 false 时角色行不动。</param>
    Task SaveRosterAsync(
        Character character,
        bool updateCharacter,
        IReadOnlyList<Guid> deletions,
        IReadOnlyList<SubmarineRename> renames,
        IReadOnlyList<Submarine> additions,
        CancellationToken ct = default);

    /// <summary>
    /// 一次改多艘艇的名字，要么全成要么全不改。
    /// 两艘互换名字必须走这里：逐条改的话，第一条就把名字改成了另一艘还占着的，
    /// 唯一索引（角色 + 艇名）立刻报 UNIQUE constraint failed。
    /// </summary>
    Task RenameAsync(IReadOnlyList<SubmarineRename> renames, CancellationToken ct = default);

    /// <summary>删掉一艘艇。调用方负责确认它下面没有记录。</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
