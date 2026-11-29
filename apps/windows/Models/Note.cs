using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.UI.Xaml;
using NopeNote.Core.Notes;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;

namespace NopeNote.Windows.Models;

/// <summary>
/// UI adapter for a vault note. A draft exists only in memory until its first save.
/// 读写编排在 <see cref="NoteRepository"/>；这里只保留数据、草稿状态与属性通知。
/// </summary>
public sealed class Note : INotifyPropertyChanged
{
    private const int ExcerptLimit = 120;

    private string _text = string.Empty;
    private string _excerpt = string.Empty;
    private DateTimeOffset _updated;
    private NoteDraft _draft;
    private bool _isSelected;
    private bool _bodyLoaded;
    private NoteSearchIndex? _index;
    private Visibility _selectionVisibility = Visibility.Collapsed;
    private string _folder = string.Empty;

    public Note()
    {
        IsDraft = true;
        Tags = Array.Empty<string>();
        _bodyLoaded = true;
        _draft = NoteDraft.CreateNew();
    }

    private Note(
        Guid id,
        string text,
        string title,
        IReadOnlyList<string> tags,
        bool pinned,
        string folder,
        DateTimeOffset updated,
        string contentHash = "",
        bool bodyLoaded = true,
        NoteSearchIndex? index = null)
    {
        Id = id;
        _text = text;
        _draft = NoteDraft.Resume(id, text, updated, contentHash);
        _excerpt = BuildExcerpt(text);
        _updated = updated;
        _index = index;
        DisplayTitle = NoteTitle.Display(title);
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

    public string DisplayTitle { get; private set; } = Strings.Get("NotesUntitled");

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
                OnPropertyChanged(nameof(FolderVisibility));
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

    public Visibility SelectionVisibility
    {
        get => _selectionVisibility;
        set
        {
            if (_selectionVisibility != value)
            {
                _selectionVisibility = value;
                OnPropertyChanged();
            }
        }
    }

    public string FolderText => _folder;

    public Visibility FolderVisibility => _folder.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    public string SelectionCheckName => Strings.Get("NotesSelectNote");

    public string TagText => string.Join(" · ", Tags);

    public Visibility TagVisibility => Tags.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

    public Visibility PinVisibility => IsPinned ? Visibility.Visible : Visibility.Collapsed;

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
                OnPropertyChanged(nameof(ExcerptVisibility));
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }
    }

    /// <summary>One-line preview for the list, collapsed while the body is not loaded.</summary>
    public string Excerpt => _excerpt;

    public Visibility ExcerptVisibility
        => _excerpt.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    public DateTime Date => _updated.LocalDateTime;

    public DateTimeOffset Updated => _updated;

    public string ContentHash => _draft.BaseHash;

    public bool HasUnsavedChanges => IsDraft || _draft.IsDirty(Text);

    /// <summary>读写编排要用到的草稿状态；不对外暴露。</summary>
    internal NoteDraft Draft => _draft;

    /// <summary>正文缓存与索引；只由仓储编排读取。</summary>
    internal NoteSearchIndex? Index => _index;

    /// <summary>把扫描得到的摘要包成一个只有摘要、正文待读的笔记。</summary>
    internal static Note FromSummary(NoteSummary summary, NoteSearchIndex index)
    {
        return new Note(
            summary.Id,
            string.Empty,
            summary.Title,
            summary.Tags,
            summary.Pinned,
            summary.Folder,
            summary.Updated,
            bodyLoaded: false,
            index: index);
    }

    /// <summary>
    /// 正文读出后同步摘要字段。传 null 表示只拿到了缓存正文，需要按缓存重建草稿基准。
    /// </summary>
    internal void ApplyLoadedBody(string body, string contentHash, NoteDocument? document)
    {
        _text = body;
        _excerpt = BuildExcerpt(body);
        if (document is not null)
        {
            _draft.Accept(document);
            _updated = document.Summary.Updated;
            DisplayTitle = NoteTitle.Display(document.Summary.Title);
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
        OnPropertyChanged(nameof(ExcerptVisibility));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(Date));
        OnPropertyChanged(nameof(TagText));
        OnPropertyChanged(nameof(TagVisibility));
        OnPropertyChanged(nameof(PinVisibility));
    }

    /// <summary>保存成功后同步内存状态；首次保存的草稿在这里拿到正式 id。</summary>
    internal void ApplySavedDocument(NoteDocument document)
    {
        if (IsDraft)
        {
            Id = document.Summary.Id;
            IsDraft = false;
        }

        _updated = document.Summary.Updated;
        DisplayTitle = NoteTitle.Display(document.Summary.Title);
        Tags = document.Summary.Tags;
        IsPinned = document.Summary.Pinned;
        Folder = document.Summary.Folder;
        OnPropertyChanged(nameof(Date));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(TagText));
        OnPropertyChanged(nameof(TagVisibility));
        OnPropertyChanged(nameof(PinVisibility));
    }

    /// <summary>冲突后基准已挪到磁盘版本，只更新时间戳。</summary>
    internal void ApplyRebasedUpdated(DateTimeOffset updated)
    {
        _updated = updated;
        OnPropertyChanged(nameof(Date));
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

    /// <summary>恢复历史版本后同步内存状态，避免再触发一次多余保存。</summary>
    public void ApplyRestoredDocument(NoteDocument document)
    {
        _draft.Accept(document);
        _text = document.Body;
        _updated = document.Summary.Updated;
        DisplayTitle = NoteTitle.Display(document.Summary.Title);
        Tags = document.Summary.Tags;
        IsPinned = document.Summary.Pinned;
        Folder = document.Summary.Folder;
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Date));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(TagText));
        OnPropertyChanged(nameof(TagVisibility));
        OnPropertyChanged(nameof(PinVisibility));
    }

    private static string DeriveTitle(string text)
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

        return fallback ?? Strings.Get("NotesUntitled");
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
