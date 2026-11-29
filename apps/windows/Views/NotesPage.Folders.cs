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
    // ---------- 文件夹 ----------

    private void RefreshFolderFilter()
    {
        _isUpdatingFolderFilter = true;

        string? selected = ViewModel.FolderFilter;
        FolderFilterComboBox.Items.Clear();
        FolderFilterComboBox.Items.Add(CreateFolderItem(Strings.Get(StringKeys.NotesAllFolders), null));

        foreach (string folder in ViewModel.GetAvailableFolders())
        {
            FolderFilterComboBox.Items.Add(CreateFolderItem(folder, folder));
        }

        FolderFilterComboBox.SelectedIndex = 0;
        if (selected is not null)
        {
            foreach (object entry in FolderFilterComboBox.Items)
            {
                if (entry is ComboBoxItem item &&
                    string.Equals(item.Tag as string, selected, StringComparison.OrdinalIgnoreCase))
                {
                    FolderFilterComboBox.SelectedItem = item;
                    break;
                }
            }
        }

        string? effective = (FolderFilterComboBox.SelectedItem as ComboBoxItem)?.Tag as string;
        _isUpdatingFolderFilter = false;

        if (!string.Equals(effective, ViewModel.FolderFilter, StringComparison.OrdinalIgnoreCase))
        {
            ViewModel.SetFolderFilter(effective);
        }
    }

    private void RefreshFolderChoices()
    {
        if (_isUpdatingMetadata)
        {
            return;
        }

        _isUpdatingFolderEditor = true;
        string current = SelectedNote?.Folder ?? string.Empty;
        FolderEditor.Items.Clear();
        foreach (string folder in ViewModel.GetAvailableFolders())
        {
            FolderEditor.Items.Add(folder);
        }

        FolderEditor.Text = current;
        _isUpdatingFolderEditor = false;
    }

    private void RefreshFolderEditor(string folder)
    {
        _isUpdatingFolderEditor = true;
        FolderEditor.Items.Clear();
        foreach (string existing in ViewModel.GetAvailableFolders())
        {
            FolderEditor.Items.Add(existing);
        }

        FolderEditor.Text = folder;
        _isUpdatingFolderEditor = false;
    }

    private void FolderFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingFolderFilter)
        {
            return;
        }

        string? folder = (FolderFilterComboBox.SelectedItem as ComboBoxItem)?.Tag as string;
        ViewModel.SetFolderFilter(folder);
        UpdateListState();
        TrySelectPendingNote();
    }

    private async void FolderEditor_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingFolderEditor || _isUpdatingMetadata)
        {
            return;
        }

        string? folder = FolderEditor.SelectedItem as string;
        if (folder is not null && !string.Equals(folder, SelectedNote?.Folder, StringComparison.OrdinalIgnoreCase))
        {
            await SaveNoteMetadataAsync();
        }
    }

    private async void FolderEditor_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingFolderEditor || _isUpdatingMetadata)
        {
            return;
        }

        await SaveNoteMetadataAsync();
    }

    private static ComboBoxItem CreateFolderItem(string text, string? tag)
        => new() { Content = text, Tag = tag };

}
