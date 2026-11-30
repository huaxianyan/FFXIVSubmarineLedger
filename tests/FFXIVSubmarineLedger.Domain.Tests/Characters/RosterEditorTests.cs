using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Domain.Tests.Characters;

/// <summary>
/// 角色卡整张保存：角色名、服务器、名下每艘艇的名字一起校验一起写。
/// 分两次存最容易存半张——所以要先证「有一处不合法时一个字节都没写」。
/// </summary>
public sealed class RosterEditorTests
{
    [Fact]
    public async Task SavesTheCharacterAndEverySubmarineTogether()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        Submarine first = submarines.Add(character.Id, "Blackberry");
        Submarine second = submarines.Add(character.Id, "Blueberry");
        RosterEditor editor = Editor(characters, submarines);

        await editor.SaveAsync(
            character.Id,
            "Tilina Branford",
            "Garuda",
            [new RosterSubmarine(first.Id, "Strawberry"), new RosterSubmarine(second.Id, "Cranberry")]);

        Assert.Equal("Tilina Branford", characters.Items.Single().Name);
        Assert.Equal("Garuda", characters.Items.Single().World);
        Assert.Equal(["Cranberry", "Strawberry"], submarines.Items.Select(x => x.Name).Order());
        Assert.Equal(1, characters.Updates);
        Assert.Equal(2, submarines.Renames);
    }

    [Fact]
    public async Task WritesNothingWhenOneSubmarineNameIsRejected()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        Submarine first = submarines.Add(character.Id, "Blackberry");
        Submarine second = submarines.Add(character.Id, "Blueberry");
        RosterEditor editor = Editor(characters, submarines);

        // 两艘写成一个名字：整张卡退回去，角色名和第一艘艇名都不能已经写进去。
        await Assert.ThrowsAsync<ValidationException>(() => editor.SaveAsync(
            character.Id,
            "Tilina Branford",
            "Titan",
            [new RosterSubmarine(first.Id, "Same"), new RosterSubmarine(second.Id, "Same")]));

        Assert.Equal("Tiina Branford", characters.Items.Single().Name);
        Assert.Equal(0, characters.Updates);
        Assert.Equal(0, submarines.Updates);
        Assert.Equal("Blackberry", submarines.Items.Single(x => x.Id == first.Id).Name);
    }

    [Fact]
    public async Task WritesNothingWhenTheCharacterNameIsTaken()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character mine = characters.Add("Tiina Branford", "Titan");
        characters.Add("Tiina Alt", "Titan");
        Submarine submarine = submarines.Add(mine.Id, "Blackberry");
        RosterEditor editor = Editor(characters, submarines);

        await Assert.ThrowsAsync<ValidationException>(() => editor.SaveAsync(
            mine.Id,
            "Tiina Alt",
            "Titan",
            [new RosterSubmarine(submarine.Id, "Strawberry")]));

        Assert.Equal(0, characters.Updates);
        Assert.Equal(0, submarines.Updates);
    }

    [Fact]
    public async Task BlankNameCountsAsRemoval()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        Submarine submarine = submarines.Add(character.Id, "Blackberry");

        // 空白字符串跟清空等价：都是「这艘不要了」。
        await Editor(characters, submarines).SaveAsync(
            character.Id,
            "Tiina Branford",
            "Titan",
            [new RosterSubmarine(submarine.Id, "  ")]);

        Assert.Empty(submarines.Items);
    }

    [Fact]
    public async Task CreatesTheSubmarinesTypedIntoTheEmptySlots()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        Submarine blackberry = submarines.Add(character.Id, "Blackberry");
        RosterEditor editor = Editor(characters, submarines);

        await editor.SaveAsync(
            character.Id,
            "Tiina Branford",
            "Titan",
            [
                new RosterSubmarine(blackberry.Id, "Blackberry"),
                new RosterSubmarine(null, "Blueberry"),
                new RosterSubmarine(null, "  "),
                new RosterSubmarine(null, "Strawberry"),
            ]);

        Assert.Equal(
            ["Blackberry", "Blueberry", "Strawberry"],
            submarines.Items.Select(x => x.Name).Order(StringComparer.Ordinal));
        Assert.All(submarines.Items, x => Assert.Equal(character.Id, x.CharacterId));
    }

    [Fact]
    public async Task CreatesTheCharacterWithItsSubmarineNames()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        RosterEditor editor = Editor(characters, submarines);

        Character created = await editor.AddAsync(
            "Tiina Branford",
            "Titan",
            ["Blackberry", "", "Blueberry", "  "]);

        Assert.Single(characters.Items);
        Assert.Equal(
            ["Blackberry", "Blueberry"],
            submarines.Items.Where(x => x.CharacterId == created.Id).Select(x => x.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TreatsLetterCaseAndSpacesAsTheSameName()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        Submarine blackberry = submarines.Add(character.Id, "Blackberry");
        RosterEditor editor = Editor(characters, submarines);

        // 玩家手填不会照抄游戏里的写法：大小写、空格不同都还是同一个名字。
        foreach (string same in new[] { "blackberry", "Black berry", "BLACKBERRY" })
        {
            await Assert.ThrowsAsync<ValidationException>(() => editor.SaveAsync(
                character.Id,
                "Tiina Branford",
                "Titan",
                [new RosterSubmarine(blackberry.Id, "Blackberry"), new RosterSubmarine(null, same)]));
        }
    }

    [Fact]
    public async Task TreatsLetterCaseAsTheSameCharacter()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        characters.Add("Tiina Branford", "Titan");
        RosterEditor editor = Editor(characters, submarines);

        await Assert.ThrowsAsync<ValidationException>(() => editor.AddAsync("tiina branford", "titan", []));
        await Assert.ThrowsAsync<ValidationException>(() => editor.AddAsync("TIINA BRANFORD", "TITAN", []));
    }

    [Fact]
    public async Task RefusesToCreateTwoSubmarinesWithTheSameName()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        RosterEditor editor = Editor(characters, submarines);

        await Assert.ThrowsAsync<ValidationException>(() => editor.AddAsync(
            "Tiina Branford",
            "Titan",
            ["Blackberry", "Blackberry"]));

        Assert.Empty(characters.Items);
        Assert.Empty(submarines.Items);
    }

    [Fact]
    public async Task KeepsTheSubmarineIdSoHistoryFollowsTheRename()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        Submarine submarine = submarines.Add(character.Id, "Blackberry");
        RosterEditor editor = Editor(characters, submarines);

        await editor.SaveAsync(
            character.Id,
            "Tiina Branford",
            "Titan",
            [new RosterSubmarine(submarine.Id, "Strawberry")]);

        // 名字换了，ID 没换：历史记录还挂在同一艘艇上。
        Assert.Contains(submarines.Items, x => x.Id == submarine.Id && x.Name == "Strawberry");
    }

    [Fact]
    public async Task SwappingTwoSubmarineNamesGoesThroughAsOneBatch()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Chocobo");
        Submarine strawberry = submarines.Add(character.Id, "Strawberry");
        Submarine blackberry = submarines.Add(character.Id, "Blackberry");

        await Editor(characters, submarines).SaveAsync(
            character.Id,
            "Tiina Branford",
            "Chocobo",
            [new RosterSubmarine(strawberry.Id, "Blackberry"), new RosterSubmarine(blackberry.Id, "Strawberry")]);

        Assert.Equal("Blackberry", submarines.Items.Single(x => x.Id == strawberry.Id).Name);
        Assert.Equal("Strawberry", submarines.Items.Single(x => x.Id == blackberry.Id).Name);
        Assert.Equal(2, submarines.Renames);
    }

    [Fact]
    public async Task ClearingAnExistingNameRemovesThatSubmarine()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Chocobo");
        Submarine kept = submarines.Add(character.Id, "Blackberry");
        Submarine removed = submarines.Add(character.Id, "Submarine-1");

        await Editor(characters, submarines).SaveAsync(
            character.Id,
            "Tiina Branford",
            "Chocobo",
            [new RosterSubmarine(kept.Id, "Blackberry"), new RosterSubmarine(removed.Id, string.Empty)]);

        Assert.DoesNotContain(submarines.Items, x => x.Id == removed.Id);
        Assert.Contains(submarines.Items, x => x.Id == kept.Id);
    }

    [Fact]
    public async Task RefusesToRemoveASubmarineThatStillHasRecords()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        FakeLootRecords records = new();
        Character character = characters.Add("Tiina Branford", "Chocobo");
        Submarine kept = submarines.Add(character.Id, "Submarine-1");
        Submarine busy = submarines.Add(character.Id, "Submarine-2");
        records.Counts[busy.Id] = 3;

        // 删了会留下指向不存在艇的记录，统计里就成了孤儿。
        await Assert.ThrowsAsync<ValidationException>(() => Editor(characters, submarines, records).SaveAsync(
            character.Id,
            "Tiina Branford",
            "Chocobo",
            [new RosterSubmarine(kept.Id, "Submarine-1"), new RosterSubmarine(busy.Id, string.Empty)]));

        Assert.Contains(submarines.Items, x => x.Id == busy.Id);
    }

    private sealed class FakeCharacters : ICharacterRepository
    {
        public List<Character> Items { get; } = [];

        public int Updates { get; private set; }

        public Character Add(string name, string world)
        {
            Character character = new() { Name = name, World = world };
            Items.Add(character);
            return character;
        }

        public Task<IReadOnlyList<Character>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Character>>([.. Items]);

        public Task<Character?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.Id == id));

        public Task AddAsync(Character character, CancellationToken ct = default)
        {
            Items.Add(character);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Character character, CancellationToken ct = default)
        {
            Updates++;
            return Task.CompletedTask;
        }

        /// <summary>SaveRosterAsync 的 fake 用：角色行随整卡事务一起写。</summary>
        public void MarkUpdated() => Updates++;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeSubmarines : ISubmarineRepository
    {
        public List<Submarine> Items { get; } = [];

        /// <summary>整卡保存时要把角色行的变更落回这里（Editor 帮手负责接上）。</summary>
        public FakeCharacters? Characters { get; set; }

        public int Updates { get; private set; }

        public int Renames { get; private set; }

        public int Orders { get; private set; }

        public Submarine Add(Guid characterId, string name)
        {
            Submarine submarine = new() { CharacterId = characterId, Name = name };
            Items.Add(submarine);
            return submarine;
        }

        public Task<IReadOnlyList<Submarine>> ListAsync(Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Submarine>>(
                [.. Items.Where(x => characterId is null || x.CharacterId == characterId)]);

        public Task<Submarine?> FindByNameAsync(Guid characterId, string name, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.CharacterId == characterId && x.Name == name));

        public Task AddAsync(Submarine submarine, CancellationToken ct = default)
        {
            Items.Add(submarine);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Submarine submarine, CancellationToken ct = default)
        {
            Updates++;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Guid id, CancellationToken ct = default)
        {
            Items.RemoveAll(x => x.Id == id);
            return Task.CompletedTask;
        }

        /// <summary>
        /// 内存里没有唯一索引，但为了跟真库行为一致，先全部挪到临时名再写最终名：
        /// 「互换名字」的测试才真的在验批量语义，而不是碰巧能过。
        /// </summary>
        public Task SaveOrderAsync(IReadOnlyList<Guid> orderedIds, CancellationToken ct = default)
        {
            for (int index = 0; index < orderedIds.Count; index++)
            {
                Submarine? submarine = Items.FirstOrDefault(x => x.Id == orderedIds[index]);
                if (submarine is not null)
                    submarine.SortOrder = index;
            }

            Orders++;
            return Task.CompletedTask;
        }

        public Task RenameAsync(IReadOnlyList<SubmarineRename> renames, CancellationToken ct = default)
        {
            foreach (SubmarineRename rename in renames)
            {
                Submarine? submarine = Items.FirstOrDefault(x => x.Id == rename.Id);
                Assert.NotNull(submarine);
                submarine!.Name = "__tmp-" + rename.Id.ToString("N");
            }

            foreach (SubmarineRename rename in renames)
                Items.First(x => x.Id == rename.Id).Name = rename.Name;

            Renames += renames.Count;
            return Task.CompletedTask;
        }

        /// <summary>
        /// 跟真库同一个写序：删 -> 先挪临时名 -> 落最终名 -> 建，角色行一起写。
        /// 抛异常时模拟回滚，把已经动的部分还原——这样「存半张」的回归测试才有意义。
        /// </summary>
        public Task SaveRosterAsync(
            Character character,
            bool updateCharacter,
            IReadOnlyList<Guid> deletions,
            IReadOnlyList<SubmarineRename> renames,
            IReadOnlyList<Submarine> additions,
            CancellationToken ct = default)
        {
            List<Submarine> removed = [];
            Dictionary<Guid, string> oldNames = [];
            List<Submarine> added = [];

            try
            {
                foreach (Guid id in deletions)
                {
                    Submarine? submarine = Items.FirstOrDefault(x => x.Id == id);
                    if (submarine is null)
                        continue;

                    Items.Remove(submarine);
                    removed.Add(submarine);
                }

                foreach (SubmarineRename rename in renames)
                {
                    Submarine? submarine = Items.FirstOrDefault(x => x.Id == rename.Id);
                    Assert.NotNull(submarine);
                    submarine!.Name = "__tmp-" + rename.Id.ToString("N");
                }

                foreach (SubmarineRename rename in renames)
                {
                    Submarine submarine = Items.First(x => x.Id == rename.Id);
                    oldNames[submarine.Id] = submarine.Name;
                    submarine.Name = rename.Name;
                }

                foreach (Submarine addition in additions)
                {
                    added.Add(addition);
                    Items.Add(addition);
                }

                if (updateCharacter)
                {
                    Character? stored = Characters?.Items.FirstOrDefault(x => x.Id == character.Id)
                        ?? throw new InvalidOperationException("fake 里找不到这个角色");
                    stored.Name = character.Name;
                    stored.World = character.World;
                    Characters!.MarkUpdated();
                }

                Renames += renames.Count;
                return Task.CompletedTask;
            }
            catch (Exception)
            {
                foreach (Submarine submarine in removed)
                    Items.Add(submarine);
                foreach (Submarine submarine in added)
                    Items.Remove(submarine);
                foreach ((Guid id, string name) in oldNames)
                    Items.First(x => x.Id == id).Name = name;

                throw;
            }
        }
    }

    /// <summary>只有「这艘艇下面有几笔记录」会影响删除判定，其余方法用不到。</summary>
    private sealed class FakeLootRecords : ILootRecordRepository
    {
        public Dictionary<Guid, int> Counts { get; } = [];

        public Task<IReadOnlyList<LootRecord>> ListAsync(
            DateOnly? from = null, DateOnly? to = null, Guid? characterId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LootRecord>>([]);

        public Task<LootRecord?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<LootRecord?>(null);

        public Task AddAsync(LootRecord record, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddRangeAsync(IReadOnlyList<LootRecord> records, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;

        public Task<int> CountByCharacterAsync(Guid characterId, CancellationToken ct = default) => Task.FromResult(0);

        public Task<int> CountBySubmarineAsync(Guid submarineId, CancellationToken ct = default) =>
            Task.FromResult(Counts.GetValueOrDefault(submarineId));
    }

    private static RosterEditor Editor(FakeCharacters characters, FakeSubmarines submarines) =>
        Editor(characters, submarines, new FakeLootRecords());

    private static RosterEditor Editor(
        FakeCharacters characters,
        FakeSubmarines submarines,
        FakeLootRecords lootRecords)
    {
        submarines.Characters = characters;
        return new(characters, submarines, lootRecords);
    }
}
