using System;
using NopeNote.Core.Vault;
using NopeNote.Windows.Models;

namespace NopeNote.Windows.Services;

/// <summary>保存队列向宿主报告的时机；界面反馈留在页面，队列只管顺序与结果。</summary>
public interface INoteSaveObserver
{
    void SaveStarted();

    void SaveFinished();

    void NoteSaved(Note note, bool hadUnsavedChanges);

    void NoteNotSaved(Note note);

    void NoteConflict(Note note, VaultConflictException conflict);

    void NoteSaveFailed(Note note, Exception exception);
}
