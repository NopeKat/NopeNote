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

public sealed partial class NotesPage : INoteMetadataObserver
{
    private void UpdateMetadataBar(Note? note)
    {
        if (note is null)
        {
            NoteMetaBar.Visibility = Visibility.Collapsed;
            return;
        }

        _isUpdatingMetadata = true;
        TagsEditor.Text = string.Join(", ", note.Tags);
        RefreshFolderEditor(note.Folder);
        PinCheckBox.IsChecked = note.IsPinned;
        NoteMetaBar.Visibility = Visibility.Visible;
        _isUpdatingMetadata = false;
    }

    private async void TagsEditor_LostFocus(object sender, RoutedEventArgs e)
    {
        await SaveNoteMetadataAsync();
    }

    private async void PinCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingMetadata)
        {
            return;
        }

        await SaveNoteMetadataAsync();
    }

    private async Task SaveNoteMetadataAsync()
    {
        Note? note = SelectedNote;
        IVaultStore? store = _services.Vault.Store;
        if (note is null || note.IsDraft || store is null || _isUpdatingMetadata ||
            !store.Capabilities.Writable)
        {
            return;
        }

        NoteMetadataInput input = new(
            TagsEditor.Text,
            FolderEditor.Text,
            PinCheckBox.IsChecked == true);
        if (input.Matches(note))
        {
            return;
        }

        // 先落盘正文，避免这次元数据更新把编辑器里没保存的内容覆盖掉。
        if (!await PersistEditorTextAsync())
        {
            // 正文没有成功落盘时，任何元数据写入都会把编辑器内容换回磁盘旧版。
            return;
        }

        await new NoteMetadataWriter(store, this).SaveAsync(note, input);
    }

    void INoteMetadataObserver.Saved(Note note)
    {
        Bindings.Update();
        UpdateMetadataBar(note);
        MarkDataChanged();
        RefreshNotes();
        SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesStatusSaved);
    }

    void INoteMetadataObserver.ReloadFailed(Exception exception)
    {
        FileLog.Warn($"metadata conflict reload failed: {exception.Message}");
        ShowError(
            Strings.Get(StringKeys.NotesLoadFailedTitle),
            $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
            RetryOperation.None,
            null);
    }

    void INoteMetadataObserver.NoteGone(Note note)
    {
        ClearSelection(persist: false);
        ShowError(
            Strings.Get(StringKeys.NotesNoteDeletedTitle),
            Strings.Get(StringKeys.NotesNoteDeletedMessage),
            RetryOperation.None,
            null);
    }

    void INoteMetadataObserver.Conflict(
        Note note,
        VaultConflictException conflict,
        NoteMetadataInput input)
    {
        Bindings.Update();
        _isUpdatingMetadata = true;
        try
        {
            TagsEditor.Text = input.TagsText;
            RefreshFolderEditor(input.FolderText);
            PinCheckBox.IsChecked = input.Pinned;
        }
        finally
        {
            _isUpdatingMetadata = false;
        }

        ShowConflict(conflict);
    }

    void INoteMetadataObserver.Failed(Note note, Exception exception)
    {
        UpdateMetadataBar(note);
        ShowError(
            Strings.Get(StringKeys.NotesMetadataFailedTitle),
            $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
            RetryOperation.None,
            null);
    }

}
