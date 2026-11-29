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
    private async Task LoadAsync()
    {
        SetLoading(true);

        try
        {
            IVaultStore? store = _services.Vault.Store;
            if (store is null)
            {
                ShowStatus(
                    Strings.Get(StringKeys.TrashVaultMissingTitle),
                    Strings.Get(StringKeys.TrashVaultMissingMessage),
                    InfoBarSeverity.Error);
                return;
            }

            IReadOnlyList<TrashNoteSummary> summaries = await store.ListTrashAsync();
            _items = summaries.Select(summary => new TrashItem(summary)).ToArray();
            TrashList.ItemsSource = _items;
            TrashList.SelectedItems.Clear();
            _loadedStore = store;
            _loadedVersion = _services.Vault.DataVersion;
            UpdateEmptyState();

            if (!store.Capabilities.Writable)
            {
                ShowStatus(
                    Strings.Get(StringKeys.TrashReadOnlyTitle),
                    Strings.Get(StringKeys.TrashReadOnlyMessage),
                    InfoBarSeverity.Warning);
            }
            else
            {
                StatusInfoBar.IsOpen = false;
            }
        }
        catch (Exception exception)
        {
            ShowStatus(Strings.Get(StringKeys.TrashLoadFailedTitle), exception.Message, InfoBarSeverity.Error);
        }
        finally
        {
            SetLoading(false);
        }
    }

    private void SetLoading(bool isLoading)
    {
        _isLoading = isLoading;
        LoadingRing.IsActive = isLoading;
        LoadingRing.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
        TrashList.Visibility = isLoading ? Visibility.Collapsed : Visibility.Visible;

        UpdateEmptyState();
        UpdateActionState();
    }

    private void UpdateActionState()
    {
        bool writable = _services.Vault.IsWritable;
        bool hasAvailableSelection = TrashList.SelectedItems.OfType<TrashItem>().Any(item => item.IsAvailable);
        RestoreButton.IsEnabled = !_isLoading && writable && hasAvailableSelection;
        PurgeButton.IsEnabled = !_isLoading && writable && TrashList.SelectedItems.Count > 0;
        EmptyTrashButton.IsEnabled = !_isLoading && writable && _items.Count > 0;
    }

    private void UpdateEmptyState()
    {
        EmptyStatePanel.Visibility = !_isLoading && _items.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    // 本页列表已就地更新，同时抬高版本号，让其他缓存页面下次进入时重新加载。
    private void MarkDataChanged()
    {
        _services.Vault.NotifyDataChanged();
        _loadedVersion = _services.Vault.DataVersion;
    }

    private void TrashList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateActionState();
    }
}
