using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;

namespace NopeNote.Core.Notes;

/// <summary>
/// One note as the interface binds it: summary fields, body, draft state and
/// change notifications. No WinUI types and no app services are referenced here,
/// so the model can be constructed and exercised from unit tests.
/// 读写编排在 NoteRepository；本地化文案由 <see cref="INoteDisplayText"/> 提供。
/// </summary>
public sealed class Note : INotifyPropertyChanged
{
    private const int ExcerptLimit = 120;

    private const string UntitledSentinel = "(Untitled note)";
    private const string BrokenSentinel = "(Broken note)";
    private const string UnreadableSentinel = "(Unreadable note)";

    private readonly INoteDisplayText _displayText;

    private string _text = string.Empty;
    private string _excerpt = string.Empty;
    private DateTimeOffset _updated;
    private NoteDraft _draft;
    private bool _isSelected;
    private bool _showSelection;
    private bool _bodyLoaded;
    private INoteBodyCache? _cache;
    private string _folder = string.Empty;

    /// <summary>A draft that exists only in memory until its first save.</summary>
    public Note(INoteDisplayText displayText)
    {
        _displayText = displayText ?? throw new ArgumentNullException(nameof(displayText));
        IsDraft = true;
        Tags = Array.Empty<string>();
        _bodyLoaded = true;
        _draft = NoteDraft.CreateNew();
        DisplayTitle = displayText.Untitled;
    }

    private Note(
        INoteDisplayText displayText,
        Guid id,
        string text,
        string title,
        IReadOnlyList<string> tags,
        bool pinned,
        string folder,
        DateTimeOffset updated,
        INoteBodyCache? cache,
        string contentHash = "",
        bool bodyLoaded = true)
    {
        _displayText = displayText ?? throw new ArgumentNullException(nameof(displayText));
        Id = id;
        _text = text;
        _draft = NoteDraft.Resume(id, text, updated, contentHash);
        _excerpt = BuildExcerpt(text);
        _updated = updated;
        _cache = cache;
        DisplayTitle = Localize(title);
        Tags = tags;
        IsPinned = pinned;
        Folder = folder;
        IsDraft = false;
        _bodyLoaded = bodyLoaded;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; private set; }

    public bool IsDraft { get; private set; }

    /// <summary>False while the list only holds the summary; reading the body is deferred.</summary>
    public bool IsBodyLoaded => _bodyLoaded;

    public string DisplayTitle { get; private set; }

    public IReadOnlyList<string> Tags { get; private set; }

    public bool IsPinned { get; private set; }

    public string Folder
    {
        get => _folder;
        set
        {
            if (!string.Equals(_folder, value, StringComparison.Ordinal))
            {
                _folder = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FolderText));
                OnPropertyChanged(nameof(HasFolder));
            }
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>批量模式下是否显示勾选框；界面用转换器把它变成可见性。</summary>
    public bool ShowSelection
    {
        get => _showSelection;
        set
        {
            if (_showSelection != value)
            {
                _showSelection = value;
                OnPropertyChanged();
            }
        }
    }

    public string FolderText => _folder;

    public bool HasFolder => _folder.Length != 0;

    public string SelectionCheckName => _displayText.SelectionCheckName;

    public string TagText => string.Join(" · ", Tags);

    public bool HasTags => Tags.Count != 0;

    public string Text
    {
        get => _text;
        set
        {
            if (_text != value)
            {
                _text = value;
                _excerpt = BuildExcerpt(value);
                DisplayTitle = DeriveTitle(value);
                OnPropertyChanged();
                OnPropertyChanged(nameof(Excerpt));
                OnPropertyChanged(nameof(HasExcerpt));
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }
    }

    /// <summary>One-line preview for the list, collapsed while the body is not loaded.</summary>
    public string Excerpt => _excerpt;

    public bool HasExcerpt => _excerpt.Length != 0;

    public DateTime Date => _updated.LocalDateTime;

    public DateTimeOffset Updated => _updated;

    public string ContentHash => _draft.BaseHash;

    public bool HasUnsavedChanges => IsDraft || _draft.IsDirty(Text);

    /// <summary>保存与冲突重基用的草稿状态。</summary>
    public NoteDraft Draft => _draft;

    /// <summary>正文缓存；只由仓储编排读取。</summary>
    public INoteBodyCache? Cache => _cache;

    /// <summary>把扫描得到的摘要包成一个只有摘要、正文待读的笔记。</summary>
    public static Note FromSummary(
        NoteSummary summary,
        INoteBodyCache? cache,
        INoteDisplayText displayText)
    {
        return new Note(
            displayText,
            summary.Id,
            string.Empty,
            summary.Title,
            summary.Tags,
            summary.Pinned,
            summary.Folder,
            summary.Updated,
            cache,
            bodyLoaded: false);
    }

    /// <summary>
    /// 正文读出后同步摘要字段。传 null 表示只拿到了缓存正文，需要按缓存重建草稿基准。
    /// </summary>
    public void ApplyLoadedBody(string body, string contentHash, NoteDocument? document)
    {
        _text = body;
        _excerpt = BuildExcerpt(body);
        if (document is not null)
        {
            _draft.Accept(document);
            _updated = document.Summary.Updated;
            DisplayTitle = Localize(document.Summary.Title);
            Tags = document.Summary.Tags;
            IsPinned = document.Summary.Pinned;
            Folder = document.Summary.Folder;
        }
        else
        {
            _draft = NoteDraft.Resume(Id, body, _updated, contentHash);
        }

        _bodyLoaded = true;
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Excerpt));
        OnPropertyChanged(nameof(HasExcerpt));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(Date));
        OnPropertyChanged(nameof(TagText));
        OnPropertyChanged(nameof(HasTags));
        OnPropertyChanged(nameof(IsPinned));
    }

    /// <summary>保存成功后同步内存状态；首次保存的草稿在这里拿到正式 id。</summary>
    public void ApplySavedDocument(NoteDocument document)
    {
        _draft.Accept(document);

        if (IsDraft)
        {
            Id = document.Summary.Id;
            IsDraft = false;
        }

        _updated = document.Summary.Updated;
        DisplayTitle = Localize(document.Summary.Title);
        Tags = document.Summary.Tags;
        IsPinned = document.Summary.Pinned;
        Folder = document.Summary.Folder;
        OnPropertyChanged(nameof(Date));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(TagText));
        OnPropertyChanged(nameof(HasTags));
        OnPropertyChanged(nameof(IsPinned));
    }

    /// <summary>冲突后基准已挪到磁盘版本，只更新时间戳。</summary>
    public void ApplyRebasedUpdated(DateTimeOffset updated)
    {
        _updated = updated;
        OnPropertyChanged(nameof(Date));
    }

    /// <summary>恢复历史版本后同步内存状态，避免再触发一次多余保存。</summary>
    public void ApplyRestoredDocument(NoteDocument document)
    {
        _draft.Accept(document);
        _text = document.Body;
        _updated = document.Summary.Updated;
        DisplayTitle = Localize(document.Summary.Title);
        Tags = document.Summary.Tags;
        IsPinned = document.Summary.Pinned;
        Folder = document.Summary.Folder;
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Date));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(TagText));
        OnPropertyChanged(nameof(HasTags));
        OnPropertyChanged(nameof(IsPinned));
    }

    /// <summary>把笔记投影成匹配用的只读快照，求值规则全在 <see cref="NoteMatcher"/>。</summary>
    public NoteMatchTarget ToMatchTarget()
        => new(DisplayTitle, Text, Tags, Folder, Updated);

    /// <summary>Core 用语言中立占位符表示空标题与损坏标题，界面层负责换成本地文案。</summary>
    private string Localize(string? title)
    {
        if (string.IsNullOrWhiteSpace(title) || string.Equals(title, UntitledSentinel, StringComparison.Ordinal))
        {
            return _displayText.Untitled;
        }

        if (string.Equals(title, BrokenSentinel, StringComparison.Ordinal))
        {
            return _displayText.Broken;
        }

        if (string.Equals(title, UnreadableSentinel, StringComparison.Ordinal))
        {
            return _displayText.Unreadable;
        }

        return title;
    }

    /// <summary>Collapses markdown line breaks into one line and trims it.</summary>
    private static string BuildExcerpt(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(ExcerptLimit + 8);
        foreach (string line in body.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(trimmed);
            if (builder.Length >= ExcerptLimit)
            {
                break;
            }
        }

        return builder.Length <= ExcerptLimit
            ? builder.ToString()
            : builder.ToString(0, ExcerptLimit) + "…";
    }

    private string DeriveTitle(string text)
    {
        string? fallback = null;
        foreach (string line in text.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.StartsWith("# ", StringComparison.Ordinal))
            {
                return trimmed[2..].Trim();
            }

            if (fallback is null)
            {
                string plain = trimmed.TrimStart('-', '*', '>', '#', ' ');
                fallback = plain.Length <= 80 ? plain : plain[..80];
            }
        }

        return fallback ?? _displayText.Untitled;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
