using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Domain.Records;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// 角色 / 艇的筛选条件。收艇记录页和收益统计页各持一份，界面上的样式一致
/// （标题栏里那一块，见 <c>MainWindow</c>）。
/// </summary>
public sealed partial class RecordFilter : ObservableObject
{
    private IReadOnlyList<LootRecord> _all = [];

    /// <summary>重建下拉期间不往外发 Changed，结束时统一发一次。</summary>
    private bool _suppressChanged;
    private Func<Guid, string> _submarineNameOf = _ => string.Empty;

    public ObservableCollection<FilterOption> CharacterOptions { get; } = [];

    /// <summary>艇筛选下拉。必须先选角色才会填内容。</summary>
    public ObservableCollection<FilterOption> SubmarineOptions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFilterBySubmarine))]
    private FilterOption? _selectedCharacter;

    [ObservableProperty]
    private FilterOption? _selectedSubmarine;

    // CalendarDatePicker.SelectedDate 是 DateTime?（不是 DatePicker 的 DateTimeOffset?），
    // 绑错类型会在界面上直接报 InvalidCastException，所以这里跟着控件走。

    /// <summary>日期范围起点。空表示不限。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeLabel))]
    [NotifyPropertyChangedFor(nameof(HasRange))]
    private DateTime? _rangeStart;

    /// <summary>日期范围终点。空表示不限。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeLabel))]
    [NotifyPropertyChangedFor(nameof(HasRange))]
    private DateTime? _rangeEnd;

    /// <summary>艇名在角色范围内才唯一，所以没选角色时不给筛艇。</summary>
    public bool CanFilterBySubmarine => SelectedCharacter?.Id is not null;

    /// <summary>有没有在按日期筛。日历图标按钮据此高亮。</summary>
    public bool HasRange => RangeStart is not null || RangeEnd is not null;

    /// <summary>筛选按钮上显示的那句话：没选就是「全部日期」，选了就报出这段。</summary>
    public string RangeLabel
    {
        get
        {
            if (RangeStart is null && RangeEnd is null)
                return Loc.Get("stats.rangeAll");

            string from = RangeStart?.ToString("yyyy-MM-dd") ?? "…";
            string to = RangeEnd?.ToString("yyyy-MM-dd") ?? "…";
            return $"{from} ~ {to}";
        }
    }

    /// <summary>筛选变了。持有者据此重算自己的数据。</summary>
    public event EventHandler? Changed;

    partial void OnSelectedCharacterChanged(FilterOption? value) => RebuildSubmarines(notifyChanged: false);

    partial void OnSelectedSubmarineChanged(FilterOption? value)
    {
        if (!_suppressChanged)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    partial void OnRangeStartChanged(DateTime? value) =>
        Changed?.Invoke(this, EventArgs.Empty);

    partial void OnRangeEndChanged(DateTime? value) =>
        Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>换语言后重算按钮上的文字（没选日期时那串是本地化文案）。</summary>
    public void Relocalize() => OnPropertyChanged(nameof(RangeLabel));

    /// <summary>把日期范围清掉，回到「全部日期」。</summary>
    [RelayCommand]
    private void ClearRange()
    {
        RangeStart = null;
        RangeEnd = null;
    }

    /// <summary>
    /// 按当前的角色与记录重建两个下拉，然后通知一次。
    /// 艇的可选项取自这个角色实际有记录的艇：没有记录的艇拿来筛也没意义。
    /// </summary>
    public void Reset(
        IReadOnlyList<Character> owners,
        IReadOnlyList<LootRecord> all,
        Func<Guid, string> submarineNameOf)
    {
        _all = all;
        _submarineNameOf = submarineNameOf;

        CharacterOptions.Clear();
        CharacterOptions.Add(new FilterOption(null, Loc.Get("stats.allCharacters")));
        foreach (Character owner in owners)
            CharacterOptions.Add(new FilterOption(owner.Id, owner.DisplayName));

        // 保持用户当前的选择；数据源变了也不该把选择悄悄丢掉。
        FilterOption? previous = SelectedCharacter;
        SelectedCharacter = previous?.Id is { } id && CharacterOptions.Any(x => x.Id == id)
            ? CharacterOptions.First(x => x.Id == id)
            : CharacterOptions[0];

        RebuildSubmarines(notifyChanged: true);
    }

    /// <summary>把筛选条件套到记录上。</summary>
    public IReadOnlyList<LootRecord> Apply(IReadOnlyList<LootRecord> all)
    {
        IEnumerable<LootRecord> filtered = all;

        if (SelectedCharacter?.Id is { } characterId)
            filtered = filtered.Where(x => x.CharacterId == characterId);

        if (SelectedSubmarine?.Id is { } submarineId)
            filtered = filtered.Where(x => x.SubmarineId == submarineId);

        if (RangeStart is not null || RangeEnd is not null)
        {
            // 只给了一头就当作那一头不限；两头都给了但反了，按用户想要的区间理解。
            DateOnly from = RangeStart is { } start ? DateOnly.FromDateTime(start) : DateOnly.MinValue;
            DateOnly to = RangeEnd is { } end ? DateOnly.FromDateTime(end) : DateOnly.MaxValue;

            if (from > to)
                (from, to) = (to, from);

            filtered = filtered.Where(x => x.Date >= from && x.Date <= to);
        }

        return [.. filtered];
    }

    private void RebuildSubmarines() => RebuildSubmarines(notifyChanged: false);

    /// <summary>
    /// 重建艇的下拉。<paramref name="notifyChanged" /> 为 false 时只收一遍 Changed——
    /// 换角色时重建下拉本身就可能触发一次 Changed（艇确实换了），再补一次会让
    /// 统计页全量重算两遍；换语言时下拉内容重建但选择没变，才需要显式通知一次。
    /// </summary>
    private void RebuildSubmarines(bool notifyChanged)
    {
        bool suppressed = _suppressChanged;
        _suppressChanged = true;
        try
        {
            SubmarineOptions.Clear();
        SubmarineOptions.Add(new FilterOption(null, Loc.Get("stats.allSubmarines")));

        if (SelectedCharacter?.Id is { } characterId)
        {
            IEnumerable<Guid> submarineIds = _all
                .Where(x => x.CharacterId == characterId && x.SubmarineId is not null)
                .Select(x => x.SubmarineId!.Value)
                .Distinct()
                .OrderBy(_submarineNameOf, StringComparer.Ordinal);

            foreach (Guid submarineId in submarineIds)
                SubmarineOptions.Add(new FilterOption(submarineId, _submarineNameOf(submarineId)));
        }

            // 换了角色，原来选的艇不属于这个人了，回到「全部艇」。
            FilterOption? previous = SelectedSubmarine;
            SelectedSubmarine = previous?.Id is { } id && SubmarineOptions.Any(x => x.Id == id)
                ? SubmarineOptions.First(x => x.Id == id)
                : SubmarineOptions[0];
        }
        finally
        {
            _suppressChanged = suppressed;
        }

        if (notifyChanged && !_suppressChanged)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
