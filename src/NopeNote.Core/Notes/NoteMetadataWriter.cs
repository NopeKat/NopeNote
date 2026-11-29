using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Vault;

namespace NopeNote.Core.Notes;

/// <summary>元数据保存时界面拿到的三条输入，保留原始文本以便冲突后回填。</summary>
public sealed record NoteMetadataInput(string TagsText, string FolderText, bool Pinned)
{
    public IReadOnlyList<string> Tags => NoteTags.Parse(TagsText);

    public string Folder => NoteFolders.Normalize(FolderText);

    /// <summary>与笔记当前值一致（标签按不区分大小写逐个比，文件夹不区分大小写）。</summary>
    public bool Matches(Note note)
        => NoteTags.Equal(note.Tags, Tags) &&
           Pinned == note.IsPinned &&
           string.Equals(Folder, note.Folder, StringComparison.OrdinalIgnoreCase);
}

/// <summary>元数据保存的逐条反馈；界面负责刷新控件与提示。</summary>
public interface INoteMetadataObserver
{
    void Saved(Note note);

    /// <summary>冲突后重读失败，界面按读取失败提示。</summary>
    void ReloadFailed(Exception exception);

    /// <summary>冲突后重读发现笔记已不存在。</summary>
    void NoteGone(Note note);

    /// <summary>已把笔记对齐到磁盘版本，界面需要把输入框回填成原始文本并提示冲突。</summary>
    void Conflict(Note note, VaultConflictException conflict, NoteMetadataInput input);

    void Failed(Note note, Exception exception);
}

/// <summary>
/// 带版本号写回标签、文件夹与置顶；冲突时重读磁盘版本并对齐模型，
/// 其余失败原样上报，不做自动重试。
/// </summary>
public sealed class NoteMetadataWriter
{
    private readonly IVaultStore _store;
    private readonly INoteMetadataObserver _observer;

    public NoteMetadataWriter(IVaultStore store, INoteMetadataObserver observer)
    {
        _store = store;
        _observer = observer;
    }

    public async Task SaveAsync(Note note, NoteMetadataInput input)
    {
        try
        {
            NoteDocument updated = await _store.UpdateNoteAsync(
                note.Id,
                tags: input.Tags,
                pinned: input.Pinned,
                expectedUpdated: note.Updated,
                expectedHash: note.ContentHash,
                folder: input.Folder);
            note.ApplyRestoredDocument(updated);
            _observer.Saved(note);
        }
        catch (VaultConflictException conflict)
        {
            NoteDocument? current;
            try
            {
                current = await _store.ReadNoteAsync(note.Id);
            }
            catch (Exception exception)
            {
                _observer.ReloadFailed(exception);
                return;
            }

            if (current is null)
            {
                _observer.NoteGone(note);
                return;
            }

            note.ApplyRestoredDocument(current);
            _observer.Conflict(note, conflict, input);
        }
        catch (Exception exception)
        {
            _observer.Failed(note, exception);
        }
    }
}
