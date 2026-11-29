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
    // ---------- Markdown 工具与预览 ----------

    private void BoldButton_Click(object sender, RoutedEventArgs e)
        => WrapSelection("**", "**", Strings.Get(StringKeys.NotesBoldPlaceholder));

    private void ItalicButton_Click(object sender, RoutedEventArgs e)
        => WrapSelection("*", "*", Strings.Get(StringKeys.NotesItalicPlaceholder));

    private void CodeButton_Click(object sender, RoutedEventArgs e)
        => WrapSelection("`", "`", Strings.Get(StringKeys.NotesCodePlaceholder));

    private void HeadingButton_Click(object sender, RoutedEventArgs e)
        => InsertLinePrefix("## ");

    private void BulletButton_Click(object sender, RoutedEventArgs e)
        => InsertLinePrefix("- ");

    private void ChecklistButton_Click(object sender, RoutedEventArgs e)
        => InsertLinePrefix("- [ ] ");

    private void TableButton_Click(object sender, RoutedEventArgs e)
    {
        InsertAtCaret(
            "\n| Column | Column |\n| --- | --- |\n| Value | Value |\n");
    }

    private async void LinkButton_Click(object sender, RoutedEventArgs e)
    {
        await DialogHost.RunGuardedAsync(async () =>
        {
            IReadOnlyList<Note> candidates = ViewModel.AllNotes
            .Where(note => !note.IsDraft && !ReferenceEquals(note, SelectedNote))
            .ToList();

        ListView list = new()
        {
            DisplayMemberPath = nameof(Note.DisplayTitle),
            ItemsSource = candidates,
            MinWidth = 280,
            MaxHeight = 320,
            SelectionMode = ListViewSelectionMode.Single,
        };

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get(StringKeys.NotesLinkNoteTitle),
            Content = list,
            PrimaryButtonText = Strings.Get(StringKeys.NotesBatchApply),
            IsPrimaryButtonEnabled = candidates.Count > 0,
            CloseButtonText = Strings.Get(StringKeys.CommonCancel),
            DefaultButton = ContentDialogButton.Primary,
        };

        if (await DialogHost.ShowAsync(dialog) == ContentDialogResult.Primary &&
            list.SelectedItem is Note target)
        {
            InsertAtCaret($"[[{target.DisplayTitle}]]");
        }
        }, ShowOperationError);
    }

    private void WrapSelection(string prefix, string suffix, string placeholder)
    {
        int start = NoteEditor.SelectionStart;
        int length = NoteEditor.SelectionLength;
        string selected = length > 0 ? NoteEditor.SelectedText : placeholder;
        NoteEditor.SelectedText = prefix + selected + suffix;
        NoteEditor.SelectionStart = start + prefix.Length;
        NoteEditor.SelectionLength = selected.Length;
        NoteEditor.Focus(FocusState.Programmatic);
    }

    private void InsertLinePrefix(string prefix)
    {
        int start = NoteEditor.SelectionStart;
        int lineStart = start > 0
            ? NoteEditor.Text.LastIndexOf('\n', start - 1) + 1
            : 0;
        NoteEditor.SelectionStart = lineStart;
        NoteEditor.SelectionLength = 0;
        NoteEditor.SelectedText = prefix;
        NoteEditor.SelectionStart = start + prefix.Length;
        NoteEditor.Focus(FocusState.Programmatic);
    }

    private void InsertAtCaret(string text)
    {
        int start = NoteEditor.SelectionStart;
        NoteEditor.SelectedText = text;
        NoteEditor.SelectionStart = start + text.Length;
        NoteEditor.SelectionLength = 0;
        NoteEditor.Focus(FocusState.Programmatic);
    }

    private void PreviewToggle_Click(object sender, RoutedEventArgs e)
    {
        _previewVisible = PreviewToggle.IsChecked == true;
        UpdatePreviewMode();
    }

    private void UpdatePreviewMode()
    {
        NoteEditorCard.Visibility = _previewVisible ? Visibility.Collapsed : Visibility.Visible;
        PreviewCard.Visibility = _previewVisible ? Visibility.Visible : Visibility.Collapsed;

        if (_previewVisible)
        {
            _previewTimer.Stop();
            RefreshPreview();
        }
    }

    private void RefreshPreviewIfVisible()
    {
        if (_previewVisible)
        {
            RefreshPreview();
        }
    }

    private void RefreshPreview()
    {
        PreviewPanel.Children.Clear();
        if (SelectedNote is null)
        {
            return;
        }

        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            return;
        }

        PreviewPanel.Children.Add(MarkdownRenderer.Render(NoteEditor.Text, store.RootPath));
    }

}
