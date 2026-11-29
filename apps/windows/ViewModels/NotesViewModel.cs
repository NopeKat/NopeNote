using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;

namespace NopeNote.Windows.ViewModels;

public sealed class NotesViewModel : INotifyPropertyChanged
{
    private const int ProgressStep = 64;

    private readonly List<Note> _allNotes = new();

    private IVaultStore? _store;
    private IReadOnlyList<Note> _notes = Array.Empty<Note>();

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
    {
        var folders = new List<string>();
        foreach (Note note in _allNotes)
        {
            string path = note.Folder;
            while (path.Length > 0)
            {
                if (!folders.Exists(existing =>
                        string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)))
                {
                    folders.Add(path);
                }

                int separator = path.LastIndexOf('/');
                path = separator > 0 ? path[..separator] : string.Empty;
            }
        }

        folders.Sort(StringComparer.OrdinalIgnoreCase);
        return folders;
    }

    public IReadOnlyList<string> GetAvailableTags()
    {
        var tags = new List<string>();
        foreach (Note note in _allNotes)
        {
            foreach (string tag in note.Tags)
            {
                if (!tags.Exists(existing =>
                        string.Equals(existing, tag, StringComparison.OrdinalIgnoreCase)))
                {
                    tags.Add(tag);
                }
            }
        }

        tags.Sort(StringComparer.OrdinalIgnoreCase);
        return tags;
    }

    public void Attach(IVaultStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public async Task LoadAsync(NoteSearchIndex index)
    {
        IsLoading = true;
        try
        {
            var loaded = new List<Note>();
            IReadOnlyList<Note> notes = await NoteRepository.LoadAsync(
                Store,
                index,
                NoteDisplayText.Instance);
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
            if (NoteMatcher.MatchesSummary(noteQuery, ToMatchTarget(note)))
            {
                candidates.Add(note);
            }
        }

        if (NeedsBody(noteQuery) && candidates.Count > 0)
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

    /// <summary>Only a non-empty keyword outside title-only mode needs the body.</summary>
    private static bool NeedsBody(NoteQuery query)
        => !string.IsNullOrWhiteSpace(query.Text) && !query.TitleOnly;

    /// <summary>把界面模型投影成 Core 需要的只读快照，求值规则全部在 NoteMatcher。</summary>
    private static NoteMatchTarget ToMatchTarget(Note note)
        => new(note.DisplayTitle, note.Text, note.Tags, note.Folder, note.Updated);

    /// <summary>唯一的求值入口：两个页面都走这里，只是传不同的条件。</summary>
    public void Apply(NoteQuery query)
    {
        CurrentQuery = query.Text;

        var pinned = new List<Note>(_allNotes.Count);
        var others = new List<Note>(_allNotes.Count);

        foreach (Note note in _allNotes)
        {
            if (!NoteMatcher.Matches(query, ToMatchTarget(note)))
            {
                continue;
            }

            (note.IsPinned ? pinned : others).Add(note);
        }

        // 列表顺序本身是“最近更新在前”，这里只把置顶的一组提到最前面。
        pinned.AddRange(others);
        Notes = pinned;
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
