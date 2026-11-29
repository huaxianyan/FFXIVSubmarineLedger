using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Names;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Application.Characters;

/// <summary>一次保存里的一艘艇。<paramref name="Id"/> 为空表示这艘是新填的，还没有落库。</summary>
public sealed record RosterSubmarine(Guid? Id, string Name);

/// <summary>
/// 角色卡整张保存：角色名、服务器、每艘艇的名字**一起校验、一起写入**。
///
/// 分两次存（先存角色再逐艘存艇）很容易存半张：改到第三艘时撞名报错，前两艘已经写进去了，
/// 剩下那艘没人管。所以先把所有名字检查完，再动第一个字节。
///
/// 艇名允许手工填：玩家在游戏里给艇起了名，先登记过名字，之后日志读到就能对上，
/// 不用等第一次收艇才凭空冒出一艘。没名字的空位直接跳过，不当成错误。
/// </summary>
public sealed class RosterEditor(
    ICharacterRepository characters,
    ISubmarineRepository submarines,
    ILootRecordRepository lootRecords)
{
    /// <summary>新建一个角色，顺带把他名下的艇名一起登记。空着的艇名跳过。</summary>
    public async Task<Character> AddAsync(
        string name,
        string world,
        IReadOnlyList<string> submarineNames,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(submarineNames);

        name = name?.Trim() ?? string.Empty;
        world = world?.Trim() ?? string.Empty;

        if (name.Length == 0)
            throw new ValidationException(Loc.Get("validation.nameRequired"));

        IReadOnlyList<Character> all = await characters.ListAsync(ct).ConfigureAwait(false);
        if (all.Any(x => SameName(x.Name, name) && SameName(x.World, world)))
            throw new ValidationException(Loc.Format("validation.duplicate", name));

        string[] taken = CheckSubmarineNames(submarineNames);

        Character character = new() { Name = name, World = world };
        await characters.AddAsync(character, ct).ConfigureAwait(false);

        foreach (string submarineName in taken)
            await submarines.AddAsync(new Submarine { CharacterId = character.Id, Name = submarineName }, ct)
                .ConfigureAwait(false);

        return character;
    }

    /// <param name="characterId">正在编辑的角色。</param>
    /// <param name="name">角色名。</param>
    /// <param name="world">服务器，可空。</param>
    /// <param name="roster">这个角色名下的艇：已有的带 ID，新填的 ID 为空。</param>
    public async Task SaveAsync(
        Guid characterId,
        string name,
        string world,
        IReadOnlyList<RosterSubmarine> roster,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(roster);

        name = name?.Trim() ?? string.Empty;
        world = world?.Trim() ?? string.Empty;

        if (name.Length == 0)
            throw new ValidationException(Loc.Get("validation.nameRequired"));

        IReadOnlyList<Character> all = await characters.ListAsync(ct).ConfigureAwait(false);
        Character target = all.FirstOrDefault(x => x.Id == characterId)
            ?? throw new ValidationException(Loc.Get("validation.characterMissing"));

        // 同名同服的两个角色会让归属解析变成「分不清」，必须在写库前挡住。
        if (all.Any(x => x.Id != characterId && SameName(x.Name, name) && SameName(x.World, world)))
            throw new ValidationException(Loc.Format("validation.duplicate", name));

        IReadOnlyList<Submarine> existing = await submarines.ListAsync(characterId, ct).ConfigureAwait(false);

        List<Submarine> removals = [];

        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is not { } id)
                continue;

            // 新填的艇身份是靠名字，名字必须真的属于这个角色。
            Submarine submarine = existing.FirstOrDefault(x => x.Id == id)
                ?? throw new ValidationException(Loc.Get("validation.submarineMissing"));

            // 已有艇的名字清空就是删掉这艘艇：登记错了名字、或者自动收艇多建出来的，
            // 只能靠这里清理。删之前要确认它下面没有记录，否则统计里会留下孤儿记录。
            if ((item.Name?.Trim() ?? string.Empty).Length == 0)
                removals.Add(submarine);
        }

        foreach (Submarine removal in removals)
        {
            int count = await lootRecords.CountBySubmarineAsync(removal.Id, ct).ConfigureAwait(false);
            if (count > 0)
            {
                throw new ValidationException(
                    Loc.Format("validation.submarineHasRecords", removal.Name, count));
            }
        }

        CheckSubmarineNames([.. roster.Select(x => x.Name)]);

        // 防御界面传了不完整的列表：新填的名字不能撞上没出现在卡上的已有艇。
        HashSet<Guid> listed = [.. roster.Where(x => x.Id is not null).Select(x => x.Id!.Value)];
        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is not null)
                continue;

            if (existing.Any(x => !listed.Contains(x.Id) && SameName(x.Name, item.Name)))
                throw new ValidationException(Loc.Format("validation.submarineDuplicate", item.Name.Trim()));
        }

        HashSet<Guid> removed = [.. removals.Select(x => x.Id)];

        Dictionary<Guid, string> renames = [];
        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is { } id && !removed.Contains(id))
                renames[id] = item.Name.Trim();
        }

        // 校验全过了才开始写。
        if (!string.Equals(target.Name, name, StringComparison.Ordinal)
            || !string.Equals(target.World, world, StringComparison.Ordinal))
        {
            target.Name = name;
            target.World = world;
            await characters.UpdateAsync(target, ct).ConfigureAwait(false);
        }

        // 先删再改再建：删掉的位置空出来，同一次保存里填的新名字不会撞上它。
        foreach (Submarine removal in removals)
            await submarines.DeleteAsync(removal.Id, ct).ConfigureAwait(false);

        // 改名攒成一批写：两艘互换名字时逐条改会撞唯一索引。
        List<SubmarineRename> pending = [];
        foreach (Submarine submarine in existing)
        {
            if (removed.Contains(submarine.Id))
                continue;

            if (!renames.TryGetValue(submarine.Id, out string? next)
                || string.Equals(next, submarine.Name, StringComparison.Ordinal))
                continue;

            pending.Add(new SubmarineRename(submarine.Id, next));
        }

        if (pending.Count > 0)
            await submarines.RenameAsync(pending, ct).ConfigureAwait(false);

        // 只建卡上新填的那些；已有艇可能在同一次保存里改了名，不能按名字去重判断。
        foreach (RosterSubmarine item in roster)
        {
            if (item.Id is not null)
                continue;

            string submarineName = item.Name.Trim();
            if (submarineName.Length == 0)
                continue;

            await submarines.AddAsync(new Submarine { CharacterId = characterId, Name = submarineName }, ct)
                .ConfigureAwait(false);
        }
    }

    /// <summary>名字是否同一个：与归属解析同一个口径（去空格、不分大小写）。</summary>
    private static bool SameName(string left, string right) =>
        string.Equals(NameMatcher.NormalizeKey(left), NameMatcher.NormalizeKey(right), StringComparison.Ordinal);

    /// <summary>
    /// 检查一批艇名：空着的跳过（还没起名），有名字的必须互不重复。
    /// 返回去空白后的名字，保持原来的顺序。
    /// </summary>
    private static string[] CheckSubmarineNames(IReadOnlyList<string> names)
    {
        List<string> result = [];
        HashSet<string> seen = new(StringComparer.Ordinal);   // 存的已经是规范化后的键

        foreach (string raw in names)
        {
            string submarineName = raw?.Trim() ?? string.Empty;
            if (submarineName.Length == 0)
                continue;

            if (!seen.Add(NameMatcher.NormalizeKey(submarineName)))
                throw new ValidationException(Loc.Format("validation.submarineDuplicate", submarineName));

            result.Add(submarineName);
        }

        return [.. result];
    }
}
