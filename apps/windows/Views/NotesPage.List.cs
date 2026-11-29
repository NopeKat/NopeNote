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
    private void RefreshNotes()
    {
        ViewModel.ApplyFilter(string.Empty);
        UpdateListState();
        RefreshTagFilter();
        RefreshFolderFilter();
        RefreshFolderChoices();
        RefreshBacklinks();
        TrySelectPendingNote();
    }

    private void RefreshTagFilter()
    {
        _isUpdatingTagFilter = true;

        string? selected = ViewModel.TagFilter;
        TagFilterComboBox.Items.Clear();
        TagFilterComboBox.Items.Add(CreateTagItem(Strings.Get("NotesAllTags"), null));

        foreach (string tag in ViewModel.GetAvailableTags())
        {
            TagFilterComboBox.Items.Add(CreateTagItem(tag, tag));
        }

        TagFilterComboBox.SelectedIndex = 0;
        if (selected is not null)
        {
            foreach (object entry in TagFilterComboBox.Items)
            {
                if (entry is ComboBoxItem item && string.Equals(item.Tag as string, selected, StringComparison.Ordinal))
                {
                    TagFilterComboBox.SelectedItem = item;
                    break;
                }
            }
        }

        string? effective = (TagFilterComboBox.SelectedItem as ComboBoxItem)?.Tag as string;
        _isUpdatingTagFilter = false;

        if (!string.Equals(effective, ViewModel.TagFilter, StringComparison.Ordinal))
        {
            ViewModel.SetTagFilter(effective);
        }
    }

    private static ComboBoxItem CreateTagItem(string content, string? tag)
    {
        var item = new ComboBoxItem { Content = content };
        if (tag is not null)
        {
            item.Tag = tag;
        }

        return item;
    }

    private void TagFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingTagFilter)
        {
            return;
        }

        string? tag = (TagFilterComboBox.SelectedItem as ComboBoxItem)?.Tag as string;
        ViewModel.SetTagFilter(tag);
        UpdateListState();

        if (SelectedNote is not null && !IsNoteVisible(SelectedNote))
        {
            ClearSelection();
        }

        TrySelectPendingNote();
    }

    private bool IsNoteVisible(Note note)
    {
        foreach (Note visible in ViewModel.Notes)
        {
            if (ReferenceEquals(visible, note))
            {
                return true;
            }
        }

        return false;
    }

    // 本页自己已经更新了列表，同时把版本号对齐，避免下次进入再白刷一遍。
    private void MarkDataChanged()
    {
        _services.Vault.NotifyDataChanged();
        _loadedVersion = _services.Vault.DataVersion;
    }

    private void TrySelectPendingNote()
    {
        if (_pendingNoteId is not Guid noteId || !ViewModel.IsLoaded)
        {
            return;
        }

        _pendingNoteId = null;
        for (int index = 0; index < ViewModel.Notes.Count; index++)
        {
            Note note = ViewModel.Notes[index];
            if (note.Id != noteId)
            {
                continue;
            }

            SelectNote(note);
            int noteIndex = index;
            DispatcherQueue.TryEnqueue(() =>
                NotesItemsView.StartBringItemIntoView(
                    noteIndex,
                    new BringIntoViewOptions { AnimationDesired = false }));
            return;
        }
    }

}
