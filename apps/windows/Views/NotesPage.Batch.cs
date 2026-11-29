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
        BatchButton.Label = enabled ? Strings.Get(StringKeys.NotesBatchDone) : Strings.Get(StringKeys.NotesBatchButton);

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
        int count = NoteBatchSelection.Count(ViewModel.AllNotes);
        BatchCountTextBlock.Text = Strings.Format(StringKeys.NotesBatchCount, count);
        BatchTagButton.IsEnabled = count > 0;
        BatchMoveButton.IsEnabled = count > 0;
        BatchDeleteButton.IsEnabled = count > 0;

        bool allSelected = NoteBatchSelection.AreAllSelected(ViewModel.AllNotes);
        BatchSelectAllButton.Content = Strings.Get(
            allSelected ? "NotesBatchClearSelection" : "NotesBatchSelectAll");
    }

    private void BatchSelectAllButton_Click(object sender, RoutedEventArgs e)
    {
        NoteBatchSelection.ToggleAll(ViewModel.AllNotes);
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
}
