using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using WinRT.Interop;
using StorageFile = Windows.Storage.StorageFile;

namespace NopeNote.Windows.Views;

public sealed partial class NotesPage
{
    private async void BatchDeleteButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHost.RunGuardedAsync(async () =>
        {
            IReadOnlyList<Note> notes = SelectedNotes();
        if (notes.Count == 0)
        {
            return;
        }

        ContentDialog dialog = Dialogs.Confirm(
            XamlRoot,
            Strings.Get(StringKeys.NotesBatchDeleteTitle),
            Strings.Format(StringKeys.NotesBatchDeleteBody, notes.Count),
            Strings.Get(StringKeys.NotesDeleteDialogPrimary),
            ContentDialogButton.Close);

        if (await DialogHost.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            return;
        }

        bool deletingSelected = SelectedNote is not null &&
            notes.Any(note => ReferenceEquals(note, SelectedNote));
        if (deletingSelected && !await SaveSelectionBeforeBatchAsync(notes))
        {
            return;
        }

        int deleted = await new NoteBatchRunner(store, this).DeleteAsync(notes);

        if (deletingSelected &&
            !ViewModel.AllNotes.Any(note => ReferenceEquals(note, SelectedNote)))
        {
            ClearSelection();
        }

        MarkDataChanged();
        RefreshNotes();
        UpdateBatchCount();

        if (deleted == notes.Count)
        {
            ShowSuccess(
                Strings.Get(StringKeys.NotesBatchDeletedTitle),
                Strings.Format(StringKeys.NotesBatchDeletedMessage, deleted));
        }
        }, ShowOperationError);
    }

    void INoteBatchObserver.NoteMissing(Note note)
        => ShowError(
            Strings.Get(StringKeys.NotesNoteDeletedTitle),
            Strings.Get(StringKeys.NotesNoteDeletedMessage),
            RetryOperation.None,
            null);

    void INoteBatchObserver.Conflict(VaultConflictException conflict) => ShowConflict(conflict);

    void INoteBatchObserver.UpdateFailed(Note note, Exception exception)
        => ShowError(
            Strings.Get(StringKeys.NotesMetadataFailedTitle),
            $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
            RetryOperation.None,
            null);

    void INoteBatchObserver.DeleteFailed(Note note, Exception exception)
        => ShowError(
            Strings.Get(StringKeys.NotesDeleteFailedTitle),
            $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
            RetryOperation.None,
            null);

    void INoteBatchObserver.Deleted(Note note) => ViewModel.Remove(note);

    private void ShowOperationError(string message)
    {
        ShowError(
            Strings.Get(StringKeys.NotesSaveFailedTitle),
            message,
            RetryOperation.None,
            null);
    }
}
