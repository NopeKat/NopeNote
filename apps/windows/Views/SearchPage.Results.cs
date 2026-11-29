using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.System;

namespace NopeNote.Windows.Views;

public sealed partial class SearchPage : Page
{
    private async void RetryButton_Click(object sender, RoutedEventArgs e)
    {
        _loadFailed = false;
        ErrorInfoBar.IsOpen = false;
        _services.Vault.Reset();
        await EnsureNotesLoadedAsync();
    }

    private void ResultsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Note note)
        {
            OpenNote(note);
        }
    }

    private void ResultsList_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter)
        {
            return;
        }

        if (FocusManager.GetFocusedElement(ResultsList.XamlRoot) is ListViewItem item &&
            item.DataContext is Note note)
        {
            e.Handled = true;
            OpenNote(note);
        }
    }

    private void OpenNote(Note note)
    {
        Frame.Navigate(typeof(NotesPage), new NotesNavigation(note.Id, _services));
    }
}
