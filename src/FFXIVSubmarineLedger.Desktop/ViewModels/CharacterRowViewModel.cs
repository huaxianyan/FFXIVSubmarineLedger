using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// One row of the character list: name, world, submarines. "Edit" makes all three editable and
/// saves in one shot — submarine names and the character are one card.
/// </summary>
public sealed partial class CharacterRowViewModel(Character model, CharacterManagerViewModel owner) : ObservableObject
{
    /// <summary>A character can own at most 4 submarines in game.</summary>
    public const int SubmarineSlots = 4;

    public Guid Id => model.Id;

    public string Name => model.Name;

    public string DisplayName => model.DisplayName;

    public string ModelWorld => model.World;

    public string WorldLabel => string.IsNullOrWhiteSpace(model.World) ? Loc.Get("characters.worldMissing") : model.World;

    public bool IsActive => model.IsActive;

    public bool IsInactive => !model.IsActive;

    public string ToggleLabel => model.IsActive ? Loc.Get("characters.disable") : Loc.Get("characters.enable");

    /// <summary>true after the first delete click: the button turns into "confirm delete"; the second click deletes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteLabel))]
    private bool _isPendingDelete;

    /// <summary>Set when this save would delete submarines (an existing name was cleared); the first save click confirms.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveLabel))]
    private bool _isPendingSaveConfirm;

    /// <summary>Save button text; swaps to "confirm save" during confirmation.</summary>
    public string SaveLabel => IsPendingSaveConfirm
        ? Loc.Get("characters.confirmSave")
        : Loc.Get("characters.saveEdit");

    /// <summary>Delete button text; harsher wording during confirmation.</summary>
    public string DeleteLabel => IsPendingDelete ? Loc.Get("characters.confirmDelete") : Loc.Get("characters.delete");

    /// <summary>Editing state: the whole card switches to input fields; submarine names edit and save together.</summary>
    [ObservableProperty]
    private bool _isEditing;

    /// <summary>Optional profile fields stay collapsed until the user opens them; reset on every edit.</summary>
    [ObservableProperty]
    private bool _isProfileExpanded;

    [ObservableProperty]
    private string _editName = model.Name;

    [ObservableProperty]
    private string _editWorld = model.World;

    /// <summary>Optional profile details, edited with the rest of the card.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editFreeCompanyName = model.FreeCompanyName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editFreeCompanyTag = model.FreeCompanyTag;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editHouseName = model.HouseName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editHouseDistrict = model.HouseDistrict;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editHouseWard = model.HouseWard.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editHousePlot = model.HousePlot.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editApartmentName = model.ApartmentName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editApartmentDistrict = model.ApartmentDistrict;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editApartmentWard = model.ApartmentWard.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileGroupCount))]
    [NotifyPropertyChangedFor(nameof(ProfileCountLabel))]
    private string _editApartmentRoom = model.ApartmentRoom.ToString(CultureInfo.InvariantCulture);

    public IReadOnlyList<HouseOption> DistrictOptions => HouseProfileOptions.Districts();

    public IReadOnlyList<HouseOption> WardOptions => HouseProfileOptions.Wards();

    public IReadOnlyList<HouseOption> PlotOptions => HouseProfileOptions.Plots();

    public IReadOnlyList<HouseOption> RoomOptions => HouseProfileOptions.Rooms();

    public string FreeCompanyLabel => ProfileFreeCompany is { Length: > 0 } value ? value : UnsetLabel;

    public string HouseLabel => GroupLabel(model.HouseName, LocationLabel(model.HouseDistrict, model.HouseWard, model.HousePlot));

    public string ApartmentLabel => GroupLabel(model.ApartmentName, LocationLabel(model.ApartmentDistrict, model.ApartmentWard, model.ApartmentRoom, "characters.roomFormat"));

    public int ProfileGroupCount =>
        (NonEmpty(EditFreeCompanyName) is not null || NonEmpty(EditFreeCompanyTag) is not null ? 1 : 0)
        + (HasGroup(EditHouseName, EditHouseDistrict, ParseCount(EditHouseWard), ParseCount(EditHousePlot)) ? 1 : 0)
        + (HasGroup(EditApartmentName, EditApartmentDistrict, ParseCount(EditApartmentWard), ParseCount(EditApartmentRoom)) ? 1 : 0);

    private static bool HasGroup(string? name, string? district, int first, int second) =>
        NonEmpty(name) is not null || NonEmpty(district) is not null || first > 0 || second > 0;

    public string ProfileCountLabel => ProfileGroupCount == 0
        ? Loc.Get("characters.profileUnfilled")
        : Loc.Format("characters.profileFilledCount", ProfileGroupCount);

    private bool HasHouse =>
        NonEmpty(model.HouseName) is not null
        || NonEmpty(model.HouseDistrict) is not null
        || model.HouseWard > 0
        || model.HousePlot > 0;

    private bool HasApartment =>
        NonEmpty(model.ApartmentName) is not null
        || NonEmpty(model.ApartmentDistrict) is not null
        || model.ApartmentWard > 0
        || model.ApartmentRoom > 0;

    private static string UnsetLabel => Loc.Get("characters.profileUnfilled");

    private string GroupLabel(string? name, string location)
    {
        List<string> parts = [];
        if (NonEmpty(name) is { } trimmedName)
            parts.Add(trimmedName);
        if (location.Length > 0)
            parts.Add(location);
        return parts.Count == 0 ? UnsetLabel : string.Join(" · ", parts);
    }

    /// <summary>One line of optional details under the world; empty when nothing was filled in.</summary>
    public string DetailsLabel
    {
        get
        {
            List<string> parts = [];

            if (ProfileFreeCompany is { Length: > 0 } freeCompany)
                parts.Add(freeCompany);
            if (HasHouse)
                parts.Add(HouseLabel);
            if (HasApartment)
                parts.Add(ApartmentLabel);

            return string.Join(" · ", parts);
        }
    }

    public bool HasDetails => DetailsLabel.Length > 0;

    /// <summary>Display state line for the free company name and tag; shown independently from house data.</summary>
    public string ProfileFreeCompany
    {
        get
        {
            string name = NonEmpty(model.FreeCompanyName) ?? string.Empty;
            string tag = TagLabel(model.FreeCompanyTag);

            if (tag.Length == 0)
                return name;

            return name.Length == 0 ? tag : $"{name} {tag}";
        }
    }

    public bool HasProfileFreeCompany => ProfileFreeCompany.Length > 0;

    private static string TagLabel(string? value) =>
        NonEmpty(value) is { } tag ? $"«{tag}»" : string.Empty;

    /// <summary>Display state line for house name and location.</summary>
    public string ProfileHouse => HasHouse ? HouseLabel : string.Empty;

    public bool HasProfileHouse => ProfileHouse.Length > 0;

    /// <summary>Display state line for apartment name and location.</summary>
    public string ProfileApartment => HasApartment ? ApartmentLabel : string.Empty;

    public bool HasProfileApartment => ProfileApartment.Length > 0;

    private string LocationLabel(string district, int ward, int number, string numberFormat = "characters.plotFormat")
    {
        List<string> parts = [];

        HouseOption? districtOption = HouseProfileOptions.Districts()
            .FirstOrDefault(option => option.Value.Length > 0 && option.Value == district);
        if (districtOption is not null)
            parts.Add(districtOption.Label);

        if (ward > 0)
            parts.Add(Loc.Format("characters.wardFormat", ward));
        if (number > 0)
            parts.Add(Loc.Format(numberFormat, number));

        return string.Join(" ", parts);
    }

    private static string? NonEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Profile values as typed; parsing happens here so the view model never sees invalid text.</summary>
    public CharacterProfile ToProfile() => new(
        EditFreeCompanyName,
        EditHouseName,
        EditHouseDistrict,
        ParseCount(EditHouseWard),
        ParseCount(EditHousePlot),
        EditApartmentName,
        EditApartmentDistrict,
        ParseCount(EditApartmentWard),
        ParseCount(EditApartmentRoom),
        EditFreeCompanyTag);

    private static int ParseCount(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0 ? value : 0;

    /// <summary>Submarines of this character, shown in a row under the card (existing ones only).</summary>
    public ObservableCollection<SubmarineRowViewModel> Submarines { get; } = [];

    /// <summary>
    /// Edit-state slots: existing submarines plus empties up to 4.
    /// A brand-new character owns none yet, but names should be fillable before the first voyage.
    /// </summary>
    public ObservableCollection<SubmarineSlotViewModel> Slots { get; } = [];

    public void Relocalize()
    {
        OnPropertyChanged(nameof(WorldLabel));
        OnPropertyChanged(nameof(ToggleLabel));
        OnPropertyChanged(nameof(SaveLabel));
        OnPropertyChanged(nameof(DeleteLabel));
        OnPropertyChanged(nameof(DetailsLabel));
        OnPropertyChanged(nameof(HasDetails));
        OnPropertyChanged(nameof(ProfileFreeCompany));
        OnPropertyChanged(nameof(HasProfileFreeCompany));
        OnPropertyChanged(nameof(ProfileHouse));
        OnPropertyChanged(nameof(HasProfileHouse));
        OnPropertyChanged(nameof(ProfileApartment));
        OnPropertyChanged(nameof(HasProfileApartment));
        OnPropertyChanged(nameof(FreeCompanyLabel));
        OnPropertyChanged(nameof(HouseLabel));
        OnPropertyChanged(nameof(ApartmentLabel));
        OnPropertyChanged(nameof(ProfileGroupCount));
        OnPropertyChanged(nameof(ProfileCountLabel));

        OnPropertyChanged(nameof(DistrictOptions));
        OnPropertyChanged(nameof(WardOptions));
        OnPropertyChanged(nameof(PlotOptions));
        OnPropertyChanged(nameof(RoomOptions));

        foreach (SubmarineSlotViewModel slot in Slots)
            slot.Relocalize();

        foreach (SubmarineRowViewModel submarine in Submarines)
            submarine.Relocalize();
    }

    /// <summary>Replace the submarine list (first load and post-save refresh both use this).</summary>
    public void SetSubmarines(IReadOnlyList<Submarine> submarines)
    {
        Submarines.Clear();

        foreach (Submarine submarine in submarines)
            Submarines.Add(new SubmarineRowViewModel(submarine, this));
    }

    /// <summary>Enter edit mode: fields and slots reset to current values, discarding uncommitted input.</summary>
    public void BeginEdit()
    {
        IsPendingSaveConfirm = false;
        EditName = model.Name;
        EditWorld = model.World;
        EditFreeCompanyName = model.FreeCompanyName;
        EditFreeCompanyTag = model.FreeCompanyTag;
        EditHouseName = model.HouseName;
        EditHouseDistrict = model.HouseDistrict;
        EditHouseWard = model.HouseWard.ToString(CultureInfo.InvariantCulture);
        EditHousePlot = model.HousePlot.ToString(CultureInfo.InvariantCulture);
        EditApartmentName = model.ApartmentName;
        EditApartmentDistrict = model.ApartmentDistrict;
        EditApartmentWard = model.ApartmentWard.ToString(CultureInfo.InvariantCulture);
        EditApartmentRoom = model.ApartmentRoom.ToString(CultureInfo.InvariantCulture);
        IsProfileExpanded = false;

        Slots.Clear();

        foreach (SubmarineRowViewModel submarine in Submarines)
            Slots.Add(new SubmarineSlotViewModel(submarine.Id, submarine.Name, Slots.Count + 1));

        for (int i = Slots.Count; i < SubmarineSlots; i++)
            Slots.Add(new SubmarineSlotViewModel(null, string.Empty, i + 1));

        IsEditing = true;
    }

    /// <summary>
    /// Drag to reorder: move <paramref name="source" /> next to <paramref name="target" /> and persist
    /// immediately. The index after the removal shifts when the source sits before the target, so the
    /// insertion point is worked out from the pair rather than passed straight to
    /// <see cref="ObservableCollection{T}.Move" />. The log carries no "submarine #N", so order is
    /// user-defined and must be saved right away, not on the next save.
    /// </summary>
    public Task MoveSubmarineAsync(SubmarineRowViewModel source, SubmarineRowViewModel target, bool after = false)
    {
        int from = Submarines.IndexOf(source);
        int to = Submarines.IndexOf(target);

        if (from < 0 || to < 0 || from == to)
            return Task.CompletedTask;

        int insert = after
            ? (from < to ? to : to + 1)
            : (from < to ? to - 1 : to);

        Submarines.Move(from, insert);
        return owner.SaveSubmarineOrderAsync(this);
    }

    [RelayCommand]
    private void StartEdit() => BeginEdit();

    [RelayCommand]
    private void ToggleProfile() => IsProfileExpanded = !IsProfileExpanded;

    /// <summary>Whether editing deleted a submarine: an existing slot's name was cleared and saving removes it.</summary>
    public bool WillDeleteSubmarines()
    {
        foreach (SubmarineRowViewModel submarine in Submarines)
        {
            SubmarineSlotViewModel? slot = Slots.FirstOrDefault(x => x.Id == submarine.Id);
            if (slot is null || string.IsNullOrWhiteSpace(slot.EditName))
                return true;
        }

        return false;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsPendingSaveConfirm = false;
        EditName = model.Name;
        EditWorld = model.World;
        EditFreeCompanyName = model.FreeCompanyName;
        EditFreeCompanyTag = model.FreeCompanyTag;
        EditHouseName = model.HouseName;
        EditHouseDistrict = model.HouseDistrict;
        EditHouseWard = model.HouseWard.ToString(CultureInfo.InvariantCulture);
        EditHousePlot = model.HousePlot.ToString(CultureInfo.InvariantCulture);
        EditApartmentName = model.ApartmentName;
        EditApartmentDistrict = model.ApartmentDistrict;
        EditApartmentWard = model.ApartmentWard.ToString(CultureInfo.InvariantCulture);
        EditApartmentRoom = model.ApartmentRoom.ToString(CultureInfo.InvariantCulture);
        IsProfileExpanded = false;
        Slots.Clear();
        IsEditing = false;
    }

    [RelayCommand]
    private Task SaveEdit() => owner.SaveAsync(this);

    public Task SaveSubmarineCountedAsync(SubmarineRowViewModel submarine, bool counted) =>
        owner.SaveSubmarineCountedAsync(submarine, counted);

    public void ReportSaveFailed(Exception exception) =>
        owner.StatusMessage = Loc.Format("characters.saveFailed", exception.Message);

    [RelayCommand]
    private Task ToggleActive() => owner.ToggleActiveAsync(this);

    [RelayCommand]
    private Task Delete() => owner.DeleteAsync(this);
}

/// <summary>A choice for the profile combo boxes: <see cref="Value" /> persists, <see cref="Label" /> is shown.</summary>
public sealed record HouseOption(string Value, string Label);

/// <summary>A submarine under this character (display): named from the log or by hand; rename once here after renaming in game.</summary>
public sealed partial class SubmarineRowViewModel(Submarine model, CharacterRowViewModel owner) : ObservableObject
{
    public Guid Id => model.Id;

    public string Name => model.Name;

    /// <summary>Accessible name: the checkbox alone would read as a bare "counted" for every chip.</summary>
    public string CountedName => Loc.Format("characters.countedName", Name);

    public void Relocalize() => OnPropertyChanged(nameof(CountedName));

    /// <summary>
    /// Whether this submarine feeds the statistics. Off while it is still levelling: its loot is
    /// worth little and would pull the averages down. Records are kept either way.
    /// </summary>
    [ObservableProperty]
    private bool _isCounted = model.IsCounted;

    /// <summary>Owning card; drag-reorder uses it to write the order back.</summary>
    public CharacterRowViewModel Owner { get; } = owner;

    private bool _reverting;

    partial void OnIsCountedChanged(bool value)
    {
        if (_reverting)
            return;

        _ = SaveCountedAsync(value);
    }

    private async Task SaveCountedAsync(bool counted)
    {
        try
        {
            await Owner.SaveSubmarineCountedAsync(this, counted).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _reverting = true;
            IsCounted = !counted;
            _reverting = false;
            Owner.ReportSaveFailed(exception);
        }
    }
}

/// <summary>
/// One edit-state slot. Empty <see cref="Id"/> means not yet persisted — a filled name creates
/// it on save, an empty one counts as unfilled.
/// </summary>
public sealed partial class SubmarineSlotViewModel : ObservableObject
{
    private readonly string _name;

    public SubmarineSlotViewModel(Guid? id, string name, int number)
    {
        Id = id;
        Number = number;
        _name = name;
        _editName = name;
    }

    public Guid? Id { get; }

    /// <summary>Slot index from 1, only to differentiate placeholder text.</summary>
    public int Number { get; }

    /// <summary>Current name when the submarine exists; empty for new slots.</summary>
    public string Name => _name;

    [ObservableProperty]
    private string _editName;

    /// <summary>
    /// New slots hint "optional"; clearing an existing name deletes it — the hints must differ,
    /// or users read clearing as "left unfilled".
    /// </summary>
    public string Placeholder => Id is null
        ? Loc.Format("characters.submarinePlaceholder", Number)
        : Loc.Get("characters.submarineClearToRemove");

    public void Relocalize() => OnPropertyChanged(nameof(Placeholder));
}
