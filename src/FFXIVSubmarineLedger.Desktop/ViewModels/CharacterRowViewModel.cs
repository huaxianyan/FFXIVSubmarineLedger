using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// 角色列表里的一行：名字、服务器、名下的艇。点「编辑」就把这三样一起变成可改的，
/// 保存时一口气提交——艇名和角色名本来就是同一张卡上的东西。
/// </summary>
public sealed partial class CharacterRowViewModel(Character model, CharacterManagerViewModel owner) : ObservableObject
{
    /// <summary>游戏里一个角色最多 4 艘潜水艇。</summary>
    public const int SubmarineSlots = 4;

    public Guid Id => model.Id;

    public string Name => model.Name;

    public string DisplayName => model.DisplayName;

    public string ModelWorld => model.World;

    public string WorldLabel => string.IsNullOrWhiteSpace(model.World) ? Loc.Get("characters.worldMissing") : model.World;

    public bool IsActive => model.IsActive;

    public bool IsInactive => !model.IsActive;

    public string ToggleLabel => model.IsActive ? Loc.Get("characters.disable") : Loc.Get("characters.enable");

    /// <summary>第一次点删除后为 true：按钮变成「确认删除」，再点才真删。</summary>
    [ObservableProperty]
    private bool _isPendingDelete;

    /// <summary>本次保存会删艇（清空了已有艇的名字）时，第一次点保存先确认。</summary>
    [ObservableProperty]
    private bool _isPendingSaveConfirm;

    /// <summary>保存按钮的文字。确认期换成「确认保存」。</summary>
    public string SaveLabel => IsPendingSaveConfirm
        ? Loc.Get("characters.confirmSave")
        : Loc.Get("characters.saveEdit");

    /// <summary>删除按钮的文字。确认期换成更凶的措辞。</summary>
    public string DeleteLabel => IsPendingDelete ? Loc.Get("characters.confirmDelete") : Loc.Get("characters.delete");

    /// <summary>正在编辑。改的时候整张卡片切到输入框，艇名一起改、一起保存。</summary>
    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private string _editName = model.Name;

    [ObservableProperty]
    private string _editWorld = model.World;

    /// <summary>这个角色名下的艇，横排显示在卡片下方（只显示已经有的）。</summary>
    public ObservableCollection<SubmarineRowViewModel> Submarines { get; } = [];

    /// <summary>
    /// 编辑态的位置：已有的艇 + 补足到 4 个的空位。
    /// 新角色一开始一艘都没有，也要能先把名字填进去，不用等第一次收艇。
    /// </summary>
    public ObservableCollection<SubmarineSlotViewModel> Slots { get; } = [];

    public void Relocalize()
    {
        OnPropertyChanged(nameof(WorldLabel));

        foreach (SubmarineSlotViewModel slot in Slots)
            slot.Relocalize();
    }

    /// <summary>换一批艇（首次加载、保存后重拉都用这个）。</summary>
    public void SetSubmarines(IReadOnlyList<Submarine> submarines)
    {
        Submarines.Clear();

        foreach (Submarine submarine in submarines)
            Submarines.Add(new SubmarineRowViewModel(submarine, this));
    }

    /// <summary>进编辑态：角色字段与艇名位置都回到当前值，别留着上次没提交的输入。</summary>
    public void BeginEdit()
    {
        IsPendingSaveConfirm = false;
        EditName = model.Name;
        EditWorld = model.World;

        Slots.Clear();

        foreach (SubmarineRowViewModel submarine in Submarines)
            Slots.Add(new SubmarineSlotViewModel(submarine.Id, submarine.Name, Slots.Count + 1));

        for (int i = Slots.Count; i < SubmarineSlots; i++)
            Slots.Add(new SubmarineSlotViewModel(null, string.Empty, i + 1));

        IsEditing = true;
    }

    /// <summary>
    /// 拖动换位置：把 <paramref name="source" /> 挪到 <paramref name="target" /> 那一格，然后立刻存顺序。
    /// 日志里没有「第几艘」，顺序只能由用户定，所以拖完必须马上落库，不能等下次保存。
    /// </summary>
    public Task MoveSubmarineAsync(SubmarineRowViewModel source, SubmarineRowViewModel target)
    {
        int from = Submarines.IndexOf(source);
        int to = Submarines.IndexOf(target);

        if (from < 0 || to < 0 || from == to)
            return Task.CompletedTask;

        Submarines.Move(from, to);
        return owner.SaveSubmarineOrderAsync(this);
    }

    [RelayCommand]
    private void StartEdit() => BeginEdit();

    /// <summary>编辑态里是否删了艇：某个已有艇的槽位名字被清空，保存时它会被删掉。</summary>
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
        Slots.Clear();
        IsEditing = false;
    }

    [RelayCommand]
    private Task SaveEdit() => owner.SaveAsync(this);

    [RelayCommand]
    private Task ToggleActive() => owner.ToggleActiveAsync(this);

    [RelayCommand]
    private Task Delete() => owner.DeleteAsync(this);
}

/// <summary>角色下面的一艘艇（展示用）：名字来自日志或手填，游戏里改名后在这里改一次。</summary>
public sealed partial class SubmarineRowViewModel(Submarine model, CharacterRowViewModel owner) : ObservableObject
{
    public Guid Id => model.Id;

    public string Name => model.Name;

    /// <summary>它属于哪张角色卡。拖动换位时要靠这个把顺序写回去。</summary>
    public CharacterRowViewModel Owner { get; } = owner;
}

/// <summary>
/// 编辑态的一个艇名位置。<see cref="Id"/> 是空的就是还没落库的新位置——
/// 填了名字保存时新建，空着就当没填。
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

    /// <summary>第几个位置，从 1 开始，只用来区分占位提示。</summary>
    public int Number { get; }

    /// <summary>已经有这艘艇时它的当前名字，新位置为空。</summary>
    public string Name => _name;

    [ObservableProperty]
    private string _editName;

    /// <summary>
    /// 新位置提示「可留空」；已有的艇清空就是删掉它，提示必须不一样，
    /// 否则用户会以为清空等于没填。
    /// </summary>
    public string Placeholder => Id is null
        ? Loc.Format("characters.submarinePlaceholder", Number)
        : Loc.Get("characters.submarineClearToRemove");

    public void Relocalize() => OnPropertyChanged(nameof(Placeholder));
}
