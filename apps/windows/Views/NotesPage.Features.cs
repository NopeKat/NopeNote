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
    private bool _batchMode;
    private bool _isUpdatingFolderFilter;
    private bool _isUpdatingFolderEditor;
    private bool _previewVisible;

    private void InitializeFeatures()
    {
        NoteEditor.Paste += NoteEditor_Paste;

        TagFilterComboBox.PlaceholderText = Strings.Get(StringKeys.NotesAllTags);
        FolderFilterComboBox.PlaceholderText = Strings.Get(StringKeys.NotesAllFolders);
        TagFilterComboBox.Header = Strings.Get(StringKeys.NotesTagFilterHeader);
        FolderFilterComboBox.Header = Strings.Get(StringKeys.NotesFolderFilterHeader);
        FolderEditor.PlaceholderText = Strings.Get(StringKeys.NotesFolderPlaceholder);
        FolderEditor.Header = Strings.Get(StringKeys.NotesFolderFilterHeader);
        PreviewToggle.Label = Strings.Get(StringKeys.NotesPreviewButton);
        ShareButton.Label = Strings.Get(StringKeys.NotesShareButton);
        OpenWindowButton.Label = Strings.Get(StringKeys.NotesOpenWindowButton);
        BatchButton.Label = Strings.Get(StringKeys.NotesBatchButton);
        DailyNoteButton.Label = Strings.Get(StringKeys.NotesDailyButton);
        TemplateButton.Label = Strings.Get(StringKeys.NotesTemplateButton);
        BatchTagButton.Content = Strings.Get(StringKeys.NotesBatchAddTag);
        BatchMoveButton.Content = Strings.Get(StringKeys.NotesBatchMove);
        BatchDeleteButton.Content = Strings.Get(StringKeys.NotesBatchDelete);
        BatchDoneButton.Content = Strings.Get(StringKeys.NotesBatchDone);
        BatchSelectAllButton.Content = Strings.Get(StringKeys.NotesBatchSelectAll);
        ExportMarkdownItem.Text = Strings.Get(StringKeys.NotesExportMarkdownMenu);
        ExportHtmlItem.Text = Strings.Get(StringKeys.NotesExportHtmlMenu);
        CopyNoteItem.Text = Strings.Get(StringKeys.NotesCopyMenu);
    }

}
