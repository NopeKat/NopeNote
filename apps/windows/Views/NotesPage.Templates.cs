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
    // ---------- 模板与每日笔记 ----------

    private async void LoadTemplateMenu()
    {
        TemplateMenu.Items.Clear();

        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            return;
        }

        IReadOnlyList<string> names;
        try
        {
            names = await VaultTemplates.ListAsync(store);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FileLog.Warn($"templates directory unavailable: {exception.Message}");
            return;
        }

        foreach (string name in names)
        {
            MenuFlyoutItem item = new()
            {
                Text = name,
                Tag = name,
            };
            item.Click += TemplateItem_Click;
            TemplateMenu.Items.Add(item);
        }

        if (TemplateMenu.Items.Count == 0)
        {
            TemplateMenu.Items.Add(new MenuFlyoutItem
            {
                Text = Strings.Get("NotesNoTemplates"),
                IsEnabled = false,
            });
        }

        MenuFlyoutItem saveItem = new() { Text = Strings.Get("NotesSaveAsTemplate") };
        saveItem.Click += SaveAsTemplateItem_Click;
        TemplateMenu.Items.Add(new MenuFlyoutSeparator());
        TemplateMenu.Items.Add(saveItem);
    }

    private async void TemplateItem_Click(object sender, RoutedEventArgs e)
    {
        IVaultStore? store = _services.Vault.Store;
        if (sender is not MenuFlyoutItem item || item.Tag is not string name || store is null)
        {
            return;
        }

        try
        {
            string? body = await VaultTemplates.ReadAsync(store, name);
            if (body is null)
            {
                return;
            }

            await CreateNoteFromBodyAsync(body, ViewModel.FolderFilter ?? string.Empty);
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get("NotesTemplateFailedTitle"),
                Describe(exception),
                RetryOperation.None,
                null);
        }
    }

    private async void SaveAsTemplateItem_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await SaveAsTemplateAsync();
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get("NotesTemplateFailedTitle"),
                Describe(exception),
                RetryOperation.None,
                null);
        }
    }

    private async Task SaveAsTemplateAsync()
    {
        if (SelectedNote is null)
        {
            return;
        }

        TextBox input = new()
        {
            Text = SelectedNote.DisplayTitle,
            PlaceholderText = Strings.Get("NotesTemplateNamePlaceholder"),
        };
        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("NotesSaveTemplateTitle"),
            Content = input,
            PrimaryButtonText = Strings.Get("NotesBatchApply"),
            CloseButtonText = Strings.Get("CommonCancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        if (await DialogHost.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        string name = VaultTemplates.SanitizeName(input.Text);
        if (name.Length == 0)
        {
            return;
        }

        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            return;
        }

        await VaultTemplates.SaveAsync(store, name, NoteEditor.Text);
        LoadTemplateMenu();
    }

    private async void DailyNoteButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await CreateDailyNoteAsync();
        }
        catch (Exception exception)
        {
            ShowError(
                Strings.Get("NotesTemplateFailedTitle"),
                Describe(exception),
                RetryOperation.None,
                null);
        }
    }

    private async Task CreateDailyNoteAsync()
    {
        string title = DateTime.Now.ToString("yyyy-MM-dd");
        Note? existing = ViewModel.AllNotes.FirstOrDefault(note =>
            string.Equals(note.DisplayTitle, title, StringComparison.Ordinal));
        if (existing is not null)
        {
            SelectNote(existing);
            return;
        }

        string body = $"# {title}\n\n";
        IVaultStore? store = _services.Vault.Store;
        string? dailyTemplate = store is null
            ? null
            : await VaultTemplates.ReadAsync(store, "Daily");
        if (dailyTemplate is not null)
        {
            body = dailyTemplate.Replace("{date}", title);
            if (!body.TrimStart().StartsWith($"# {title}", StringComparison.Ordinal))
            {
                body = $"# {title}\n\n{body}";
            }
        }

        await CreateNoteFromBodyAsync(body, ViewModel.FolderFilter ?? string.Empty);
    }

    private async Task CreateNoteFromBodyAsync(string body, string folder)
    {
        if (!_services.Vault.IsWritable)
        {
            ShowError(
                Strings.Get("NotesVaultReadOnlyCreateTitle"),
                Strings.Get("NotesVaultReadOnlyCreateMessage"),
                RetryOperation.None,
                null,
                InfoBarSeverity.Warning);
            return;
        }

        Note note = NoteRepository.CreateDraft(
            NoteDisplayText.Instance,
            NoteFolders.Normalize(folder));
        note.Text = body;

        ViewModel.Add(note);
        RefreshNotes();
        SelectNote(note);
        NoteEditor.Focus(FocusState.Programmatic);
        await SaveNoteAsync(note);
    }

}
