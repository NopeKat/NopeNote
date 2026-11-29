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
    private void ApplyLayout(bool isNarrow)
    {
        bool hasSelection = SelectedNote is not null;

        if (isNarrow)
        {
            ListColumn.Width = hasSelection ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            DetailColumn.Width = hasSelection ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            ListPane.Visibility = hasSelection ? Visibility.Collapsed : Visibility.Visible;
            DetailPane.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            ListColumn.Width = (GridLength)Application.Current.Resources["MasterDetailListPaneWidth"];
            DetailColumn.Width = new GridLength(1, GridUnitType.Star);
            ListPane.Visibility = Visibility.Visible;
            DetailPane.Visibility = Visibility.Visible;
        }

        BackToListButton.Visibility = isNarrow && hasSelection ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// 把保存队列的结果翻译成界面状态。判定都基于当前选中项，
    /// 与旧实现写在页面里的分支一一对应。
    /// </summary>
    private sealed class NotesSaveObserver : INoteSaveObserver
    {
        private readonly NotesPage _page;

        public NotesSaveObserver(NotesPage page)
        {
            _page = page;
        }

        public void SaveStarted()
            => _page.UpdateSaveState();

        public void SaveFinished()
            => _page.UpdateSaveState();

        public void NoteSaved(Note note, bool hadUnsavedChanges)
        {
            if (hadUnsavedChanges)
            {
                _page.MarkDataChanged();
            }

            if (ReferenceEquals(_page.SelectedNote, note))
            {
                _page.SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesStatusSaved);
            }
        }

        public void NoteNotSaved(Note note)
        {
            if (ReferenceEquals(_page.SelectedNote, note))
            {
                _page.SaveStatusTextBlock.Text = Strings.Get(StringKeys.NotesStatusNotSaved);
            }
        }

        public void NoteConflict(Note note, VaultConflictException conflict)
            => _page.ShowConflict(conflict);

        public void NoteSaveFailed(Note note, Exception exception)
            => _page.ShowError(
                Strings.Get(StringKeys.NotesSaveFailedTitle),
                $"{NotesPage.Describe(exception)} {Strings.Get(StringKeys.NotesLoadFailedHint)}",
                exception is VaultTimeoutException { MayHaveCompleted: true }
                    ? RetryOperation.None
                    : RetryOperation.SaveNote,
                note);
    }
}
