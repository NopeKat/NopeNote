using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Vault;

namespace NopeNote.Core.Notes;

/// <summary>批量执行时的逐条反馈；界面把这些回调翻译成对话框与列表刷新。</summary>
public interface INoteBatchObserver
{
    /// <summary>读不到笔记：可能已被删除。</summary>
    void NoteMissing(Note note);

    /// <summary>遇到冲突，循环就此中止。</summary>
    void Conflict(VaultConflictException conflict);

    /// <summary>改元数据失败，循环就此中止。</summary>
    void UpdateFailed(Note note, Exception exception);

    /// <summary>删除失败，循环就此中止。</summary>
    void DeleteFailed(Note note, Exception exception);

    /// <summary>删除成功，界面据此把它移出列表。</summary>
    void Deleted(Note note);
}

/// <summary>
/// 批量改元数据与批量删除的循环：逐条读最新版本、带版本号写回、成功后取消勾选。
/// 任何一条失败都停下，已处理的保持结果，由界面决定如何提示。
/// </summary>
public sealed class NoteBatchRunner
{
    private readonly IVaultStore _store;
    private readonly INoteBatchObserver _observer;

    public NoteBatchRunner(IVaultStore store, INoteBatchObserver observer)
    {
        _store = store;
        _observer = observer;
    }

    public async Task ApplyAsync(
        IReadOnlyList<Note> notes,
        Func<Note, IVaultStore, NoteDocument, Task<NoteDocument>> update)
    {
        for (int index = 0; index < notes.Count; index++)
        {
            Note note = notes[index];
            try
            {
                NoteDocument? current = await _store.ReadNoteAsync(note.Id);
                if (current is null)
                {
                    _observer.NoteMissing(note);
                    note.IsSelected = false;
                    continue;
                }

                NoteDocument document = await update(note, _store, current);
                note.ApplyRestoredDocument(document);
                note.IsSelected = false;
            }
            catch (VaultConflictException conflict)
            {
                _observer.Conflict(conflict);
                break;
            }
            catch (Exception exception)
            {
                _observer.UpdateFailed(note, exception);
                break;
            }
        }
    }

    /// <summary>逐条删除，返回实际删掉的条数；草稿直接跳过。</summary>
    public async Task<int> DeleteAsync(IReadOnlyList<Note> notes)
    {
        int deleted = 0;
        foreach (Note note in notes)
        {
            try
            {
                await NoteRepository.DeleteAsync(note, _store);
                _observer.Deleted(note);
                deleted++;
            }
            catch (Exception exception)
            {
                _observer.DeleteFailed(note, exception);
                break;
            }
        }

        return deleted;
    }
}
