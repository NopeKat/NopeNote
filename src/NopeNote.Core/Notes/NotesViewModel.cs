using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using NopeNote.Core.Vault;

namespace NopeNote.Core.Notes;

public sealed class NotesViewModel : INotifyPropertyChanged
{
    private const int ProgressStep = 64;

    private readonly List<Note> _allNotes = new();
    private readonly INoteDisplayText _displayText;

    private IVaultStore? _store;
    private IReadOnlyList<Note> _notes = Array.Empty<Note>();

    public NotesViewModel(INoteDisplayText displayText)
    {
        _displayText = displayText ?? throw new ArgumentNullException(nameof(displayText));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    // 过滤结果整份替换、一次通知，避免清空后逐项添加时触发 N 次集合变更。
    public IReadOnlyList<Note> Notes
    {
        get => _notes;
        private set
        {
            _notes = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Notes)));
        }
    }

    public IVaultStore Store
        => _store ?? throw new InvalidOperationException("the vault store has not been attached yet.");

    public IVaultStore? StoreOrNull => _store;

    public bool IsEmpty => Notes.Count == 0;

    public bool IsLoaded { get; private set; }

    public bool IsLoading { get; private set; }

    public string CurrentQuery { get; private set; } = string.Empty;

    public string? TagFilter { get; private set; }

    public string? FolderFilter { get; private set; }

    public IReadOnlyList<Note> AllNotes => _allNotes;

    public void SetTagFilter(string? tag)
    {
        TagFilter = string.IsNullOrWhiteSpace(tag) ? null : tag;
        ApplyFilter(CurrentQuery);
    }

    public void SetFolderFilter(string? folder)
    {
        FolderFilter = string.IsNullOrWhiteSpace(folder) ? null : folder;
        ApplyFilter(CurrentQuery);
    }

    public IReadOnlyList<string> GetAvailableFolders()
        => NoteCollections.Folders(_allNotes);

    public IReadOnlyList<string> GetAvailableTags()
        => NoteCollections.Tags(_allNotes);

    public void Attach(IVaultStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public async Task LoadAsync(INoteIndex index)
    {
        IsLoading = true;
        try
        {
            var loaded = new List<Note>();
            IReadOnlyList<Note> notes = await NoteRepository.LoadAsync(
                Store,
                index,
                _displayText);
            foreach (Note note in notes)
            {
                loaded.Add(note);
            }

            // Replace the collection only after every note loaded; a failure
            // keeps the previous list instead of leaving an empty page.
            _allNotes.Clear();
            foreach (Note note in loaded)
            {
                _allNotes.Add(note);
            }

            IsLoaded = true;
            ApplyFilter(CurrentQuery);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void ApplyFilter(string query)
    {
        Apply(new NoteQuery
        {
            Text = query,
            Tag = TagFilter,
            Folder = FolderFilter,
        });
    }

    /// <summary>标签、文件夹、时间范围、仅标题和 tag:/folder:/title: 语法。</summary>
    public void ApplySearch(
        string query,
        string? tag,
        string? folder,
        int days,
        bool titleOnly)
    {
        Apply(new NoteQuery
        {
            Text = query,
            Tag = string.IsNullOrWhiteSpace(tag) ? null : tag,
            Folder = string.IsNullOrWhiteSpace(folder) ? null : folder,
            Days = days,
            TitleOnly = titleOnly,
            UseSyntax = true,
        });
    }

    /// <summary>Two-stage search: summary fields cut the candidates first, then
    /// only the rest have their bodies read before the final match.</summary>
    public async Task ApplySearchAsync(
        string query,
        string? tag,
        string? folder,
        int days,
        bool titleOnly,
        Action<int, int>? onProgress,
        CancellationToken cancellationToken)
    {
        var noteQuery = new NoteQuery
        {
            Text = query,
            Tag = string.IsNullOrWhiteSpace(tag) ? null : tag,
            Folder = string.IsNullOrWhiteSpace(folder) ? null : folder,
            Days = days,
            TitleOnly = titleOnly,
            UseSyntax = true,
        };

        var candidates = new List<Note>(_allNotes.Count);
        foreach (Note note in _allNotes)
        {
            if (NoteMatcher.MatchesSummary(noteQuery, note.ToMatchTarget()))
            {
                candidates.Add(note);
            }
        }

        if (noteQuery.RequiresBody && candidates.Count > 0)
        {
            int done = 0;
            foreach (Note note in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await NoteRepository.EnsureBodyAsync(note, Store);
                done++;
                if (done % ProgressStep == 0)
                {
                    onProgress?.Invoke(done, candidates.Count);
                }
            }

            onProgress?.Invoke(done, candidates.Count);
        }

        Apply(noteQuery);
    }

    /// <summary>唯一的求值入口：两个页面都走这里，只是传不同的条件。</summary>
    public void Apply(NoteQuery query)
    {
        CurrentQuery = query.Text;
        Notes = NoteCollections.Filter(_allNotes, query);
    }

    // 只维护数据源，列表重建交给调用方统一做一次（RefreshNotes），
    // 避免新建/删除时在 ViewModel 和页面各过滤一遍。
    public void Add(Note note)
    {
        _allNotes.Insert(0, note);
    }

    public void Remove(Note note)
    {
        _allNotes.Remove(note);
    }
}
