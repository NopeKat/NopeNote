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
    private static readonly Regex WikiLinkPattern = new(
        @"\[\[(?<target>[^\]]+)\]\]",
        RegexOptions.Compiled);

    private bool _batchMode;
    private bool _isUpdatingFolderFilter;
    private bool _isUpdatingFolderEditor;
    private bool _previewVisible;

    private void InitializeFeatures()
    {
        NoteEditor.Paste += NoteEditor_Paste;

        TagFilterComboBox.PlaceholderText = Strings.Get("NotesAllTags");
        FolderFilterComboBox.PlaceholderText = Strings.Get("NotesAllFolders");
        TagFilterComboBox.Header = Strings.Get("NotesTagFilterHeader");
        FolderFilterComboBox.Header = Strings.Get("NotesFolderFilterHeader");
        FolderEditor.PlaceholderText = Strings.Get("NotesFolderPlaceholder");
        FolderEditor.Header = Strings.Get("NotesFolderFilterHeader");
        PreviewToggle.Label = Strings.Get("NotesPreviewButton");
        ShareButton.Label = Strings.Get("NotesShareButton");
        OpenWindowButton.Label = Strings.Get("NotesOpenWindowButton");
        BatchButton.Label = Strings.Get("NotesBatchButton");
        DailyNoteButton.Label = Strings.Get("NotesDailyButton");
        TemplateButton.Label = Strings.Get("NotesTemplateButton");
        BatchTagButton.Content = Strings.Get("NotesBatchAddTag");
        BatchMoveButton.Content = Strings.Get("NotesBatchMove");
        BatchDeleteButton.Content = Strings.Get("NotesBatchDelete");
        BatchDoneButton.Content = Strings.Get("NotesBatchDone");
        BatchSelectAllButton.Content = Strings.Get("NotesBatchSelectAll");
        ExportMarkdownItem.Text = Strings.Get("NotesExportMarkdownMenu");
        ExportHtmlItem.Text = Strings.Get("NotesExportHtmlMenu");
        CopyNoteItem.Text = Strings.Get("NotesCopyMenu");
    }

}
