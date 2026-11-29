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
    private async void HistoryButton_Click(object sender, RoutedEventArgs e)
    {
        Note? note = SelectedNote;
        IVaultStore? store = _services.Vault.Store;
        if (note is null || store is null || note.IsDraft)
        {
            return;
        }

        // 先把编辑器里待保存的内容落盘，历史列表才包含最新一版。
        if (!await PersistEditorTextAsync())
        {
            return;
        }

        IReadOnlyList<VaultSnapshotInfo> snapshots;
        try
        {
            snapshots = await store.ListHistoryAsync(note.Id);
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get(StringKeys.NotesHistoryFailedTitle),
                $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
                RetryOperation.None,
                null);
            return;
        }

        if (snapshots.Count == 0)
        {
            ContentDialog emptyDialog = new()
            {
                XamlRoot = XamlRoot,
                Title = Strings.Get(StringKeys.NotesHistoryTitle),
                Content = Strings.Get(StringKeys.NotesHistoryEmpty),
                CloseButtonText = Strings.Get(StringKeys.CommonCancel),
            };
            await DialogHost.ShowAsync(emptyDialog);
            return;
        }

        var items = new List<NoteVersionItem>(snapshots.Count);
        for (int index = snapshots.Count - 1; index >= 0; index--)
        {
            items.Add(new NoteVersionItem(snapshots[index]));
        }

        var list = new ListView
        {
            DisplayMemberPath = "Label",
            ItemsSource = items,
            MaxHeight = 200,
            SelectionMode = ListViewSelectionMode.Single,
        };

        var preview = new TextBox
        {
            AcceptsReturn = true,
            Height = 160,
            IsReadOnly = true,
            Text = string.Empty,
            TextWrapping = TextWrapping.Wrap,
        };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(list);
        panel.Children.Add(preview);

        NoteDocument? selectedVersion = null;
        string? selectedName = null;
        bool canRestore = _services.Vault.IsWritable;

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get(StringKeys.NotesHistoryTitle),
            Content = panel,
            PrimaryButtonText = Strings.Get(StringKeys.NotesHistoryRestore),
            CloseButtonText = Strings.Get(StringKeys.CommonCancel),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };

        list.SelectionChanged += async (_, _) =>
        {
            if (list.SelectedItem is not NoteVersionItem item)
            {
                selectedName = null;
                selectedVersion = null;
                dialog.IsPrimaryButtonEnabled = false;
                return;
            }

            selectedName = item.SnapshotName;
            selectedVersion = null;
            dialog.IsPrimaryButtonEnabled = false;
            preview.Text = string.Empty;

            try
            {
                NoteDocument? document = await store.ReadHistoryAsync(note.Id, item.SnapshotName);
                if (selectedName != item.SnapshotName || document is null)
                {
                    return;
                }

                selectedVersion = document;
                preview.Text = document.Body;
                dialog.IsPrimaryButtonEnabled = canRestore;
            }
            catch (Exception exception)
            {
                preview.Text = Describe(exception);
            }
        };

        ContentDialogResult result = await DialogHost.ShowAsync(dialog);
        if (result != ContentDialogResult.Primary || selectedVersion is null || !canRestore)
        {
            return;
        }

        try
        {
            NoteDocument? current = await store.ReadNoteAsync(note.Id);
            if (current is null)
            {
                ClearSelection(persist: false);
                ShowError(
                    Strings.Get(StringKeys.NotesNoteDeletedTitle),
                    Strings.Get(StringKeys.NotesNoteDeletedMessage),
                    RetryOperation.None,
                    null);
                return;
            }

            NoteDocument updated = await store.UpdateNoteAsync(
                note.Id,
                body: selectedVersion.Body,
                expectedUpdated: current.Summary.Updated,
                expectedHash: current.ContentHash);
            note.ApplyRestoredDocument(updated);
            Bindings.Update();
            MarkDataChanged();
            SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesHistoryRestored);
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get(StringKeys.NotesHistoryFailedTitle),
                $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
                RetryOperation.None,
                null);
        }
    }
}
