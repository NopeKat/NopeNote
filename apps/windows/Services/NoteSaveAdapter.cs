using System;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;

namespace NopeNote.Windows.Services;

/// <summary>把 Core 的保存队列接到仓储上；仓库在每次写入时现取，和旧行为一致。</summary>
public sealed class NoteSaveAdapter : INoteSaver
{
    private readonly Func<IVaultStore> _store;

    public NoteSaveAdapter(Func<IVaultStore> store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public Task SaveAsync(Note note)
        => NoteRepository.SaveAsync(note, _store());

    public Task RefreshBaseAsync(Note note)
        => NoteRepository.RefreshBaseAsync(note, _store());
}
