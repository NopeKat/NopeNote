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
    private async void PurgeButton_Click(object sender, RoutedEventArgs e)
    {
        TrashItem[] selected = TrashList.SelectedItems.OfType<TrashItem>().ToArray();
        IVaultStore? store = _services.Vault.Store;
        if (selected.Length == 0 || store is null)
        {
            return;
        }

        ContentDialog dialog = Dialogs.Confirm(
            XamlRoot,
            Strings.Get(StringKeys.TrashPurgeDialogTitle),
            Strings.Get(StringKeys.TrashPurgeSelectedDialogBody),
            Strings.Get(StringKeys.TrashPurgeDialogPrimary),
            ContentDialogButton.Close);

        if (await DialogHost.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        int failed = await PurgeAsync(store, selected);
        if (failed > 0)
        {
            ShowStatus(
                Strings.Get(StringKeys.TrashPurgeFailedTitle),
                Strings.Format(StringKeys.TrashBatchPurgeFailedMessage, failed),
                InfoBarSeverity.Warning);
        }
        else
        {
            ShowSuccess(Strings.Format(StringKeys.TrashPurgedMessage, selected.Length));
        }
    }

    private async void EmptyTrashButton_Click(object sender, RoutedEventArgs e)
    {
        IVaultStore? store = _services.Vault.Store;
        if (_items.Count == 0 || store is null)
        {
            return;
        }

        ContentDialog dialog = Dialogs.Confirm(
            XamlRoot,
            Strings.Get(StringKeys.TrashEmptyDialogTitle),
            Strings.Get(StringKeys.TrashEmptyDialogBody),
            Strings.Get(StringKeys.TrashEmptyDialogPrimary),
            ContentDialogButton.Close);

        if (await DialogHost.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        int failed = await PurgeAsync(store, _items);
        if (failed > 0)
        {
            ShowStatus(
                Strings.Get(StringKeys.TrashPurgeFailedTitle),
                Strings.Format(StringKeys.TrashBatchPurgeFailedMessage, failed),
                InfoBarSeverity.Warning);
        }
        else
        {
            ShowSuccess(Strings.Get(StringKeys.TrashEmptiedMessage));
        }
    }

    private async Task<int> PurgeAsync(IVaultStore store, IReadOnlyList<TrashItem> items)
    {
        int failed = 0;
        foreach (TrashItem item in items)
        {
            try
            {
                await store.PurgeNoteAsync(item.Id);
            }
            catch (Exception)
            {
                failed++;
            }
        }

        MarkDataChanged();
        await LoadAsync();
        return failed;
    }
}
