using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Date range filtering. The ledger and statistics pages share this state; picking a range moves
/// both pages' numbers.
/// </summary>
public sealed class RecordFilterTests
{
    [Fact]
    public void NoRangeKeepsEverything()
    {
        RecordFilter filter = new();

        Assert.Equal(3, filter.Apply(Records()).Count);
        Assert.Equal("全部日期", filter.RangeLabel);
    }

    [Fact]
    public void RangeKeepsOnlyTheDaysInside()
    {
        RecordFilter filter = new()
        {
            RangeStart = new DateTime(2026, 11, 10),
            RangeEnd = new DateTime(2026, 11, 20),
        };

        IReadOnlyList<LootRecord> kept = filter.Apply(Records());

        Assert.Equal([new DateOnly(2026, 11, 15)], kept.Select(x => x.Date));
        Assert.Equal("2026-11-10 ~ 2026-11-20", filter.RangeLabel);
    }

    [Fact]
    public void OnlyOneEndMeansThatSideIsOpen()
    {
        RecordFilter fromOnly = new() { RangeStart = new DateTime(2026, 11, 15) };
        Assert.Equal([new DateOnly(2026, 11, 15), new DateOnly(2026, 11, 25)],
            fromOnly.Apply(Records()).Select(x => x.Date));

        RecordFilter toOnly = new() { RangeEnd = new DateTime(2026, 11, 15) };
        Assert.Equal([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 15)],
            toOnly.Apply(Records()).Select(x => x.Date));
    }

    [Fact]
    public void ReversedRangeIsReadAsTheSameInterval()
    {
        RecordFilter filter = new()
        {
            RangeStart = new DateTime(2026, 11, 20),
            RangeEnd = new DateTime(2026, 11, 10),
        };

        Assert.Equal([new DateOnly(2026, 11, 15)], filter.Apply(Records()).Select(x => x.Date));
    }

    [Fact]
    public void ClearingTheRangeBringsEverythingBack()
    {
        RecordFilter filter = new()
        {
            RangeStart = new DateTime(2026, 11, 15),
            RangeEnd = new DateTime(2026, 11, 15),
        };

        Assert.Single(filter.Apply(Records()));

        filter.ClearRangeCommand.Execute(null);

        Assert.Equal(3, filter.Apply(Records()).Count);
        Assert.Null(filter.RangeStart);
        Assert.Null(filter.RangeEnd);
    }

    /// <summary>
    /// The calendar control hands out DateTime; typing the property as DateTimeOffset? throws
    /// InvalidCastException straight into the UI as red text. This test pins the type.
    /// </summary>
    [AvaloniaFact]
    public void CalendarPickerWritesStraightIntoTheFilter()
    {
        RecordFilter filter = new();
        CalendarDatePicker picker = new() { DataContext = filter };
        picker.Bind(CalendarDatePicker.SelectedDateProperty, new Binding(nameof(RecordFilter.RangeStart)));

        picker.SelectedDate = new DateTime(2026, 11, 1);

        Assert.Equal(new DateTime(2026, 11, 1), filter.RangeStart);
        Assert.Equal("2026-11-01 ~ …", filter.RangeLabel);
    }

    [Fact]
    public void CharacterAndSubmarinePicksNotifyIncludingBackToAll()
    {
        Guid alice = Guid.NewGuid();
        Guid bob = Guid.NewGuid();
        Guid submarine = Guid.NewGuid();
        List<Character> owners =
        [
            new() { Id = alice, Name = "Alice", World = "Titan" },
            new() { Id = bob, Name = "Bob", World = "Titan" },
        ];
        List<LootRecord> records =
        [
            new() { CharacterId = alice, SubmarineId = submarine, Date = new DateOnly(2026, 11, 1) },
            new() { CharacterId = bob, SubmarineId = submarine, Date = new DateOnly(2026, 11, 2) },
        ];

        RecordFilter filter = new();
        int changes = 0;
        filter.Changed += (_, _) => changes++;
        filter.Reset(owners, records, _ => "Blackberry");
        int baseline = changes;

        filter.SelectedCharacter = filter.CharacterOptions.First(x => x.Id == alice);
        Assert.Equal(baseline + 1, changes);
        Assert.Equal([alice], filter.Apply(records).Select(x => x.CharacterId));

        filter.SelectedSubmarine = filter.SubmarineOptions.First(x => x.Id == submarine);
        Assert.Equal(baseline + 2, changes);

        filter.SelectedCharacter = filter.CharacterOptions.First(x => x.Id is null);
        Assert.Equal(baseline + 3, changes);
        Assert.Null(filter.SelectedSubmarine?.Id);
        Assert.Equal(2, filter.Apply(records).Count);

        filter.SelectedCharacter = filter.CharacterOptions.First(x => x.Id == bob);
        Assert.Equal(baseline + 4, changes);
        Assert.Equal([bob], filter.Apply(records).Select(x => x.CharacterId));
    }

    private static List<LootRecord> Records() =>
    [
        new() { Date = new DateOnly(2026, 11, 1) },
        new() { Date = new DateOnly(2026, 11, 15) },
        new() { Date = new DateOnly(2026, 11, 25) },
    ];
}
