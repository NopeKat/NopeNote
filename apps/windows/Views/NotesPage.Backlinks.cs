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
    // ---------- 反向链接 ----------

    private void OnNoteSelected(Note? note)
    {
        _previewVisible = false;
        PreviewToggle.IsChecked = false;
        UpdatePreviewMode();

        bool visible = note is not null;
        ShareButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        OpenWindowButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        PreviewToggle.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        RefreshBacklinks();
    }

    private void RefreshBacklinks()
    {
        Note? note = SelectedNote;
        BacklinksList.ItemsSource = null;

        if (note is null)
        {
            BacklinksExpander.Visibility = Visibility.Collapsed;
            return;
        }

        var references = new List<Note>();
        foreach (Note other in ViewModel.AllNotes)
        {
            if (!ReferenceEquals(other, note) && NoteWikiLinks.LinksTo(other.Text, note.DisplayTitle))
            {
                references.Add(other);
            }
        }

        BacklinksList.ItemsSource = references;
        BacklinksHeader.Text = Strings.Format(StringKeys.NotesBacklinksHeader, references.Count);
        BacklinksExpander.Visibility = references.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BacklinksExpander.IsExpanded = false;
    }

    private void BacklinksList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Note note)
        {
            SelectNote(note);
        }
    }
}
