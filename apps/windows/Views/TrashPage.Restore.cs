using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;


namespace NopeNote.Windows.Views;

public sealed partial class TrashPage : Page
{
    private async void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        TrashItem[] selected = TrashList.SelectedItems
            .OfType<TrashItem>()
            .Where(item => item.IsAvailable)
            .ToArray();

        IVaultStore? store = _services.Vault.Store;
        if (selected.Length == 0 || store is null)
        {
            return;
        }

        int failed = 0;
        foreach (TrashItem item in selected)
        {
            try
            {
                await store.RestoreNoteAsync(item.Id);
            }
            catch (Exception)
            {
                failed++;
            }
        }

        MarkDataChanged();
        await LoadAsync();

        if (failed > 0)
        {
            ShowStatus(
                Strings.Get(StringKeys.TrashRestoreFailedTitle),
                Strings.Format(StringKeys.TrashBatchRestoreFailedMessage, failed),
                InfoBarSeverity.Warning);
        }
        else
        {
            ShowSuccess(Strings.Format(StringKeys.TrashRestoredMessage, selected.Length));
        }
    }
}
