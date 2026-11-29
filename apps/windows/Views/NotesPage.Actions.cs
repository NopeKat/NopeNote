using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NopeNote.Windows.Views;

public sealed partial class NotesPage : Page
{
    private async void NewNoteButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.Vault.IsWritable)
        {
            ShowError(
                Strings.Get(StringKeys.NotesVaultReadOnlyCreateTitle),
                Strings.Get(StringKeys.NotesVaultReadOnlyCreateMessage),
                RetryOperation.None,
                null,
                InfoBarSeverity.Warning);
            return;
        }

        Note note = NoteRepository.CreateDraft(
            NoteDisplayText.Instance,
            ViewModel.FolderFilter ?? string.Empty);
        if (ViewModel.TagFilter is not null)
        {
            TagFilterComboBox.SelectedIndex = 0;
        }

        ViewModel.Add(note);
        RefreshNotes();
        SelectNote(note);
        NoteEditor.Focus(FocusState.Programmatic);
        await SaveNoteAsync(note);
    }

    private async void DeleteNoteButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedNote is null)
        {
            return;
        }

        ContentDialog dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get(StringKeys.NotesDeleteDialogTitle),
            Content = Strings.Get(StringKeys.NotesDeleteDialogBody),
            PrimaryButtonText = Strings.Get(StringKeys.NotesDeleteDialogPrimary),
            CloseButtonText = Strings.Get(StringKeys.CommonCancel),
            DefaultButton = ContentDialogButton.Close
        };

        ContentDialogResult result = await DialogHost.ShowAsync(dialog);
        if (result != ContentDialogResult.Primary || SelectedNote is null)
        {
            return;
        }

        Note noteToDelete = SelectedNote;
        await DeleteNoteAsync(noteToDelete);
    }

    private void NotesItemsView_ItemInvoked(ItemsView sender, ItemsViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is Note note)
        {
            SelectNote(note);
        }
    }

    private async void NoteEditor_LostFocus(object sender, RoutedEventArgs e)
    {
        await SaveSelectedNoteAsync();
    }

    private async Task SaveSelectedNoteAsync()
    {
        Note? note = SelectedNote;
        if (note is not null)
        {
            await SaveNoteAsync(note);
        }
    }

    private async Task SaveNoteAsync(Note note)
    {
        ClearError();
        await _saveQueue.SaveAsync(note);
    }

    private async Task DeleteNoteAsync(Note note)
    {
        ClearError();

        try
        {
            await NoteRepository.DeleteAsync(note, ViewModel.Store);
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get(StringKeys.NotesDeleteFailedTitle),
                $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
                RetryOperation.DeleteNote,
                note);
            return;
        }

        _saveQueue.CancelPending(note);

        ViewModel.Remove(note);
        MarkDataChanged();
        RefreshNotes();

        if (ReferenceEquals(SelectedNote, note))
        {
            ClearSelection();
        }
    }

}
