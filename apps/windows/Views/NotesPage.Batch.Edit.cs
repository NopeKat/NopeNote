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

        TextBox input = new() { PlaceholderText = Strings.Get(StringKeys.NotesTagsPlaceholder) };
        ContentDialog dialog = Dialogs.Prompt(
            XamlRoot,
            Strings.Get(StringKeys.NotesBatchTagTitle),
            input,
            Strings.Get(StringKeys.NotesBatchApply));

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
            PlaceholderText = Strings.Get(StringKeys.NotesFolderPlaceholder),
            Text = notes[0].Folder,
        };
        ContentDialog dialog = Dialogs.Prompt(
            XamlRoot,
            Strings.Get(StringKeys.NotesBatchFolderTitle),
            input,
            Strings.Get(StringKeys.NotesBatchApply));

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
}
