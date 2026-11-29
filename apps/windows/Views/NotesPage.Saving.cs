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
    private void NoteEditor_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateBodySizeNotice();
        _autoSaveTimer.Stop();

        if (SelectedNote is null ||
            string.Equals(NoteEditor.Text, SelectedNote.Text, StringComparison.Ordinal))
        {
            return;
        }

        _autoSaveTimer.Start();
        _previewTimer.Stop();
        _previewTimer.Start();

        if (!_saveQueue.IsSaving &&
            SaveStatusTextBlock.Text != Strings.Get(StringKeys.NotesStatusNotSaved))
        {
            SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesStatusEdited);
        }
    }

    private void PreviewTimer_Tick(object? sender, object e)
    {
        _previewTimer.Stop();
        RefreshPreviewIfVisible();
    }

    private void UpdateBodySizeNotice()
    {
        bool oversized = NoteBodySize.IsOverNoticeThreshold(NoteEditor.Text);
        if (oversized)
        {
            NoteSizeNoticeTextBlock.Text = Strings.Get(StringKeys.NoteBodyTooLarge);
        }

        NoteSizeNoticeTextBlock.Visibility = oversized ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void AutoSaveTimer_Tick(object? sender, object e)
    {
        _autoSaveTimer.Stop();
        await PersistEditorTextAsync();
    }

    private async Task<bool> PersistEditorTextAsync()
    {
        Note? note = SelectedNote;
        if (note is null)
        {
            return true;
        }

        if (!string.Equals(NoteEditor.Text, note.Text, StringComparison.Ordinal))
        {
            note.Text = NoteEditor.Text;
        }

        await SaveNoteAsync(note);
        return !note.HasUnsavedChanges;
    }


    private void UpdateSaveState()
    {
        SaveProgressRing.IsActive = _saveQueue.IsSaving;
        SaveProgressRing.Visibility = _saveQueue.IsSaving ? Visibility.Visible : Visibility.Collapsed;

        if (_saveQueue.IsSaving)
        {
            SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesStatusSaving);
            return;
        }

        // 保存队列结束时若没有分支写入结果，不能把“正在保存”留在界面上。
        if (SaveStatusTextBlock.Text == Strings.Get(StringKeys.NotesStatusSaving))
        {
            SaveStatusTextBlock.Text = string.Empty;
        }
    }

}
