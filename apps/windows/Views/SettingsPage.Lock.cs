using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using NopeNote.Core.Security;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using global::Windows.Storage.Pickers;
using WinRT.Interop;

namespace NopeNote.Windows.Views;

public sealed partial class SettingsPage : Page
{
    private void UpdateLockState()
    {
        bool locked = _services.Settings.HasAppLock;
        LockCard.Description = locked
            ? Strings.Get("SettingsLockEnabled")
            : Strings.Get("SettingsLockDisabled");
        LockButton.Content = locked
            ? Strings.Get("SettingsLockManage")
            : Strings.Get("SettingsLockSet");
    }

    private async void LockButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.Settings.HasAppLock)
        {
            await ShowSetPasswordDialogAsync();
            return;
        }

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("SettingsLockManageTitle"),
            Content = Strings.Get("SettingsLockManageBody"),
            PrimaryButtonText = Strings.Get("SettingsLockRemove"),
            SecondaryButtonText = Strings.Get("SettingsLockChange"),
            CloseButtonText = Strings.Get("CommonCancel"),
            DefaultButton = ContentDialogButton.Close,
        };

        ContentDialogResult result = await DialogHost.ShowAsync(dialog);
        if (result == ContentDialogResult.Primary)
        {
            _services.Settings.AppLockSalt = string.Empty;
            _services.Settings.AppLockHash = string.Empty;
            _services.Settings.Save();
            UpdateLockState();
        }
        else if (result == ContentDialogResult.Secondary)
        {
            await ShowSetPasswordDialogAsync();
        }
    }

    private async Task ShowSetPasswordDialogAsync()
    {
        PasswordBox password = new() { PlaceholderText = Strings.Get("SettingsLockPassword") };
        PasswordBox confirmation = new() { PlaceholderText = Strings.Get("SettingsLockConfirm") };
        TextBlock error = new()
        {
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Crimson),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };

        StackPanel panel = new() { Spacing = 8 };
        panel.Children.Add(password);
        panel.Children.Add(confirmation);
        panel.Children.Add(error);

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("SettingsLockSetTitle"),
            Content = panel,
            PrimaryButtonText = Strings.Get("SettingsLockSave"),
            CloseButtonText = Strings.Get("CommonCancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        while (true)
        {
            ContentDialogResult result = await DialogHost.ShowAsync(dialog);
            if (result != ContentDialogResult.Primary)
            {
                return;
            }

            string value = password.Password;
            if (value.Length < 4)
            {
                error.Text = Strings.Get("SettingsLockTooShort");
                error.Visibility = Visibility.Visible;
                await Task.Delay(50);
                continue;
            }

            if (!string.Equals(value, confirmation.Password, StringComparison.Ordinal))
            {
                error.Text = Strings.Get("SettingsLockMismatch");
                error.Visibility = Visibility.Visible;
                await Task.Delay(50);
                continue;
            }

            (string salt, string hash) = PasswordHash.Create(value);
            _services.Settings.AppLockSalt = salt;
            _services.Settings.AppLockHash = hash;
            _services.Settings.Save();
            UpdateLockState();
            return;
        }
    }
}
