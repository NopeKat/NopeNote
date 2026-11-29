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

        string tagsText = TagsEditor.Text;
        string folderText = FolderEditor.Text;
        bool pinInput = PinCheckBox.IsChecked == true;
        List<string> tags = NoteTags.Parse(tagsText);
        bool pinned = pinInput;
        string folder = NoteFolders.Normalize(folderText);
        if (NoteTags.Equal(note.Tags, tags) && pinned == note.IsPinned &&
            string.Equals(folder, note.Folder, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // 先落盘正文，避免这次元数据更新把编辑器里没保存的内容覆盖掉。
        if (!await PersistEditorTextAsync())
        {
            // 正文没有成功落盘时，任何元数据写入都会把编辑器内容换回磁盘旧版。
            return;
        }

        try
        {
            NoteDocument updated = await store.UpdateNoteAsync(
                note.Id,
                tags: tags,
                pinned: pinned,
                expectedUpdated: note.Updated,
                expectedHash: note.ContentHash,
                folder: folder);
            note.ApplyRestoredDocument(updated);
            Bindings.Update();
            UpdateMetadataBar(note);
            MarkDataChanged();
            RefreshNotes();
            SaveStatusTextBlock.Text = Strings.Get("NotesStatusSaved");
        }
        catch (VaultConflictException conflict)
        {
            NoteDocument? current;
            try
            {
                current = await store.ReadNoteAsync(note.Id);
            }
            catch (Exception exception)
            {
                FileLog.Warn($"metadata conflict reload failed: {exception.Message}");
                ShowError(
                    Strings.Get("NotesLoadFailedTitle"),
                    $"{Describe(exception)} {Strings.Get("NotesLoadFailedHint")}",
                    RetryOperation.None,
                    null);
                return;
            }

            if (current is null)
            {
                ClearSelection(persist: false);
                ShowError(
                    Strings.Get("NotesNoteDeletedTitle"),
                    Strings.Get("NotesNoteDeletedMessage"),
                    RetryOperation.None,
                    null);
                return;
            }

            note.ApplyRestoredDocument(current);
            Bindings.Update();
            _isUpdatingMetadata = true;
            try
            {
                TagsEditor.Text = tagsText;
                RefreshFolderEditor(folderText);
                PinCheckBox.IsChecked = pinInput;
            }
            finally
            {
                _isUpdatingMetadata = false;
            }

            ShowConflict(conflict);
        }
        catch (Exception exception)
        {
            UpdateMetadataBar(note);
            ShowError(
                Strings.Get("NotesMetadataFailedTitle"),
                $"{Describe(exception)} {Strings.Get("NotesLoadFailedHint")}",
                RetryOperation.None,
                null);
        }
    }

}
