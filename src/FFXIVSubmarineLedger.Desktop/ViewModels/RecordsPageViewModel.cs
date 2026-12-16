using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFXIVSubmarineLedger.Application.Abstractions;
using FFXIVSubmarineLedger.Application.Characters;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Application.Names;
using FFXIVSubmarineLedger.Application.Records;
using FFXIVSubmarineLedger.Domain.Characters;
using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Infrastructure.Catalog;
using FFXIVSubmarineLedger.Infrastructure.Parsing;
using FFXIVSubmarineLedger.Platform.Windows.GameChat;

namespace FFXIVSubmarineLedger.Desktop.ViewModels;

/// <summary>
/// Voyage bookkeeping page. Bring a screenshot in, split lines, OCR, match the catalog, price
/// the voyage; the user confirms line by line before anything is recorded.
/// </summary>
public sealed partial class RecordsPageViewModel : ObservableObject
{
    private readonly Func<TopLevel?> _topLevelProvider;
    private readonly CharacterService _characterService;
    private readonly ILootRecordRepository _records;
    private readonly ISubmarineRepository _submarines;
    private readonly Lazy<ItemCatalog> _catalog;
    private readonly Services.IItemIconSource _icons;
    private readonly OcrService _ocr = new();
    private readonly SharlayanChatReader _chat = new();
    private readonly ChatLogDump _chatDump;

    /// <summary>Incremented per loaded image; a finished recognition with a stale generation is dropped (the user may have swapped images).</summary>
    private int _recognizeGeneration;

    /// <summary>Loot lines already turned into records, so replayed history is not added twice.</summary>
    private readonly LootAccumulator _accumulator = new();

    private CancellationTokenSource? _watchCancellation;

    // 3s keeps up with voyage pace without spinning the CPU.
    private static readonly TimeSpan WatchInterval = TimeSpan.FromSeconds(3);

    public RecordsPageViewModel(
        Func<TopLevel?> topLevelProvider,
        CharacterManagerViewModel characters,
        CharacterService characterService,
        ILootRecordRepository records,
        ISubmarineRepository submarines,
        Lazy<ItemCatalog> catalog,
        Services.IItemIconSource icons,
        ChatLogDump chatDump)
    {
        _topLevelProvider = topLevelProvider;
        _characterService = characterService;
        _records = records;
        _submarines = submarines;
        _catalog = catalog;
        _icons = icons;
        _chatDump = chatDump;
        Characters = characters;

        // Recompute totals on any row change (recognition results, clear): never rely on callers remembering to refresh.
        LootRows.CollectionChanged += (_, _) => RefreshLootTotals();

        Characters.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(CharacterManagerViewModel.Rows))
                return;

            // Characters added/removed on the character page: choices follow immediately; resolved rows stay untouched (each has its own pick).
            _ownership = new OwnershipResolver(BuildCharacterRefs(), []);
            RefreshOwnershipSummary();
        };

        RefreshOwnershipSummary();
    }

    public CharacterManagerViewModel Characters { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    [NotifyPropertyChangedFor(nameof(HasImage))]
    [NotifyPropertyChangedFor(nameof(ShowIntakeGuides))]
    private Bitmap? _source;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    private Bitmap? _overlay;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    private bool _showLineOverlay = true;

    [ObservableProperty]
    private string _sourceLabel = string.Empty;

    [ObservableProperty]
    private string _imageInfo = string.Empty;

    private string _statusMessage = string.Empty;

    /// <summary>
    /// Notifies on every assignment, equal text included. The generated setter skips a repeated
    /// value, so saving or dragging twice in a row would raise the toast only the first time.
    /// </summary>
    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            _statusMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasStatus));
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLineSummary))]
    private string _lineSummary = string.Empty;

    [ObservableProperty]
    private string _lineHint = string.Empty;

    /// <summary>Per-line OCR text, only for checking recognition quality.</summary>
    [ObservableProperty]
    private string _ocrText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOcrSummary))]
    private string _ocrSummary = string.Empty;

    [ObservableProperty]
    private bool _isRecognizing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WatchButtonLabel))]
    private bool _isWatching;

    public string WatchButtonLabel => IsWatching ? Loc.Get("records.watchStop") : Loc.Get("records.watchStart");

    /// <summary>Money in a sentence: rounded first, exact in parentheses, mirroring the primary/secondary layout.</summary>
    private static string MoneyWithCompact(long value) =>
        GilFormat.HasDetail(value)
            ? string.Create(CultureInfo.InvariantCulture, $"{GilFormat.Compact(value)}（{GilFormat.Full(value)}）")
            : GilFormat.Full(value);

    /// <summary>Rebuild code-composed strings after a language switch.</summary>
    public void Relocalize()
    {
        OnPropertyChanged(nameof(WatchButtonLabel));

        foreach (LootRowViewModel row in LootRows)
            row.Relocalize();

        RefreshLootTotals();
    }

    /// <summary>Recognized loot lines; quantity and quality editable per row, unchecked rows are not booked.</summary>
    public ObservableCollection<LootRowViewModel> LootRows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLootSummary))]
    private string _lootSummary = string.Empty;

    /// <summary>Drag hover state, drives the drop-zone highlight.</summary>
    [ObservableProperty]
    private bool _isDragOver;

    public bool HasImage => Source is not null;

    public bool HasLineSummary => LineSummary.Length > 0;

    public bool HasOcrSummary => OcrSummary.Length > 0;

    public bool HasLootSummary => LootSummary.Length > 0;

    public bool HasLootRows => LootRows.Count > 0;

    /// <summary>
    /// The three guide cards appear only when there is neither an image nor recognition results.
    /// Results from direct chat reading equally need no "how to bring an image in" guidance.
    /// </summary>
    public bool ShowIntakeGuides => !HasImage && LootRows.Count == 0;

    /// <summary>
    /// Bookable: at least one priced row, every row has a character, and no row names a submarine that
    /// the character does not own. The last one matches <see cref="SaveAsync" />: a recognized name that
    /// belongs to nobody would book into "unassigned" and break per-submarine grouping, so the button
    /// stays off rather than failing after the click.
    /// </summary>
    public bool CanSave
    {
        get
        {
            List<LootRowViewModel> included = IncludedRows();
            return included.Count > 0
                && included.All(x => x.CharacterId is not null)
                && !included.Any(HasUnattributedSubmarine);
        }
    }

    /// <summary>
    /// A submarine name that matches none of the character's submarines is a human decision. Characters
    /// with no submarines yet are exempt: the first voyage creates one from the log name.
    /// </summary>
    private bool HasUnattributedSubmarine(LootRowViewModel row)
    {
        if (row.SelectedCharacter is not { } owner || row.SubmarineName is not { Length: > 0 } name)
            return false;

        CharacterRowViewModel? card = Characters.Rows.FirstOrDefault(x => x.Id == owner.Id);

        // No submarines registered yet: the first voyage creates one from the log name.
        return card is { Submarines.Count: > 0 }
            && !card.Submarines.Any(x => NameMatcher.Matches(x.Name, name));
    }

    /// <summary>Rows that would actually be booked: checked, priced.</summary>
    private List<LootRowViewModel> IncludedRows() =>
    [
        .. LootRows.Where(x => x.IsIncluded && x.EffectedQuantity > 0 && x.UnitPrice > 0),
    ];

    /// <summary>Preview image; with the overlay on, shows the line-boxed version, else the original.</summary>
    public Bitmap? Preview => ShowLineOverlay && Overlay is not null ? Overlay : Source;

    public bool HasStatus => StatusMessage.Length > 0;

    /// <summary>Ownership resolver: active characters and their submarines, refreshed per recognition and before saving.</summary>
    private OwnershipResolver _ownership = new([], []);

    /// <summary>
    /// Who owns the loot being booked. Characters come from the log lines ("name ha ... wo nyushoku"),
    /// no default character anymore: a single name books as that character, multiple names report the
    /// count, and unrecognized ones block first.
    /// </summary>
    public string OwnershipSummary { get; private set; } = string.Empty;

    /// <summary>
    /// The "recorded to" label only reads right when something is named after it. With no character
    /// registered the summary is a whole sentence, so the label would read as its subject.
    /// </summary>
    public bool ShowOwnershipLabel { get; private set; }

    /// <summary>Hidden when there is nothing to book, where the banner would report a state that is not current.</summary>
    public bool ShowOwnershipBanner { get; private set; }

    [RelayCommand]
    private Task ReadClipboard() => ReadFromClipboardAsync();

    [RelayCommand]
    private Task PickFile() => PickFileAsync();

    /// <summary>Raised when manual entry saved records; other pages hold stale totals until they reload.</summary>
    public event EventHandler? RecordsChanged;

    [RelayCommand]
    private async Task OpenManualAddAsync()
    {
        if (_topLevelProvider() is not Window owner)
            return;

        var dialog = new Views.ManualAddWindow
        {
            DataContext = new ManualAddViewModel(_characterService, _submarines, _records, _catalog, _icons),
        };

        if (dialog.DataContext is ManualAddViewModel viewModel)
        {
            viewModel.CloseRequested += (_, saved) =>
            {
                dialog.Close();

                if (saved)
                    RecordsChanged?.Invoke(this, EventArgs.Empty);
            };
            await viewModel.LoadAsync().ConfigureAwait(true);
        }

        await dialog.ShowDialog(owner).ConfigureAwait(true);
    }

    [RelayCommand]
    private void Clear()
    {
        Source = null;
        Overlay = null;
        SourceLabel = string.Empty;
        ImageInfo = string.Empty;
        StatusMessage = string.Empty;
        LineSummary = string.Empty;
        LineHint = string.Empty;
        OcrSummary = string.Empty;
        OcrText = string.Empty;
        LootSummary = string.Empty;
        LootRows.Clear();
        RefreshLootTotals();
    }

    /// <summary>Read the system clipboard; the view's Ctrl+V uses the same path.</summary>
    public async Task ReadFromClipboardAsync()
    {
        if (_topLevelProvider()?.Clipboard is not { } clipboard)
        {
            StatusMessage = Loc.Get("records.clipboardUnavailable");
            return;
        }

        try
        {
            // Screenshot tools drop a bitmap directly; copying from Explorer yields an image file.
            Bitmap? bitmap = await clipboard.TryGetBitmapAsync().ConfigureAwait(true);
            if (bitmap is not null)
            {
                Accept(bitmap, Loc.Get("records.sourceClipboard"));
                return;
            }

            IReadOnlyList<IStorageItem>? items = await clipboard.TryGetFilesAsync().ConfigureAwait(true);
            if (items is { Count: > 0 } && items[0] is IStorageFile file)
            {
                await LoadFileAsync(file, Loc.Get("records.sourceClipboardFile")).ConfigureAwait(true);
                return;
            }

            StatusMessage = Loc.Get("records.clipboardNoImage");
        }
        catch (Exception exception)
        {
            StatusMessage = Loc.Format("records.clipboardFailed", exception.Message);
        }
    }

    /// <summary>Drop target for dragged images.</summary>
    public async Task AcceptDroppedAsync(IDataTransfer? transfer)
    {
        if (transfer is null)
        {
            StatusMessage = Loc.Get("records.dropEmpty");
            return;
        }

        try
        {
            Bitmap? bitmap = transfer.TryGetBitmap();
            if (bitmap is not null)
            {
                Accept(bitmap, Loc.Get("records.sourceDrop"));
                return;
            }

            if (transfer.TryGetFile() is IStorageFile file)
            {
                await LoadFileAsync(file, Loc.Get("records.sourceDropFile")).ConfigureAwait(true);
                return;
            }

            StatusMessage = Loc.Get("records.dropNoImage");
        }
        catch (Exception exception)
        {
            StatusMessage = Loc.Format("records.dropFailed", exception.Message);
        }
    }

    private async Task PickFileAsync()
    {
        if (_topLevelProvider() is not { } topLevel)
        {
            StatusMessage = Loc.Get("records.pickerUnavailable");
            return;
        }

        try
        {
            IReadOnlyList<IStorageFile> files = await topLevel.StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = Loc.Get("records.pickTitle"),
                    AllowMultiple = false,
                    FileTypeFilter = [FilePickerFileTypes.ImageAll],
                }).ConfigureAwait(true);

            if (files.Count == 0)
                return;

            await LoadFileAsync(files[0], Loc.Get("records.sourceFile")).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            StatusMessage = Loc.Format("records.pickFailed", exception.Message);
        }
    }

    /// <summary>
    /// Load an image from a path directly. For the dev-time <c>--image</c> argument, so detection
    /// tuning does not need a manual drag each run; normal interaction uses drag/clipboard/picker.
    /// </summary>
    public void LoadFromPath(string path)
    {
        try
        {
            Accept(new Bitmap(path), Loc.Get("records.sourceArgs"));
        }
        catch (Exception exception)
        {
            StatusMessage = Loc.Format("records.openFailed", exception.Message);
        }
    }

    private async Task LoadFileAsync(IStorageFile file, string source)
    {
        try
        {
            await using Stream stream = await file.OpenReadAsync().ConfigureAwait(true);
            Accept(new Bitmap(stream), source);
        }
        catch (Exception exception)
        {
            StatusMessage = Loc.Format("records.openFailed", exception.Message);
        }
    }

    private void Accept(Bitmap bitmap, string source)
    {
        // Do not Dispose the old bitmap: the compositor may still hold it, GC is safer, and one image is only a few hundred KB.
        Source = bitmap;
        SourceLabel = source;
        ImageInfo = Loc.Format("records.imageInfo", bitmap.PixelSize.Width, bitmap.PixelSize.Height);

        ScreenshotAnalyzer.AnalyzedScreenshot analyzed = ScreenshotAnalyzer.Analyze(bitmap);
        Overlay = analyzed.Overlay;

        if (analyzed.Lines.Count == 0)
        {
            LineSummary = string.Empty;
            LineHint = string.Empty;
            StatusMessage = Loc.Get("records.linesNotFound");
            return;
        }

        int[] heights = [.. analyzed.Lines.Select(x => x.Height)];
        LineSummary = Loc.Format(
            "records.lineSummary",
            analyzed.Lines.Count,
            heights.Min(),
            heights.Max(),
            analyzed.Lines[0].Top);

        LineHint = Loc.Get("records.lineHint");
        StatusMessage = Loc.Get("records.linesCut");

        _ = RecognizeAsync(analyzed);
    }

    private async Task RecognizeAsync(ScreenshotAnalyzer.AnalyzedScreenshot analyzed)
    {
        int generation = ++_recognizeGeneration;

        IsRecognizing = true;
        OcrText = string.Empty;
        LootRows.Clear();
        RefreshLootTotals();

        try
        {
            IReadOnlyList<string> texts = await _ocr
                .ReadLinesAsync(analyzed.Gray, analyzed.Lines)
                .ConfigureAwait(true);

            if (generation != _recognizeGeneration)
                return;

            int index = 1;
            List<string> formatted =
            [
                .. texts.Select(text => string.Create(CultureInfo.InvariantCulture, $"#{index++:00}  {text}")),
            ];

            OcrText = string.Join(Environment.NewLine, formatted);
            OcrSummary = Loc.Format("records.ocrSummary", texts.Count);

            IReadOnlyList<RecognizedLoot> loot = LootScanner.Scan(texts, _catalog.Value);

            await RefreshOwnershipAsync().ConfigureAwait(true);
            ReplaceRows(loot);

            StatusMessage = loot.Count == 0
                ? Loc.Get("records.noLoot")
                : Loc.Get("records.confirmHint");
        }
        catch (Exception exception) when (exception is DirectoryNotFoundException or FileNotFoundException)
        {
            if (generation != _recognizeGeneration)
                return;

            OcrSummary = string.Empty;
            StatusMessage = Loc.Format("records.ocrMissing", exception.Message);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            if (generation != _recognizeGeneration)
                return;

            OcrSummary = string.Empty;
            StatusMessage = Loc.Format("records.ocrFailed", exception.Message);
        }
        finally
        {
            if (generation == _recognizeGeneration)
                IsRecognizing = false;
        }
    }

    /// <summary>
    /// Toggle auto-watch. While on, new chat is read every 3 seconds and loot lines join the current batch automatically.
    ///
    /// The in-game chat log is a fixed 1000-entry ring, so "voyage finished, app opened afterwards"
    /// still reads the backlog — as long as 1000 new lines did not push it out meanwhile.
    ///
    // The command itself is synchronous: the loop runs in the background, otherwise the async command
// disables its own button for the whole run and stopping becomes impossible.
    /// </summary>
    [RelayCommand]
    private void ToggleWatch()
    {
        if (IsWatching)
        {
            _watchCancellation?.Cancel();
            return;
        }

        if (!_chat.TryAttach(out string message))
        {
            StatusMessage = message;
            return;
        }

        _watchCancellation = new CancellationTokenSource();
        IsWatching = true;
        StatusMessage = Loc.Get("records.watching");

        _ = WatchLoopAsync(_watchCancellation.Token);
    }

    private async Task WatchLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                IReadOnlyList<string> lines = await Task.Run(() => _chat.ReadNewLines(token), token).ConfigureAwait(true);
                _chatDump.Write(lines);

                if (lines.Count > 0)
                {
                    IReadOnlyList<RecognizedLoot> added = await MergeChatLinesAsync(lines).ConfigureAwait(true);
                    OcrSummary = _lastUnattributedCount > 0
                        ? Loc.Format("records.watchSummary", lines.Count) + " · "
                            + Loc.Format("records.watchPending", _lastUnattributedCount)
                        : Loc.Format("records.watchSummary", lines.Count);

                    if (added.Count > 0)
                    {
                        StatusMessage = Loc.Format("records.watchAdded", added.Count, LootRows.Count);
                    }
                }

                await Task.Delay(WatchInterval, token).ConfigureAwait(true);
            }
        }
        catch (OperationCanceledException)
        {
            // The user pressed stop; exit normally.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("records.watchInterrupted", exception.Message);
        }
        finally
        {
            _watchCancellation?.Dispose();
            _watchCancellation = null;
            IsWatching = false;
            // Only replace the "watching" line: a plain self-assignment now raises PropertyChanged too
            // and would pop the last unrelated toast again when watching stops.
            if (StatusMessage.StartsWith(Loc.Get("records.watching"), StringComparison.Ordinal))
                StatusMessage = Loc.Get("records.watchStopped");
        }
    }

    /// <summary>
    /// Merge newly read chat lines into the current batch.
    ///
    /// The reader replays the whole accumulated history on every call (round 2 and round 1 both
    /// returned 624 lines in testing), so dedup is mandatory. The key is "submarine name + raw line"
    /// (LootAccumulator); counting occurrences of identical text would merge the same item from two
    /// submarines into one.
    /// </summary>
    /// <summary>Lines held back last round. Above zero and not shrinking means upstream stopped replaying history and loot is silently lost.</summary>
    private int _lastUnattributedCount;

    private async Task<IReadOnlyList<RecognizedLoot>> MergeChatLinesAsync(IReadOnlyList<string> lines)
    {
        // Attribution must run over the **whole ordered buffer**: looking only at the new lines usually
        // misses the later "voyage complete" line, attributing from the wrong context (one voyage's loot
        // really was booked to the wrong submarine this way). Lines still waiting for a name stay
        // unsettled until the next round's attribution.
        LootScanner.ScanResult scan = LootScanner.ScanDetailed(lines, _catalog.Value, includeUnattributed: false);
        _lastUnattributedCount = scan.UnattributedCount;
        IReadOnlyList<RecognizedLoot> loot = _accumulator.TakeNew(scan.Results);
        if (loot.Count == 0)
            return [];

        await RefreshOwnershipAsync().ConfigureAwait(true);

        // Append only, never clear: the user may have edited earlier rows' quantity or quality.
        AddRows(loot);
        return loot;
    }

    /// <summary>
    /// Read the game chat box directly. The text is the game's own rendering — none of OCR's
    /// misreads or dropped HQ marks; when reading fails, screenshot recognition remains the fallback.
    /// </summary>
    [RelayCommand]
    private async Task ReadChatLogAsync()
    {
        IsRecognizing = true;

        try
        {
            if (!_chat.TryAttach(out string message))
            {
                StatusMessage = message;
                return;
            }

            IReadOnlyList<string> lines = await Task.Run(_chat.ReadNewLines).ConfigureAwait(true);
            _chatDump.Write(lines);

            if (lines.Count == 0)
            {
                StatusMessage = Loc.Get("records.chatEmpty");
                return;
            }

            OcrText = string.Join(Environment.NewLine, lines);
            OcrSummary = Loc.Format("records.chatSummary", lines.Count);

            IReadOnlyList<RecognizedLoot> added = await MergeChatLinesAsync(lines).ConfigureAwait(true);
            int unknown = added.Count(x => !x.IsKnown);
            string unknownNote = unknown > 0 ? Loc.Format("records.chatUnknownNote", unknown) : string.Empty;

            StatusMessage = added.Count == 0
                ? Loc.Format("records.chatNoLoot", lines.Count)
                : Loc.Format("records.chatAdded", lines.Count, added.Count, unknownNote);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("records.chatFailed", exception.Message);
        }
        finally
        {
            IsRecognizing = false;
        }
    }

    private void ReplaceRows(IReadOnlyList<RecognizedLoot> loot)
    {
        LootRows.Clear();
        AddRows(loot);
    }

    /// <summary>Turn recognition results into confirm rows (append; existing rows stay).</summary>
    private void AddRows(IReadOnlyList<RecognizedLoot> loot)
    {
        foreach (RecognizedLoot entry in loot)
        {
            Ownership ownership = _ownership.Resolve(entry.CharacterName, entry.SubmarineName);

            LootRowViewModel row = new(
                entry with { SubmarineName = ownership.SubmarineName },
                _ownership.Characters,
                ownership.Character,
                SubmarineChoicesFor(ownership.Character, ownership.SubmarineName),
                ownership.CharacterNote,
                ownership.SubmarineNote);

            row.PropertyChanged += OnLootRowChanged;
            LootRows.Add(row);
        }

        RefreshLootTotals();
    }

    /// <summary>
    /// Submarine choices for a confirm row: the character's existing submarines + the name in this
    /// line + "unassigned". Interleaved voyages or misreads are corrected here by the user.
    /// </summary>
    private IReadOnlyList<SubmarineChoice> SubmarineChoicesFor(CharacterRef? character, params string?[] extra)
    {
        List<SubmarineChoice> choices = [new(string.Empty)];

        if (character is { } owner)
            choices.AddRange(_ownership.SubmarinesOf(owner.Id).Select(x => new SubmarineChoice(x)));

        choices.AddRange(extra
            .OfType<string>()
            .Where(name => name.Length > 0 && choices.All(x => x.Name != name))
            .Order(StringComparer.Ordinal)
            .Select(name => new SubmarineChoice(name)));

        return choices;
    }

    /// <summary>Refresh characters and their submarines per recognition and before saving, so stale UI parsing never creates phantom objects.</summary>
    private async Task RefreshOwnershipAsync()
    {
        IReadOnlyList<Submarine> submarines = await _submarines.ListAsync().ConfigureAwait(true);

        _ownership = new OwnershipResolver(
            BuildCharacterRefs(),
            submarines.Select(x => (x.CharacterId, x.Name)));
    }

    private IReadOnlyList<CharacterRef> BuildCharacterRefs() =>
    [
        .. Characters.Rows
            .Where(x => x.IsActive)
            .Select(x => new CharacterRef(x.Id, x.Name, x.ModelWorld)),
    ];

    private static string Labels(IReadOnlyList<CharacterRef> characters) =>
        characters.Count == 0 ? string.Empty : string.Join(" / ", characters.Select(x => x.Label));

    /// <summary>Refresh the "loot recorded" line: the recognized character, or how many rows still lack one.</summary>
    private void RefreshOwnershipSummary()
    {
        List<LootRowViewModel> included = IncludedRows();
        int unresolved = included.Count(x => x.CharacterId is null);

        List<CharacterRef> owners = [.. included
            .Select(x => x.SelectedCharacter)
            .OfType<CharacterRef>()
            .DistinctBy(x => x.Id)];

        // Deactivated characters are not valid targets either: the row dropdown only offers active ones.
        bool noCharacters = BuildCharacterRefs().Count == 0;

        (OwnershipSummary, ShowOwnershipLabel) = noCharacters
            ? (Loc.Get("status.noCharacterHint"), false)
            : included.Count == 0
                ? (string.Empty, false)
                : unresolved > 0
                    ? (Loc.Format("records.targetUnresolved", unresolved), true)
                    : owners.Count > 1
                        ? (Loc.Format("records.targetMultiple", owners.Count), true)
                        : (owners[0].Label, true);

        ShowOwnershipBanner = OwnershipSummary.Length > 0;

        OnPropertyChanged(nameof(OwnershipSummary));
        OnPropertyChanged(nameof(ShowOwnershipLabel));
        OnPropertyChanged(nameof(ShowOwnershipBanner));
    }

    private void OnLootRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LootRowViewModel.SelectedCharacter) && sender is LootRowViewModel row)
            ApplyCharacterChange(row);

        RefreshLootTotals();
    }

    /// <summary>
    /// In-row character change: submarine names are unique only within a character, so swap the
    /// choices and re-match the name against the new character. Unmatched falls back to "unassigned"
    /// rather than keeping the previous character's submarine.
    /// </summary>
    private void ApplyCharacterChange(LootRowViewModel row)
    {
        string? raw = row.RawSubmarineName.Length > 0 ? row.RawSubmarineName : null;
        Ownership ownership = _ownership.Resolve(row.RawCharacterName.Length > 0 ? row.RawCharacterName : null, raw);

        // After a character change, do not trust the raw log name; match it against the new character's submarines.
        NameGuess guess = row.SelectedCharacter is { } owner
            ? NameMatcher.Guess(raw, _ownership.SubmarinesOf(owner.Id))
            : new NameGuess(null, NameMatchKind.Missing, []);

        string? submarine = guess.Name;
        row.ResetSubmarines(SubmarineChoicesFor(row.SelectedCharacter, submarine), submarine);
        row.SetSubmarineNote(ownership.SubmarineNote);
    }

    private void RefreshLootTotals()
    {
        List<LootRowViewModel> included =
        [
            .. LootRows.Where(x => x.IsIncluded && x.EffectedQuantity > 0),
        ];

        long total = included.Sum(x => x.Subtotal);
        int unknown = included.Count(x => x.IsUnknown && x.UnitPrice == 0);

        LootSummary = LootRows.Count == 0
            ? string.Empty
            : included.Count == 0
                ? Loc.Get("records.summaryNone")
                : Loc.Format("records.summaryTotal", included.Count, MoneyWithCompact(total));

        if (LootSummary.Length > 0 && unknown > 0)
            LootSummary += Loc.Format("records.summaryUnpriced", unknown);

        RefreshOwnershipSummary();

        OnPropertyChanged(nameof(HasLootRows));
        OnPropertyChanged(nameof(ShowIntakeGuides));
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Book checked rows as records.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (BuildCharacterRefs().Count == 0)
        {
            StatusMessage = Loc.Get("status.noCharacterHint");
            return;
        }

        List<LootRowViewModel> selected =
        [
            .. LootRows.Where(x => x.IsIncluded && x.EffectedQuantity > 0),
        ];

        if (selected.Count == 0)
        {
            StatusMessage = Loc.Get("records.nothingToSave");
            return;
        }

        // Unknown items without a price must not be booked: silently skipping loses real loot.
        int unpriced = selected.Count(x => x.UnitPrice <= 0);
        if (unpriced > 0)
        {
            StatusMessage = Loc.Format("records.unpricedBlocked", unpriced);
            return;
        }

        // The character is the sole ownership credential; unrecognized rows must not book — silently
// crediting someone is worse than not booking.
        int ownerless = selected.Count(x => x.CharacterId is null);
        if (ownerless > 0)
        {
            StatusMessage = Loc.Format("records.targetUnresolved", ownerless);
            return;
        }

        List<LootRowViewModel> included = selected;

        DateOnly date = DateOnly.FromDateTime(DateTime.Now);

        // Refresh once more before booking: the UI's parsing may be minutes old, and this is the last
        // gate against phantom characters/submarines.
        await RefreshOwnershipAsync().ConfigureAwait(true);

        // Same for submarines: a recognized name that matches nothing — whose submarine is it? Booking
        // into "unassigned" breaks per-submarine grouping forever, so force the pick now.
        // A character with no submarines at all is exempt (first voyage creates one from the log name).
        // Must run after the refresh: match against current data, not minutes-old UI state.
        int unattributedSub = selected.Count(x =>
            x.SelectedCharacter is { } owner
            && x.SubmarineName is { Length: > 0 } name
            && _ownership.SubmarinesOf(owner.Id) is { Count: > 0 } owned
            && !owned.Any(ownedName => NameMatcher.Matches(ownedName, name)));
        if (unattributedSub > 0)
        {
            StatusMessage = Loc.Format("records.submarineUnresolvedBlocked", unattributedSub);
            return;
        }

        try
        {
            int records = 0;
            long total = 0;

            List<Domain.Records.LootRecord> pending = [];

            // One record = one character + one submarine: both are grouping keys for statistics; mixing them makes separate grouping impossible.
            var groups = included.GroupBy(x => (Character: x.CharacterId!.Value, x.SubmarineName));

            foreach (var group in groups)
            {
                Guid? submarineId = null;

                if (group.Key.SubmarineName is { Length: > 0 } name)
                {
                    NameGuess guess = NameMatcher.Guess(name, _ownership.SubmarinesOf(group.Key.Character));
                    string effective = guess.Name ?? name;

                    Submarine? submarine = await _submarines
                        .FindByNameAsync(group.Key.Character, effective)
                        .ConfigureAwait(true);

                    if (submarine is null)
                    {
                        // The character owns submarines but the name matches none: never create a phantom one.
                        // The old code created blindly, so player-registered names and game defaults (Submarine-1 ...)
                        // coexisted and a character grew 8 submarines. Unmatched names go to the user: pick here or
                        // rename on the character page. Only a character with zero submarines creates from the log name.
                        IReadOnlyList<string> owned = _ownership.SubmarinesOf(group.Key.Character);
                        if (SubmarineRegistration.ShouldCreate(owned))
                        {
                            submarine = new Submarine { CharacterId = group.Key.Character, Name = effective };
                            await _submarines.AddAsync(submarine).ConfigureAwait(true);
                        }
                    }

                    submarineId = submarine?.Id;
                }

                Domain.Records.LootRecord record = LootRecordFactory.Build(
                    group.Key.Character,
                    date,
                    [.. group.Select(x => x.ToEntry())]);

                record.SubmarineId = submarineId;
                pending.Add(record);

                records++;
                total += record.TotalValue;
            }

            // Submit all records at once: a mid-way failure books nothing, never half a batch.
            await _records.AddRangeAsync(pending).ConfigureAwait(true);

            string owners = Labels([.. included
                .Select(x => x.SelectedCharacter)
                .OfType<CharacterRef>()
                .DistinctBy(x => x.Id)]);

            string summary = Loc.Format(
                "records.saved",
                owners,
                $"{date:yyyy-MM-dd}",
                records,
                MoneyWithCompact(total));

            Clear();
            StatusMessage = summary;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            StatusMessage = Loc.Format("records.saveFailed", exception.Message);
        }
    }
}
