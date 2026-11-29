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

public sealed partial class NotesPage : INoteBatchObserver
{
    // ---------- 批量操作 ----------

    private void BatchButton_Click(object sender, RoutedEventArgs e)
        => SetBatchMode(!_batchMode);

    private void BatchCancelButton_Click(object sender, RoutedEventArgs e)
        => SetBatchMode(false);

    private void SetBatchMode(bool enabled)
    {
        _batchMode = enabled;
        BatchBar.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        BatchButton.Label = enabled ? Strings.Get("NotesBatchDone") : Strings.Get("NotesBatchButton");

        foreach (Note note in ViewModel.AllNotes)
        {
            if (enabled)
            {
                note.PropertyChanged += Note_SelectionChanged;
            }
            else
            {
                note.PropertyChanged -= Note_SelectionChanged;
                note.IsSelected = false;
            }

            note.ShowSelection = enabled;
        }

        UpdateBatchCount();
    }

    private void Note_SelectionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Note.IsSelected))
        {
            UpdateBatchCount();
        }
    }

    private void UpdateBatchCount()
    {
        int count = ViewModel.AllNotes.Count(note => note.IsSelected);
        BatchCountTextBlock.Text = Strings.Format("NotesBatchCount", count);
        BatchTagButton.IsEnabled = count > 0;
        BatchMoveButton.IsEnabled = count > 0;
        BatchDeleteButton.IsEnabled = count > 0;

        bool allSelected = ViewModel.AllNotes.Count > 0 &&
            ViewModel.AllNotes.All(note => note.IsSelected);
        BatchSelectAllButton.Content = Strings.Get(
            allSelected ? "NotesBatchClearSelection" : "NotesBatchSelectAll");
    }

    private void BatchSelectAllButton_Click(object sender, RoutedEventArgs e)
    {
        bool allSelected = ViewModel.AllNotes.Count > 0 &&
            ViewModel.AllNotes.All(note => note.IsSelected);

        foreach (Note note in ViewModel.AllNotes)
        {
            note.IsSelected = !allSelected;
        }
    }

    private IReadOnlyList<Note> SelectedNotes()
        => ViewModel.AllNotes.Where(note => note.IsSelected).ToList();

    private async Task<bool> SaveSelectionBeforeBatchAsync(IReadOnlyList<Note> notes)
    {
        Note? selected = SelectedNote;
        if (selected is null ||
            !notes.Any(note => ReferenceEquals(note, selected)))
        {
            return true;
        }

        await SaveSelectedNoteAsync();
        return !selected.HasUnsavedChanges;
    }

    private async void BatchTagButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHost.RunGuardedAsync(async () =>
        {
            IReadOnlyList<Note> notes = SelectedNotes();
        if (notes.Count == 0)
        {
            return;
        }

        if (!await SaveSelectionBeforeBatchAsync(notes))
        {
            return;
        }

        TextBox input = new() { PlaceholderText = Strings.Get("NotesTagsPlaceholder") };
        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("NotesBatchTagTitle"),
            Content = input,
            PrimaryButtonText = Strings.Get("NotesBatchApply"),
            CloseButtonText = Strings.Get("CommonCancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        if (await DialogHost.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        List<string> added = NoteTags.Parse(input.Text);
        if (added.Count == 0)
        {
            return;
        }

        await RunBatchUpdateAsync(notes, (note, store, current) =>
            store.UpdateNoteAsync(
                note.Id,
                tags: NoteTags.Merge(note.Tags, added),
                folder: note.Folder,
                expectedUpdated: current.Summary.Updated,
                expectedHash: current.ContentHash));
        }, ShowOperationError);
    }

    private async void BatchFolderButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHost.RunGuardedAsync(async () =>
        {
            IReadOnlyList<Note> notes = SelectedNotes();
        if (notes.Count == 0)
        {
            return;
        }

        if (!await SaveSelectionBeforeBatchAsync(notes))
        {
            return;
        }

        TextBox input = new()
        {
            PlaceholderText = Strings.Get("NotesFolderPlaceholder"),
            Text = notes[0].Folder,
        };        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("NotesBatchFolderTitle"),
            Content = input,
            PrimaryButtonText = Strings.Get("NotesBatchApply"),
            CloseButtonText = Strings.Get("CommonCancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        if (await DialogHost.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        string folder = NoteFolders.Normalize(input.Text);
        await RunBatchUpdateAsync(notes, (note, store, current) =>
            store.UpdateNoteAsync(
                note.Id,
                tags: note.Tags,
                pinned: note.IsPinned,
                folder: folder,
                expectedUpdated: current.Summary.Updated,
                expectedHash: current.ContentHash));
        }, ShowOperationError);
    }

    private async Task RunBatchUpdateAsync(
        IReadOnlyList<Note> notes,
        Func<Note, IVaultStore, NoteDocument, Task<NoteDocument>> update)
    {
        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            return;
        }

        await new NoteBatchRunner(store, this).ApplyAsync(notes, update);

        MarkDataChanged();
        RefreshNotes();
        UpdateBatchCount();
    }

    private async void BatchDeleteButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHost.RunGuardedAsync(async () =>
        {
            IReadOnlyList<Note> notes = SelectedNotes();
        if (notes.Count == 0)
        {
            return;
        }

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("NotesBatchDeleteTitle"),
            Content = Strings.Format("NotesBatchDeleteBody", notes.Count),
            PrimaryButtonText = Strings.Get("NotesDeleteDialogPrimary"),
            CloseButtonText = Strings.Get("CommonCancel"),
            DefaultButton = ContentDialogButton.Close,
        };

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
                Strings.Get("NotesBatchDeletedTitle"),
                Strings.Format("NotesBatchDeletedMessage", deleted));
        }
        }, ShowOperationError);
    }

    void INoteBatchObserver.NoteMissing(Note note)
        => ShowError(
            Strings.Get("NotesNoteDeletedTitle"),
            Strings.Get("NotesNoteDeletedMessage"),
            RetryOperation.None,
            null);

    void INoteBatchObserver.Conflict(VaultConflictException conflict) => ShowConflict(conflict);

    void INoteBatchObserver.UpdateFailed(Note note, Exception exception)
        => ShowError(
            Strings.Get("NotesMetadataFailedTitle"),
            $"{Describe(exception)} {Strings.Get("NotesLoadFailedHint")}",
            RetryOperation.None,
            null);

    void INoteBatchObserver.DeleteFailed(Note note, Exception exception)
        => ShowError(
            Strings.Get("NotesDeleteFailedTitle"),
            $"{Describe(exception)} {Strings.Get("NotesLoadFailedHint")}",
            RetryOperation.None,
            null);

    void INoteBatchObserver.Deleted(Note note) => ViewModel.Remove(note);

    private void ShowOperationError(string message)
    {
        ShowError(
            Strings.Get("NotesSaveFailedTitle"),
            message,
            RetryOperation.None,
            null);
    }

}
