using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Application.Abstractions;

public interface ILootRecordRepository
{
    Task<IReadOnlyList<LootRecord>> ListAsync(
        DateOnly? from = null,
        DateOnly? to = null,
        Guid? characterId = null,
        CancellationToken ct = default);

    Task<LootRecord?> FindAsync(Guid id, CancellationToken ct = default);

    Task AddAsync(LootRecord record, CancellationToken ct = default);

    /// <summary>
    /// 一次写入多笔，**要么全进去要么一笔都不进**。
    /// 一次收艇按「角色 + 艇」会拆成好几笔，逐笔提交时中途失败会留下半批，
    /// 用户看着「写账失败」却已经有几笔进了账，之后对不上的时候最难查。
    /// </summary>
    Task AddRangeAsync(IReadOnlyList<LootRecord> records, CancellationToken ct = default);

    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>这艘艇下面有多少笔记录。删艇之前要先看这个，否则会留下指向不存在艇的记录。</summary>
    Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default);

    /// <summary>这个角色名下的收益记录数。删除确认时要让用户知道会带走多少东西。</summary>
    Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default);
}
