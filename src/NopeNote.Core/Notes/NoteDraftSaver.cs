using System;
using System.Threading.Tasks;
using NopeNote.Core.Vault;

namespace NopeNote.Core.Notes;

/// <summary>独立窗口保存单篇时的结果反馈。</summary>
public interface INoteDraftSaveObserver
{
    void Saved(NoteDocument document);

    /// <summary>本地文本已写进冲突副本，草稿基准已重基到磁盘最新版。</summary>
    void Conflict(VaultConflictException conflict, string vaultRoot);

    void Failed(Exception exception);
}

/// <summary>
/// 单篇草稿的保存流程：成功就上报文档；冲突时先把草稿基准挪到磁盘最新版
/// （重基失败只记日志），再上报冲突；其它失败直接上报。
/// </summary>
public sealed class NoteDraftSaver
{
    private readonly IVaultStore _store;
    private readonly INoteDraftSaveObserver _observer;
    private readonly INoteSaveLog _log;

    public NoteDraftSaver(IVaultStore store, INoteDraftSaveObserver observer, INoteSaveLog log)
    {
        _store = store;
        _observer = observer;
        _log = log;
    }

    public async Task<bool> SaveAsync(NoteDraft draft, string text)
    {
        try
        {
            NoteDocument updated = await draft.SaveAsync(_store, text);
            _observer.Saved(updated);
            return true;
        }
        catch (VaultConflictException conflict)
        {
            // 本地版本已写进冲突副本；把基准刷新到磁盘最新版，下一次保存不再
            // 重复撞同一个旧 revision。编辑器里的本地文本保持不变。
            try
            {
                await draft.RebaseAsync(_store);
            }
            catch (Exception exception)
            {
                _log.Warn($"conflict rebase failed: {exception.Message}");
            }

            _observer.Conflict(conflict, _store.RootPath);
            return false;
        }
        catch (Exception exception)
        {
            _observer.Failed(exception);
            return false;
        }
    }
}
