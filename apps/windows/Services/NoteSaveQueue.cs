using System;
using System.Threading.Tasks;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Models;

namespace NopeNote.Windows.Services;

/// <summary>
/// 串行保存队列：同一时刻只跑一个保存，期间到来的请求只记成「下一次要保存的笔记」。
/// 冲突后的基准重基与失败记录留在队列里，界面反馈交给 <see cref="INoteSaveObserver"/>。
/// 每个编辑器（笔记页、独立窗口、快速采集）各持有一份，互不阻塞。
/// </summary>
public sealed class NoteSaveQueue
{
    private readonly INoteSaveObserver _observer;

    private bool _isSaving;
    private Note? _pendingNote;
    private TaskCompletionSource<bool>? _completion;

    public NoteSaveQueue(INoteSaveObserver observer)
    {
        _observer = observer ?? throw new ArgumentNullException(nameof(observer));
    }

    /// <summary>有保存在跑时，之后的保存请求会并入这一轮，不另起队列。</summary>
    public bool IsSaving => _isSaving;

    /// <summary>
    /// 保存并在必要时等待当前队列结束。仓储在每一轮循环里现取，
    /// 与旧实现每次保存都读一次 <c>ViewModel.Store</c> 的行为一致。
    /// </summary>
    public async Task SaveAsync(Note note, Func<IVaultStore> store)
    {
        if (_isSaving)
        {
            _pendingNote = note;
            if (_completion is not null)
            {
                await _completion.Task;
            }

            return;
        }

        _completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await RunAsync(note, store);
        }
        finally
        {
            _completion.TrySetResult(true);
            _completion = null;
        }
    }

    /// <summary>笔记被删除时，丢掉还没轮到它的那次保存。</summary>
    public void CancelPending(Note note)
    {
        if (ReferenceEquals(_pendingNote, note))
        {
            _pendingNote = null;
        }
    }

    /// <summary>等队列彻底空闲；等待期间不占用界面线程。</summary>
    public async Task WaitIdleAsync()
    {
        while (_isSaving)
        {
            await Task.Delay(50);
        }
    }

    private async Task RunAsync(Note note, Func<IVaultStore> store)
    {
        _isSaving = true;
        _observer.SaveStarted();

        try
        {
            Note? current = note;
            while (current is not null)
            {
                _pendingNote = null;

                try
                {
                    bool hadUnsavedChanges = current.HasUnsavedChanges;
                    await NoteRepository.SaveAsync(current, store());

                    _observer.NoteSaved(current, hadUnsavedChanges);
                }
                catch (VaultConflictException conflict)
                {
                    _observer.NoteNotSaved(current);

                    // 冲突副本已保存本地内容；把基准挪到磁盘最新版，避免同一窗口
                    // 之后每次保存都拿着过期 token 再冲突一次。
                    try
                    {
                        await NoteRepository.RefreshBaseAsync(current, store());
                    }
                    catch (Exception exception)
                    {
                        FileLog.Warn($"conflict rebase failed: {exception.Message}");
                    }

                    _observer.NoteConflict(current, conflict);
                }
                catch (Exception exception)
                {
                    FileLog.Error($"save note failed: {exception.Message}", exception);
                    _observer.NoteNotSaved(current);
                    _observer.NoteSaveFailed(current, exception);
                }

                current = _pendingNote;
            }
        }
        finally
        {
            _isSaving = false;
            _observer.SaveFinished();
        }
    }
}
