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
    private async void GitToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingGitToggle)
        {
            return;
        }

        bool enabled = GitToggle.IsOn;
        VaultOpenResult opened = await _services.Vault.GetVaultAsync();
        if (opened.Status != VaultOpenStatus.Opened)
        {
            _updatingGitToggle = true;
            GitToggle.IsOn = !enabled;
            _updatingGitToggle = false;
            return;
        }

        await _services.Vault.FlushCommitsAsync(TimeSpan.FromSeconds(10));
        VaultSettings.Write(_services.Settings.VaultPath, new VaultSettings(enabled));
        _services.Vault.Reset();
        await _services.Vault.GetVaultAsync();
        _services.Vault.NotifyDataChanged();
    }
}
