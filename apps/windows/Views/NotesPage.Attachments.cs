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
    // ---------- 附件 ----------

    private async void NoteEditor_Paste(object sender, TextControlPasteEventArgs e)
    {
        IVaultStore? store = _services.Vault.Store;
        if (SelectedNote is null || store is null || !store.Capabilities.Writable)
        {
            return;
        }

        DataPackageView content;
        try
        {
            content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Bitmap))
            {
                // Let TextBox handle ordinary text pasting.
                return;
            }

            // Only claim the event once we know it is an image.
            e.Handled = true;
            string? path = await AttachmentStore.SaveClipboardImageAsync(store);
            if (path is not null)
            {
                InsertAtCaret($"\n![pasted image]({path})\n");
            }
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get(StringKeys.NotesAttachmentFailedTitle),
                Describe(exception),
                RetryOperation.None,
                null);
        }
    }

    private void NoteEditor_DragOver(object sender, DragEventArgs e)
    {
        bool accepted = SelectedNote is not null &&
            _services.Vault.IsWritable &&
            e.DataView.Contains(StandardDataFormats.StorageItems);

        AttachmentDropHint.Visibility = accepted ? Visibility.Visible : Visibility.Collapsed;

        if (accepted)
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = Strings.Get(StringKeys.NotesAttachmentDropCaption);
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private void NoteEditor_DragLeave(object sender, DragEventArgs e)
    {
        AttachmentDropHint.Visibility = Visibility.Collapsed;
    }

    private async void NoteEditor_Drop(object sender, DragEventArgs e)
    {
        AttachmentDropHint.Visibility = Visibility.Collapsed;

        IVaultStore? store = _services.Vault.Store;
        if (SelectedNote is null ||
            store is null ||
            !store.Capabilities.Writable ||
            !e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        IReadOnlyList<global::Windows.Storage.IStorageItem> items;
        try
        {
            items = await e.DataView.GetStorageItemsAsync();
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get(StringKeys.NotesAttachmentFailedTitle),
                Describe(exception),
                RetryOperation.None,
                null);
            return;
        }

        foreach (var item in items.OfType<StorageFile>())
        {
            try
            {
                string path = await AttachmentStore.SaveFileAsync(store, item);
                string name = Path.GetFileNameWithoutExtension(item.Name);
                bool isImage = IsImageExtension(Path.GetExtension(item.Name));
                InsertAtCaret(isImage ? $"![{name}]({path})\n" : $"[{item.Name}]({path})\n");
            }
            catch (Exception exception)
            {
                ShowError(
                    Strings.Get(StringKeys.NotesAttachmentFailedTitle),
                    Describe(exception),
                    RetryOperation.None,
                    null);
                break;
            }
        }
    }

    private static bool IsImageExtension(string extension)
        => extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
           extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
           extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
           extension.Equals(".gif", StringComparison.OrdinalIgnoreCase) ||
           extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase) ||
           extension.Equals(".webp", StringComparison.OrdinalIgnoreCase);

}
