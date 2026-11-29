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

    private async void ErrorRetryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_conflictPath is not null)
        {
            if (!ConflictNotice.TryShowInExplorer(_conflictPath))
            {
                ErrorInfoBar.Message = Strings.Get(StringKeys.ConflictOpenFailed);
            }

            return;
        }

        RetryOperation operation = _retryOperation;
        Note? note = _retryNote;
        ResetErrorState();
        ErrorInfoBar.IsOpen = false;

        switch (operation)
        {
            case RetryOperation.LoadNotes:
                _loadFailed = false;
                _services.Vault.Reset();
                await EnsureNotesLoadedAsync();
                break;
            case RetryOperation.SaveNote:
                if (note is not null)
                {
                    await SaveNoteAsync(note);
                }

                break;
            case RetryOperation.DeleteNote:
                if (note is not null)
                {
                    await DeleteNoteAsync(note);
                }

                break;
            default:
                break;
        }
    }

    private void ErrorInfoBar_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (!ErrorInfoBar.IsOpen)
        {
            ResetErrorState();
        }
    }

    private void ShowError(
        string title,
        string message,
        RetryOperation operation,
        Note? note,
        InfoBarSeverity severity = InfoBarSeverity.Error,
        string? conflictPath = null)
    {
        _successTimer.Stop();
        StatusBar.Show(ErrorInfoBar, title, message, severity);
        _retryOperation = operation;
        _retryNote = note;
        _conflictPath = conflictPath;
        ErrorRetryButton.Content = conflictPath is null
            ? Strings.Get(StringKeys.NotesRetryButtonContent)
            : Strings.Get(StringKeys.ConflictShowCopy);
        ErrorRetryButton.Visibility = conflictPath is not null || operation != RetryOperation.None
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    // 成功提示复用同一条状态栏，几秒后自动收起；错误提示保持可见。
    private void ShowSuccess(string title, string message)
    {
        ShowError(title, message, RetryOperation.None, null, InfoBarSeverity.Success);
        _successTimer.Start();
    }

    private void ShowConflict(VaultConflictException conflict)    {
        string path = NoteConflictPath.Resolve(conflict.ConflictPath, ViewModel.Store.RootPath);
        ShowError(
            Strings.Get(StringKeys.NotesConflictTitle),
            Strings.Format(StringKeys.NotesConflictMessage, path),
            RetryOperation.None,
            null,
            InfoBarSeverity.Warning,
            path);
    }

    private void ClearError()
    {
        _successTimer.Stop();
        ResetErrorState();

        if (ErrorInfoBar.IsOpen)
        {
            ErrorInfoBar.IsOpen = false;
        }
    }

    private void ResetErrorState()
    {
        _retryOperation = RetryOperation.None;
        _retryNote = null;
        _conflictPath = null;
    }

    private static string Describe(Exception exception) => ExceptionText.Describe(exception);
}
