using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using NopeNote.Windows.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NopeNote.Windows.Views;

public sealed partial class NotesPage : Page
{

    private async void SelectNote(Note note)
    {
        _autoSaveTimer.Stop();
        await PersistEditorTextAsync();

        // Rapid list clicks must not select an older note after a slower load.
        int version = ++_selectionVersion;

        if (!note.IsBodyLoaded)
        {
            NoteEditor.IsEnabled = false;
            try
            {
                await NoteRepository.EnsureBodyAsync(note, ViewModel.Store);
            }
            catch (Exception exception)
            {
                if (version == _selectionVersion)
                {
                    SaveStatusTextBlock.Text = exception.Message;
                }

                return;
            }

            if (version != _selectionVersion)
            {
                return;
            }
        }

        SelectedNote = note;
        _services.Shell.LastNoteId = note.Id;
        NoteEditor.IsEnabled = true;
        ApplyWritableState(_services.Vault.IsWritable);
        NoteDateTextBlock.Text = note.Date.ToString("g");
        DeleteNoteButton.IsEnabled = _services.Vault.IsWritable;
        HistoryButton.Visibility = Visibility.Visible;
        UpdateMetadataBar(note);
        OnNoteSelected(note);
        SaveStatusTextBlock.Text = string.Empty;
        Bindings.Update();
        ApplyLayout(ActualWidth < NarrowWidthThreshold);
    }

    private void ClearSelection(bool persist = true)
    {
        _selectionVersion++;
        _autoSaveTimer.Stop();
        if (persist)
        {
            _ = PersistEditorTextAsync();
        }
        SelectedNote = null;
        if (_services is not null)
        {
            _services.Shell.LastNoteId = null;
        }
        NoteEditor.IsEnabled = false;
        NoteEditor.Text = string.Empty;
        NoteDateTextBlock.Text = Strings.Get("NotesSelectPlaceholder");
        DeleteNoteButton.IsEnabled = false;
        HistoryButton.Visibility = Visibility.Collapsed;
        UpdateMetadataBar(null);
        OnNoteSelected(null);
        SaveStatusTextBlock.Text = string.Empty;
        Bindings.Update();
        ApplyLayout(ActualWidth < NarrowWidthThreshold);
    }

    private void BackToListButton_Click(object sender, RoutedEventArgs e)
    {
        ClearSelection();
    }

    private void UpdateListState()
    {
        bool isLoading = _isLoadingNotes || ViewModel.IsLoading;
        NotesLoadingRing.IsActive = isLoading;
        NotesLoadingRing.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
        NotesItemsView.Visibility = isLoading || ViewModel.IsEmpty
            ? Visibility.Collapsed
            : Visibility.Visible;
        EmptyStateTextBlock.Visibility = isLoading || !ViewModel.IsEmpty
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (!isLoading)
        {
            EmptyStateTextBlock.Text = Strings.Get("NotesEmptyDefault");
        }
    }

    internal bool HasUnsavedWork()
    {
        Note? note = SelectedNote;
        if (note is null)
        {
            return false;
        }

        // 文本框还没失焦时，输入还停留在控件里，也要算作未保存内容。
        return NoteEditor.Text != note.Text || note.HasUnsavedChanges;
    }

    internal async Task<bool> FlushBeforeCloseAsync()
    {
        _autoSaveTimer.Stop();

        for (int attempt = 0; attempt < 3; attempt++)
        {
            await _saveQueue.WaitIdleAsync();

            Note? note = SelectedNote;
            if (note is null)
            {
                return true;
            }

            if (NoteEditor.Text != note.Text)
            {
                note.Text = NoteEditor.Text;
            }

            if (!note.HasUnsavedChanges)
            {
                return true;
            }

            await SaveNoteAsync(note);
        }

        return !HasUnsavedWork();
    }

}
