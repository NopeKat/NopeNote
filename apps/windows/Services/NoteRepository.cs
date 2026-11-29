using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;

namespace NopeNote.Windows.Services;

/// <summary>
/// 笔记读写的编排点：扫描摘要、按需读正文、保存、删除、冲突重基。
/// 模型只保留状态与通知，页面与保存队列只负责调用；这一层不碰任何界面对象。
/// </summary>
public static class NoteRepository
{
    /// <summary>新建只在内存里的草稿；首次保存时才写入仓库。</summary>
    public static Note CreateDraft(string folder)
    {
        Note note = new Note(NoteDisplayText.Instance);
        note.Folder = folder;
        return note;
    }

    /// <summary>只读摘要建列表；正文留到打开笔记或用查询需要时再读。</summary>
    public static async Task<IReadOnlyList<Note>> LoadAsync(IVaultStore store, NoteSearchIndex index)
    {
        NoteScanResult scan = await store.ScanNotesAsync();
        index.Configure(store.RootPath, scan.Notes.Count);

        var notes = new List<Note>(scan.Notes.Count);
        var seen = new HashSet<Guid>();

        foreach (NoteSummary summary in scan.Notes)
        {
            seen.Add(summary.Id);
            notes.Add(Note.FromSummary(summary, index, NoteDisplayText.Instance));
        }

        index.Prune(seen);
        _ = index.SaveAsync();
        return notes;
    }

    /// <summary>Reads the body once (cache first) and refreshes the summary fields.</summary>
    public static async Task EnsureBodyAsync(Note note, IVaultStore store)
    {
        if (note.IsBodyLoaded)
        {
            return;
        }

        string? cachedBody = note.Cache?.TryGetBody(note.Id, note.Updated);
        string? cachedHash = note.Cache?.TryGetContentHash(note.Id, note.Updated);
        NoteDocument? document = null;

        string body;
        string contentHash;
        if (cachedBody is null || cachedHash is null)
        {
            document = await store.ReadNoteAsync(note.Id);
            if (document is null)
            {
                return;
            }

            body = document.Body;
            contentHash = document.ContentHash;
            note.Cache?.Remember(note.Id, document.Summary.Updated, document.Body, document.ContentHash);
        }
        else
        {
            body = cachedBody;
            contentHash = cachedHash;
        }

        note.ApplyLoadedBody(body, contentHash, document);
    }

    /// <summary>
    /// 保存当前编辑内容。正文从未加载过的笔记不写盘，否则会用空文本覆盖文件；
    /// 没有未保存内容时也不重复写。
    /// </summary>
    public static async Task SaveAsync(Note note, IVaultStore store)
    {
        if (!note.IsBodyLoaded || !note.HasUnsavedChanges)
        {
            return;
        }

        NoteDocument document = await note.Draft.SaveAsync(store, note.Text, note.IsDraft ? note.Folder : null);
        note.ApplySavedDocument(document);
    }

    /// <summary>草稿只存在于内存，不需要移入回收站。</summary>
    public static async Task DeleteAsync(Note note, IVaultStore store)
    {
        if (note.IsDraft)
        {
            return;
        }

        await store.TrashNoteAsync(note.Id);
    }

    /// <summary>冲突后把草稿基准挪到磁盘最新版本，保留编辑器里的文本。</summary>
    public static async Task RefreshBaseAsync(Note note, IVaultStore store)
    {
        NoteDocument? document = await note.Draft.RebaseAsync(store);
        if (document is null)
        {
            return;
        }

        note.ApplyRebasedUpdated(document.Summary.Updated);
    }
}
