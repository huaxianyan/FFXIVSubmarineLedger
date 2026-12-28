using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Domain.Tests.Characters;

/// <summary>
/// Whole-roster save: name, world and every submarine name validated and written together.
/// Split saves leave half a card — so first prove "one invalid name means zero bytes written".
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
            [new RosterSubmarine(first.Id, "Strawberry"), new RosterSubmarine(second.Id, "Cranberry")], CharacterProfile.Empty);

        Assert.Equal("Tilina Branford", characters.Items.Single().Name);
        Assert.Equal("Garuda", characters.Items.Single().World);
        Assert.Equal(["Cranberry", "Strawberry"], submarines.Items.Select(x => x.Name).Order());
        Assert.Equal(1, characters.Updates);
        Assert.Equal(2, submarines.Renames);
    }

    [Fact]
    public async Task SavesTheOptionalProfileDetailsTrimmed()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        RosterEditor editor = Editor(characters, submarines);

        await editor.SaveAsync(
            character.Id,
            "Tiina Branford",
            "Titan",
            [],
            new CharacterProfile(" 拂晓 ", " 海边小屋 ", HouseDistricts.Mist, 12, 24,
                " 海雾公寓 ", HouseDistricts.Mist, 12, 34, " OOPS "));

        Character saved = characters.Items.Single();
        Assert.Equal("拂晓", saved.FreeCompanyName);
        Assert.Equal("OOPS", saved.FreeCompanyTag);
        Assert.Equal("海边小屋", saved.HouseName);
        Assert.Equal(HouseDistricts.Mist, saved.HouseDistrict);
        Assert.Equal(12, saved.HouseWard);
        Assert.Equal(24, saved.HousePlot);
        Assert.Equal("海雾公寓", saved.ApartmentName);
        Assert.Equal(HouseDistricts.Mist, saved.ApartmentDistrict);
        Assert.Equal(12, saved.ApartmentWard);
        Assert.Equal(34, saved.ApartmentRoom);
    }

    [Fact]
    public async Task ChangingOnlyTheFreeCompanyTagStillSaves()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        character.FreeCompanyTag = "old";

        await Editor(characters, submarines).SaveAsync(
            character.Id,
            "Tiina Branford",
            "Titan",
            [],
            new CharacterProfile(string.Empty, string.Empty, string.Empty, 0, 0, FreeCompanyTag: "NEW"));

        Assert.Equal(1, characters.Updates);
        Assert.Equal("NEW", characters.Items.Single().FreeCompanyTag);
    }

    [Fact]
    public async Task RejectsAnUnknownDistrictOrOutOfRangePositionBeforeWriting()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        Character character = characters.Add("Tiina Branford", "Titan");
        RosterEditor editor = Editor(characters, submarines);

        string[][] invalid =
        [
            ["moon", "0", "0"],
            [HouseDistricts.Mist, "31", "0"],
            [HouseDistricts.Mist, "0", "61"],
            [HouseDistricts.Mist, "-1", "0"],
        ];

        foreach (string[] entry in invalid)
        {
            await Assert.ThrowsAsync<ValidationException>(() => editor.SaveAsync(
                character.Id,
                "Tiina Branford",
                "Titan",
                [],
                new CharacterProfile("x", "y", entry[0], int.Parse(entry[1]), int.Parse(entry[2]))));
        }

        string[][] invalidApartment =
        [
            ["moon", "0", "0"],
            [HouseDistricts.Mist, "31", "0"],
            [HouseDistricts.Mist, "0", "91"],
            [HouseDistricts.Mist, "-1", "0"],
        ];

        foreach (string[] entry in invalidApartment)
        {
            await Assert.ThrowsAsync<ValidationException>(() => editor.SaveAsync(
                character.Id,
                "Tiina Branford",
                "Titan",
                [],
                new CharacterProfile("x", "y", HouseDistricts.Mist, 0, 0,
                    "公寓", entry[0], int.Parse(entry[1]), int.Parse(entry[2]))));
        }

        Assert.Equal(0, characters.Updates);
        Assert.Equal(string.Empty, characters.Items.Single().FreeCompanyName);
        Assert.Equal(string.Empty, characters.Items.Single().FreeCompanyTag);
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

        // Two submarines with the same name: the whole card bounces back, neither the character nor the first rename may land.
        await Assert.ThrowsAsync<ValidationException>(() => editor.SaveAsync(
            character.Id,
            "Tilina Branford",
            "Titan",
            [new RosterSubmarine(first.Id, "Same"), new RosterSubmarine(second.Id, "Same")], CharacterProfile.Empty));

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
            [new RosterSubmarine(submarine.Id, "Strawberry")], CharacterProfile.Empty));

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

        // Whitespace equals clearing: both mean "drop this submarine".
        await Editor(characters, submarines).SaveAsync(
            character.Id,
            "Tiina Branford",
            "Titan",
            [new RosterSubmarine(submarine.Id, "  ")], CharacterProfile.Empty);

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
            ], CharacterProfile.Empty);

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
            ["Blackberry", "", "Blueberry", "  "],
            CharacterProfile.Empty);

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

        // Hand-typed names never copy the in-game spelling exactly; case and spacing differences are still the same name.
        foreach (string same in new[] { "blackberry", "Black berry", "BLACKBERRY" })
        {
            await Assert.ThrowsAsync<ValidationException>(() => editor.SaveAsync(
                character.Id,
                "Tiina Branford",
                "Titan",
                [new RosterSubmarine(blackberry.Id, "Blackberry"), new RosterSubmarine(null, same)], CharacterProfile.Empty));
        }
    }

    [Fact]
    public async Task TreatsLetterCaseAsTheSameCharacter()
    {
        FakeCharacters characters = new();
        FakeSubmarines submarines = new();
        characters.Add("Tiina Branford", "Titan");
        RosterEditor editor = Editor(characters, submarines);

        await Assert.ThrowsAsync<ValidationException>(() => editor.AddAsync("tiina branford", "titan", [], CharacterProfile.Empty));
        await Assert.ThrowsAsync<ValidationException>(() => editor.AddAsync("TIINA BRANFORD", "TITAN", [], CharacterProfile.Empty));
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
            ["Blackberry", "Blackberry"],
            CharacterProfile.Empty));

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
            [new RosterSubmarine(submarine.Id, "Strawberry")], CharacterProfile.Empty);

        // Name changed, id unchanged: history still attaches to the same submarine.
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
            [new RosterSubmarine(strawberry.Id, "Blackberry"), new RosterSubmarine(blackberry.Id, "Strawberry")], CharacterProfile.Empty);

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
            [new RosterSubmarine(kept.Id, "Blackberry"), new RosterSubmarine(removed.Id, string.Empty)], CharacterProfile.Empty);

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

        // Deleting would leave records pointing at a ghost submarine, orphaned in statistics.
        await Assert.ThrowsAsync<ValidationException>(() => Editor(characters, submarines, records).SaveAsync(
            character.Id,
            "Tiina Branford",
            "Chocobo",
            [new RosterSubmarine(kept.Id, "Submarine-1"), new RosterSubmarine(busy.Id, string.Empty)], CharacterProfile.Empty));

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

        /// <summary>Fake for SaveRosterAsync: the character row writes with the whole-card transaction.</summary>
        public void MarkUpdated() => Updates++;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeSubmarines : ISubmarineRepository
    {
        public Task SetCountedAsync(Guid id, bool counted, CancellationToken ct = default) => Task.CompletedTask;

        public List<Submarine> Items { get; } = [];

        /// <summary>Whole-card saves land the character row changes here (the Editor helper wires it up).</summary>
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

        public Task AddRosterAsync(
            Character character,
            IReadOnlyList<Submarine> submarines,
            CancellationToken ct = default)
        {
            (Characters ?? throw new InvalidOperationException("fake 里找不到所属角色仓库")).Items.Add(character);
            Items.AddRange(submarines);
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
        /// No unique index in memory, but to match the real database the fakes move everything to temp
        /// names before final ones: swap-tests then verify batch semantics instead of passing by luck.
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
        /// Same write order as the real database: delete -> temp names -> final names -> create, with the
        /// character row written along. Exceptions simulate rollback, restoring what moved — otherwise
        /// "half a card" regressions are untestable.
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
                    stored.FreeCompanyName = character.FreeCompanyName;
                    stored.FreeCompanyTag = character.FreeCompanyTag;
                    stored.HouseName = character.HouseName;
                    stored.HouseDistrict = character.HouseDistrict;
                    stored.HouseWard = character.HouseWard;
                    stored.HousePlot = character.HousePlot;
                    stored.ApartmentName = character.ApartmentName;
                    stored.ApartmentDistrict = character.ApartmentDistrict;
                    stored.ApartmentWard = character.ApartmentWard;
                    stored.ApartmentRoom = character.ApartmentRoom;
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

    /// <summary>Only "records under this submarine" affects the delete decision; other methods are unused.</summary>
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
