using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using global::Windows.Storage.Pickers;
using WinRT.Interop;

namespace NopeNote.Windows.Views;

public sealed partial class SettingsPage : Page
{
    private void UpdateAttachmentGcState()
    {
        IVaultStore? store = _services.Vault.Store;
        bool writable = store is not null && store.Capabilities.Writable;
        AttachmentScanButton.IsEnabled = writable;
        AttachmentPurgeButton.IsEnabled = writable && store is not null && AttachmentGc.HasQuarantine(store);
        if (!writable)
        {
            AttachmentGcStatus.Text = Strings.Get(StringKeys.AttachmentGcReadOnly);
        }
    }

    private async void AttachmentScanButton_Click(object sender, RoutedEventArgs e)
    {
        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            return;
        }

        AttachmentScanButton.IsEnabled = false;
        try
        {
            AttachmentGcPlan plan = await Task.Run(() => AttachmentGc.Scan(store)).ConfigureAwait(true);
            _attachmentPlan = plan;
            AttachmentCleanButton.IsEnabled = plan.Count > 0;
            AttachmentGcStatus.Text = plan.Count == 0
                ? Strings.Get(StringKeys.AttachmentGcNone)
                : Strings.Format(StringKeys.AttachmentGcScanResult, plan.Count, FormatBytes(plan.Bytes));
        }
        catch (Exception exception)
        {
            AttachmentGcStatus.Text = exception.Message;
        }
        finally
        {
            AttachmentScanButton.IsEnabled = true;
        }
    }

    private async void AttachmentCleanButton_Click(object sender, RoutedEventArgs e)
    {
        IVaultStore? store = _services.Vault.Store;
        AttachmentGcPlan? plan = _attachmentPlan;
        if (store is null || plan is null || plan.Count == 0)
        {
            return;
        }

        ContentDialog confirm = Dialogs.Confirm(
            XamlRoot,
            Strings.Get(StringKeys.AttachmentGcConfirmTitle),
            Strings.Format(StringKeys.AttachmentGcConfirmBody, plan.Count, FormatBytes(plan.Bytes)),
            Strings.Get(StringKeys.SettingsAttachmentCleanButton));

        if (await DialogHost.ShowAsync(confirm) != ContentDialogResult.Primary)
        {
            return;
        }

        AttachmentCleanButton.IsEnabled = false;
        try
        {
            int moved = await Task.Run(() => AttachmentGc.Quarantine(store, plan)).ConfigureAwait(true);
            foreach (AttachmentOrphan orphan in plan.Orphans)
            {
                await store.RegisterAttachmentRemovalAsync(orphan.Name).ConfigureAwait(true);
            }

            await store.FlushAsync().ConfigureAwait(true);
            _attachmentPlan = null;
            AttachmentGcStatus.Text = Strings.Format(StringKeys.AttachmentGcMoved, moved, FormatBytes(plan.Bytes));
            UpdateAttachmentGcState();
        }
        catch (Exception exception)
        {
            AttachmentGcStatus.Text = exception.Message;
            AttachmentCleanButton.IsEnabled = true;
        }
    }

    private async void AttachmentPurgeButton_Click(object sender, RoutedEventArgs e)
    {
        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            return;
        }

        ContentDialog confirm = Dialogs.Confirm(
            XamlRoot,
            Strings.Get(StringKeys.AttachmentGcPurgeTitle),
            Strings.Get(StringKeys.AttachmentGcPurgeBody),
            Strings.Get(StringKeys.SettingsAttachmentPurgeButton));

        if (await DialogHost.ShowAsync(confirm) != ContentDialogResult.Primary)
        {
            return;
        }

        AttachmentPurgeButton.IsEnabled = false;
        try
        {
            int deleted = await Task.Run(() => AttachmentGc.PurgeQuarantine(store)).ConfigureAwait(true);
            AttachmentGcStatus.Text = Strings.Format(StringKeys.AttachmentGcPurged, deleted);
            UpdateAttachmentGcState();
        }
        catch (Exception exception)
        {
            AttachmentGcStatus.Text = exception.Message;
            AttachmentPurgeButton.IsEnabled = true;
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        double kilobytes = bytes / 1024.0;
        if (kilobytes < 1024)
        {
            return $"{kilobytes:0.#} KB";
        }

        return $"{kilobytes / 1024.0:0.#} MB";
    }
}
