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
    private async Task EnsureNotesLoadedAsync()
    {
        if (_loadFailed || _isLoadingNotes)
        {
            return;
        }

        // 页面缓存会复用同一个实例：仓库和版本都没变就不必再重建列表。
        if (ViewModel.IsLoaded && ReferenceEquals(ViewModel.StoreOrNull, _services.Vault.Store))
        {
            if (_loadedVersion == _services.Vault.DataVersion)
            {
                return;
            }

            try
            {
                await ViewModel.LoadAsync(_services.SearchIndex);
                _loadedVersion = _services.Vault.DataVersion;
                UpdateListState();
                RefreshTagFilter();
                TrySelectPendingNote();
            }
            catch (Exception exception)
            {
                _loadFailed = true;
                ShowError(
                    Strings.Get(StringKeys.NotesLoadFailedTitle),
                    $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
                    RetryOperation.LoadNotes,
                    null);
            }

            return;
        }

        _isLoadingNotes = true;
        UpdateListState();

        try
        {
            VaultOpenResult opened = await _services.Vault.GetVaultAsync();
            if (opened.Store is null)
            {
                _loadFailed = true;
                NewNoteButton.IsEnabled = false;
                ShowError(
                    Strings.Get(StringKeys.NotesVaultOpenFailedTitle),
                    $"{VaultProblemText.Describe(opened)} {Strings.Get(StringKeys.NotesVaultOpenFailedHint)}",
                    RetryOperation.LoadNotes,
                    null);
                return;
            }

            ViewModel.Attach(opened.Store);
            await ViewModel.LoadAsync(_services.SearchIndex);
            _loadedVersion = _services.Vault.DataVersion;
            ApplyVaultState(opened);
            RefreshTagFilter();
            await ReportVaultDiagnosticsAsync();
        }
        catch (Exception exception)
        {
            _loadFailed = true;
            ShowError(
                Strings.Get(StringKeys.NotesLoadFailedTitle),
                $"{Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
                RetryOperation.LoadNotes,
                null);
        }
        finally
        {
            _isLoadingNotes = false;
            UpdateListState();
        }
    }

    private async Task ReportVaultDiagnosticsAsync()
    {
        if (_services.Vault.DiagnosticsReported)
        {
            return;
        }

        _services.Vault.DiagnosticsReported = true;
        VaultValidationReport? report = await _services.Vault.DiagnoseAsync();
        if (report is null || report.Issues.Count == 0)
        {
            return;
        }

        string sample = string.Join(
            "; ",
            report.Issues.Take(3).Select(issue => $"{issue.Code}: {issue.RelativePath}"));
        VaultNoticeTitle.Text = Strings.Get(StringKeys.VaultDiagnosticsTitle);
        VaultNoticeMessage.Text = Strings.Format(
            "VaultDiagnosticsMessage",
            report.Issues.Count,
            sample);
        VaultNoticeBar.Visibility = Visibility.Visible;
    }

    private void VaultNoticeDismiss_Click(object sender, RoutedEventArgs e)
    {
        VaultNoticeBar.Visibility = Visibility.Collapsed;
    }

    private void ApplyVaultState(VaultOpenResult opened)
    {
        bool writable = opened.Store?.Capabilities.Writable == true;
        ApplyWritableState(writable);

        if (opened.Status != VaultOpenStatus.Opened)
        {
            ShowError(
                Strings.Get(StringKeys.NotesVaultReadOnlyTitle),
                VaultProblemText.Describe(opened),
                RetryOperation.None,
                null,
                InfoBarSeverity.Warning);
        }
    }

    private void ApplyWritableState(bool writable)
    {
        NewNoteButton.IsEnabled = writable;
        DeleteNoteButton.IsEnabled = writable && SelectedNote is not null;
        NoteEditor.IsReadOnly = !writable;
        TagsEditor.IsEnabled = writable;
        FolderEditor.IsEnabled = writable;
        PinCheckBox.IsEnabled = writable;
    }

}
