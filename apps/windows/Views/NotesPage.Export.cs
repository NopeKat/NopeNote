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
    // ---------- 单篇导出、复制与独立窗口 ----------

    private async void ExportMarkdownButton_Click(object sender, RoutedEventArgs e)
    {
        await ExportSafelyAsync(".md", "NotesExportMarkdownType", NoteExportFormat.Markdown);
    }

    private async void ExportHtmlButton_Click(object sender, RoutedEventArgs e)
    {
        await ExportSafelyAsync(".html", "NotesExportHtmlType", NoteExportFormat.Html);
    }

    private async Task ExportSafelyAsync(string extension, string typeKey, NoteExportFormat format)
    {
        try
        {
            await ExportSelectedNoteAsync(extension, typeKey, format);
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get(StringKeys.NotesExportFailedTitle),
                Describe(exception),
                RetryOperation.None,
                null);
        }
    }

    private async Task ExportSelectedNoteAsync(string extension, string typeKey, NoteExportFormat format)
    {
        Note? note = SelectedNote;
        if (note is null)
        {
            return;
        }

        nint hwnd = WindowHelper.GetWindowHandle(WindowHelper.ActiveWindows.FirstOrDefault());
        if (hwnd == 0)
        {
            return;
        }

        FileSavePicker picker = new()
        {
            SuggestedFileName = NoteFileNames.Sanitize(note.DisplayTitle),
        };
        picker.FileTypeChoices.Add(Strings.Get(typeKey), new List<string> { extension });
        InitializeWithWindow.Initialize(picker, hwnd);

        StorageFile? file = await picker.PickSaveFileAsync();
        if (file is null)
        {
            return;
        }

        await NoteExport.WriteAsync(
            file.Path,
            note.DisplayTitle,
            NoteEditor.Text,
            format);
        SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesExportDone);
    }

    private void CopyNoteButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedNote is null)
        {
            return;
        }

        try
        {
            DataPackage package = new();
            package.SetText(NoteEditor.Text);
            Clipboard.SetContent(package);
            SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesCopyDone);
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get(StringKeys.NotesCopyFailedTitle),
                Describe(exception),
                RetryOperation.None,
                null);
        }
    }

    private async void OpenWindowButton_Click(object sender, RoutedEventArgs e)
    {
        Note? note = SelectedNote;
        if (note is null)
        {
            return;
        }

        await PersistEditorTextAsync();
        if (note.IsDraft)
        {
            return;
        }

        NoteWindow window = new(note.Id, _services);
        WindowHelper.TrackWindow(window);
        window.Activate();
    }

}
