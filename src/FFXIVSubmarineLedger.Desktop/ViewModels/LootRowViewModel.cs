using CommunityToolkit.Mvvm.ComponentModel;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Domain.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// One row of the confirm UI: a recognized (or manually added) loot line, with editable quantity and quality.
///
/// Recognition proposes values; it does not decide. A swallowed HQ mark or a wrong guess among
/// ambiguous names is corrected at this layer.
/// </summary>
public sealed partial class LootRowViewModel : ObservableObject
{
    private readonly IReadOnlyList<LootCatalogEntry> _candidates;

    /// <param name="loot">Recognition result.</param>
    /// <param name="characterChoices">Characters available for attribution.</param>
    /// <param name="selectedCharacter">Character as read from the log; null when unrecognized.</param>
    /// <param name="submarineChoices">That character's submarines plus "unassigned", for manual correction.</param>
    /// <param name="characterNote">Hint when the character name needs a human (misread, unknown); empty otherwise.</param>
    /// <param name="submarineNote">Hint when the submarine name needs a human (misread, ambiguous); empty otherwise.</param>
    public LootRowViewModel(
        RecognizedLoot loot,
        IReadOnlyList<CharacterRef> characterChoices,
        CharacterRef? selectedCharacter,
        IReadOnlyList<SubmarineChoice> submarineChoices,
        string characterNote = "",
        string submarineNote = "")
    {
        CharacterChoices = characterChoices;
        CharacterNote = characterNote;
        SubmarineNote = submarineNote;
        RawCharacterName = loot.CharacterName ?? string.Empty;
        RawSubmarineName = loot.SubmarineName ?? string.Empty;
        _selectedCharacter = selectedCharacter;
        _submarineChoices = submarineChoices;
        _selectedSubmarine = loot.SubmarineName is { Length: > 0 } name
            ? submarineChoices.FirstOrDefault(x => x.Name == name) ?? new SubmarineChoice(name)
            : submarineChoices[0];

        LineNumber = loot.LineNumber;
        ItemText = loot.ItemText;
        _candidates = loot.Candidates;
        SelectedItem = loot.Item;
        _quantity = loot.Quantity;
        _isHighQuality = loot.IsHighQuality;
        _unitPriceOverride = 0;
        // Unknown item names are real loot too: checked by default, missing only a price. Otherwise an
    // all-unknown batch would look like "nothing was read".
        _isIncluded = true;
    }

    public int LineNumber { get; }

    /// <summary>Characters this line can be attributed to; the log-read name is the default.</summary>
    public IReadOnlyList<CharacterRef> CharacterChoices { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CharacterLabel))]
    [NotifyPropertyChangedFor(nameof(CharacterId))]
    private CharacterRef? _selectedCharacter;

    public Guid? CharacterId => SelectedCharacter?.Id;

    public string CharacterLabel => SelectedCharacter?.Label ?? Loc.Get("records.characterUnmarked");

    /// <summary>Raw character name from the log, used to re-match the submarine name on character change.</summary>
    public string RawCharacterName { get; }

    /// <summary>Raw submarine name from the log, used to re-match on character change.</summary>
    public string RawSubmarineName { get; }

    /// <summary>Hint when the character name needs a human, e.g. "read as X, recorded as Y".</summary>
    public string CharacterNote { get; private set; }

    public bool HasCharacterNote => CharacterNote.Length > 0;

    public void SetCharacterNote(string note)
    {
        CharacterNote = note;
        OnPropertyChanged(nameof(CharacterNote));
        OnPropertyChanged(nameof(HasCharacterNote));
    }

    /// <summary>Submarine choices for this line; replaced wholesale on character change.</summary>
    [ObservableProperty]
    private IReadOnlyList<SubmarineChoice> _submarineChoices;

    /// <summary>
    /// A new character means a new set of submarine choices: names are unique only within a character.
    /// Keep the current pick when still valid, otherwise fall back to "unassigned".
    /// </summary>
    /// <param name="choices">The new character's submarines plus "unassigned".</param>
    /// <param name="preferred">Desired submarine name after re-matching; empty or missing falls back to "unassigned".</param>
    public void ResetSubmarines(IReadOnlyList<SubmarineChoice> choices, string? preferred)
    {
        SubmarineChoices = choices;
        SelectedSubmarine = choices.FirstOrDefault(x => x.Name == preferred) ?? choices[0];
    }

    /// <summary>
    /// Attributed submarine. Recognition can interleave two submarines' loot (identical loot-line
    /// text makes this likely), so manual correction is mandatory here. Empty string means unassigned.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubmarineName))]
    [NotifyPropertyChangedFor(nameof(SubmarineLabel))]
    private SubmarineChoice _selectedSubmarine;

    public string? SubmarineName => string.IsNullOrEmpty(SelectedSubmarine.Name) ? null : SelectedSubmarine.Name;

    /// <summary>Raw OCR'd item name; the basis for judgment when the catalog misses.</summary>
    public string ItemText { get; }

    /// <summary>Candidate items; more than one only when ambiguous.</summary>
    public IReadOnlyList<LootCatalogEntry> Candidates => _candidates;

    public bool HasCandidateChoice => _candidates.Count > 1;

    public string SubmarineLabel => SubmarineName ?? Loc.Get("records.subUnmarked");

    /// <summary>
    /// Hint when the submarine name needs a human, e.g. "read as Strawberrv, recorded as Strawberr" + 'y'.
    /// Empty string means this line's attribution is unambiguous.
    /// </summary>
    public string SubmarineNote { get; private set; }

    public bool HasSubmarineNote => SubmarineNote.Length > 0;

    public void SetSubmarineNote(string note)
    {
        SubmarineNote = note;
        OnPropertyChanged(nameof(SubmarineNote));
        OnPropertyChanged(nameof(HasSubmarineNote));
    }

    /// <summary>Refresh composed strings in this row after a language switch.</summary>
    public void Relocalize()
    {
        foreach (SubmarineChoice choice in SubmarineChoices)
            choice.Relocalize();

        OnPropertyChanged(nameof(SubmarineLabel));
        OnPropertyChanged(nameof(CharacterLabel));
        OnPropertyChanged(nameof(ItemName));
        OnPropertyChanged(nameof(PriceLabel));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ItemName))]
    [NotifyPropertyChangedFor(nameof(IsUnknown))]
    [NotifyPropertyChangedFor(nameof(CanBeHighQuality))]
    [NotifyPropertyChangedFor(nameof(UnitPrice))]
    [NotifyPropertyChangedFor(nameof(Subtotal))]
    private LootCatalogEntry? _selectedItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnitPrice))]
    [NotifyPropertyChangedFor(nameof(Subtotal))]
    private decimal _quantity;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnitPrice))]
    [NotifyPropertyChangedFor(nameof(Subtotal))]
    private bool _isHighQuality;

    /// <summary>Manual price for unknown items; required before the row can be booked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnitPrice))]
    [NotifyPropertyChangedFor(nameof(Subtotal))]
    private decimal _unitPriceOverride;

    /// <summary>Unchecked rows are not booked; use it to drop mistaken lines.</summary>
    [ObservableProperty]
    private bool _isIncluded;

    public string ItemName => SelectedItem?.DisplayName ?? ItemText;

    public bool IsUnknown => SelectedItem is null;

    /// <summary>Whether the item can be HQ. Disable the toggle otherwise, so checking it does nothing visible.</summary>
    public bool CanBeHighQuality => SelectedItem?.CanBeHq == true;

    /// <summary>HQ pricing applies only when the item allows HQ and the user checked it.</summary>
    public bool EffectiveHighQuality => IsHighQuality && SelectedItem?.CanBeHq == true;

    public long UnitPrice => SelectedItem is { } item
        ? ShopPrice.For(item.ShopPriceNq, EffectiveHighQuality)
        : (long)Math.Max(0, UnitPriceOverride);

    public int EffectedQuantity => (int)Math.Max(0, Quantity);

    public long Subtotal => UnitPrice * EffectedQuantity;

    public string PriceLabel => IsUnknown
        ? Loc.Get("row.unknownPriceHint")
        : string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"@ {UnitPrice:N0}{(EffectiveHighQuality ? "（HQ）" : string.Empty)} = {Subtotal:N0}");

    /// <summary>
    /// Always store the canonical name (the catalog's first spelling), never the current UI language name:
    /// storing display names would break matching with records saved under other languages.
    /// </summary>
    public LootEntryInput ToEntry() => new(
        SelectedItem?.ItemId ?? 0,
        SelectedItem?.CanonicalName ?? ItemText,
        EffectedQuantity,
        EffectiveHighQuality,
        UnitPrice,
        IsUnknown);

    partial void OnQuantityChanged(decimal value) => OnPropertyChanged(nameof(PriceLabel));

    partial void OnIsHighQualityChanged(bool value) => OnPropertyChanged(nameof(PriceLabel));

    partial void OnSelectedItemChanged(LootCatalogEntry? value) => OnPropertyChanged(nameof(PriceLabel));

    partial void OnUnitPriceOverrideChanged(decimal value) => OnPropertyChanged(nameof(PriceLabel));
}
