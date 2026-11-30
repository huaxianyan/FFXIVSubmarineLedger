using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Errors;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

public sealed partial class CharacterManagerViewModel(
    CharacterService characters,
    RosterEditor roster,
    ISubmarineRepository submarines,
    ILootRecordRepository records,
    Func<TopLevel?> topLevelProvider) : ObservableObject
{
    [ObservableProperty]
    private ObservableCollection<CharacterRowViewModel> _rows = [];

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string _newWorld = string.Empty;

    /// <summary>
    /// 新建角色时可以顺手把 4 艘艇的名字填好。
    /// 空着的位置跳过——不用等到第一次收艇才把名字补上。
    /// </summary>
    public ObservableCollection<SubmarineSlotViewModel> NewSubmarines { get; } = CreateSlots();

    private static ObservableCollection<SubmarineSlotViewModel> CreateSlots() =>
    [
        .. Enumerable.Range(0, CharacterRowViewModel.SubmarineSlots)
            .Select(index => new SubmarineSlotViewModel(null, string.Empty, index + 1)),
    ];

    private void ResetNewSubmarines()
    {
        NewSubmarines.Clear();

        foreach (SubmarineSlotViewModel slot in CreateSlots())
            NewSubmarines.Add(slot);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasCharacters;

    [ObservableProperty]
    private string _countLabel = string.Empty;

    /// <summary>有操作反馈时才显示提示条，避免空出一块留白。</summary>
    public bool HasStatus => StatusMessage.Length > 0;

    public async Task LoadAsync()
    {
        IReadOnlyList<Character> all = await characters.ListAsync(includeInactive: true).ConfigureAwait(true);

        // 一次把全部艇取回来再按角色分组：角色不多，别为每张卡各跑一次查询。
        IReadOnlyList<Submarine> everySubmarine = await submarines.ListAsync().ConfigureAwait(true);
        var byCharacter = everySubmarine.ToLookup(x => x.CharacterId);

        Rows = new ObservableCollection<CharacterRowViewModel>(
            all.Select(x => new CharacterRowViewModel(x, this)));

        foreach (CharacterRowViewModel row in Rows)
            row.SetSubmarines([.. byCharacter[row.Id]]);

        HasCharacters = Rows.Count > 0;
        CountLabel = Rows.Count == 0 ? string.Empty : Loc.Format("characters.countLabel", Rows.Count);
    }

    /// <summary>换语言后刷新页内由代码拼出来的文字。</summary>
    public void Relocalize()
    {
        CountLabel = Rows.Count == 0 ? string.Empty : Loc.Format("characters.countLabel", Rows.Count);

        foreach (CharacterRowViewModel row in Rows)
            row.Relocalize();
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        try
        {
            await roster.AddAsync(NewName, NewWorld, [.. NewSubmarines.Select(x => x.EditName)])
                .ConfigureAwait(true);

            NewName = string.Empty;
            NewWorld = string.Empty;
            ResetNewSubmarines();
            StatusMessage = Loc.Get("characters.added");
            await LoadAsync().ConfigureAwait(true);
        }
        catch (ValidationException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 数据库约束之类的意外不该冒到全局异常处理，那会弹「程序启动失败」——
            // 用户看到「启动失败」只会以为程序坏了，实际只是一次保存没成。
            StatusMessage = Loc.Format("characters.saveFailed", exception.Message);
        }
    }

    /// <summary>
    /// 从剪贴板填名字与服务器。游戏里复制出来的常见是「角色名@服务器」，
    /// 手打两个字段太麻烦，所以粘贴时把两段拆开分别填进去。
    /// </summary>
    [RelayCommand]
    private async Task PasteAsync()
    {
        if (topLevelProvider()?.Clipboard is not { } clipboard)
            return;

        string? text = await clipboard.TryGetTextAsync().ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(text))
        {
            StatusMessage = Loc.Get("characters.pasteEmpty");
            return;
        }

        (string name, string world) = ParseCharacterText(text);

        if (name.Length == 0)
        {
            StatusMessage = Loc.Get("characters.pasteEmpty");
            return;
        }

        NewName = name;
        NewWorld = world;
        StatusMessage = Loc.Format("characters.pasted", world.Length == 0 ? name : $"{name} @ {world}");
    }

    /// <summary>
    /// 拆「角色名@服务器」。分隔符认 <c>@</c> 与全角 <c>＠</c>，两边空白削掉；
    /// 只贴了一个名字也能用。
    /// </summary>
    public static (string Name, string World) ParseCharacterText(string text)
    {
        string line = text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? string.Empty;

        line = line.Trim();

        int at = line.IndexOf('@', StringComparison.Ordinal);
        if (at < 0)
            at = line.IndexOf('＠', StringComparison.Ordinal);

        return at < 0
            ? (line, string.Empty)
            : (line[..at].Trim(), line[(at + 1)..].Trim());
    }

    /// <summary>
    /// 保存整张角色卡：角色名、服务器、每艘艇的名字一起提交。
    /// 任一名字不合法就退回去让人改，一个字节都不写。
    /// </summary>
    /// <summary>
    /// 保存整张角色卡。本次保存会删艇（清空了已有艇的名字）时是两步确认：
    /// 第一遍只把按钮换成「确认保存」并报出会删几艘，第二遍才真写库。
    /// </summary>
    public async Task SaveAsync(CharacterRowViewModel row)
    {
        bool willDelete = row.IsEditing && row.WillDeleteSubmarines();

        if (willDelete && !row.IsPendingSaveConfirm)
        {
            int count = row.Submarines.Count(submarine =>
                row.Slots.FirstOrDefault(x => x.Id == submarine.Id) is not { } slot
                || string.IsNullOrWhiteSpace(slot.EditName));

            row.IsPendingSaveConfirm = true;
            StatusMessage = Loc.Format("characters.saveDeletesSubmarines", count);
            return;
        }

        row.IsPendingSaveConfirm = false;

        try
        {
            await roster.SaveAsync(
                    row.Id,
                    row.EditName,
                    row.EditWorld,
                    [.. row.Slots.Select(x => new RosterSubmarine(x.Id, x.EditName))])
                .ConfigureAwait(true);

            StatusMessage = Loc.Format("characters.rosterSaved", row.EditName.Trim());
            row.IsEditing = false;
            await LoadAsync().ConfigureAwait(true);
        }
        catch (ValidationException exception)
        {
            StatusMessage = exception.Message;
        }
    }

    /// <summary>拖动之后立刻存顺序。失败就留在界面上的旧顺序里，下次拖再试。</summary>
    public async Task SaveSubmarineOrderAsync(CharacterRowViewModel row)
    {
        try
        {
            await submarines
                .SaveOrderAsync([.. row.Submarines.Select(x => x.Id)])
                .ConfigureAwait(true);

            StatusMessage = Loc.Get("characters.orderSaved");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("characters.saveFailed", exception.Message);
        }
    }

    public async Task ToggleActiveAsync(CharacterRowViewModel row)
    {
        bool target = !row.IsActive;
        await characters.SetActiveAsync(row.Id, target).ConfigureAwait(true);
        StatusMessage = target ? Loc.Format("characters.enabledTo", row.DisplayName) : Loc.Format("characters.disabledTo", row.DisplayName);
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>上一次点删除的行。再点同一行才真删；点别处会清掉。</summary>
    private CharacterRowViewModel? _pendingDeleteRow;

    /// <summary>
    /// 删除角色是两步确认：第一下只把按钮变成「确认删除」并在状态栏报出会带走多少数据，
    /// 第二下才真删。误触一下不至于把角色连着一整本账送走。
    /// </summary>
    public async Task DeleteAsync(CharacterRowViewModel row)
    {
        if (!ReferenceEquals(_pendingDeleteRow, row))
        {
            await SetPendingDeleteAsync(row).ConfigureAwait(true);
            return;
        }

        try
        {
            await characters.DeleteAsync(row.Id).ConfigureAwait(true);
            StatusMessage = Loc.Format("characters.deleted", row.DisplayName);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("characters.deleteFailed", exception.Message);
        }

        ClearPendingDelete();
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>标记待删除的行，状态栏报出会带走多少记录和艇。数不出来也要给确认机会。</summary>
    private async Task SetPendingDeleteAsync(CharacterRowViewModel row)
    {
        ClearPendingDelete();

        int recordCount = 0;
        try
        {
            recordCount = await records.CountByCharacterAsync(row.Id).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 数不出来也要给确认机会，只是提示里不报数。
        }

        _pendingDeleteRow = row;
        row.IsPendingDelete = true;
        StatusMessage = Loc.Format(
            "characters.deleteWarning",
            row.DisplayName,
            recordCount,
            row.Submarines.Count);
    }

    private void ClearPendingDelete()
    {
        if (_pendingDeleteRow is { } previous)
            previous.IsPendingDelete = false;

        _pendingDeleteRow = null;
    }
}
