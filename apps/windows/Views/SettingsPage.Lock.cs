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
            ? Strings.Get(StringKeys.SettingsLockEnabled)
            : Strings.Get(StringKeys.SettingsLockDisabled);
        LockButton.Content = locked
            ? Strings.Get(StringKeys.SettingsLockManage)
            : Strings.Get(StringKeys.SettingsLockSet);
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
            Title = Strings.Get(StringKeys.SettingsLockManageTitle),
            Content = Strings.Get(StringKeys.SettingsLockManageBody),
            PrimaryButtonText = Strings.Get(StringKeys.SettingsLockRemove),
            SecondaryButtonText = Strings.Get(StringKeys.SettingsLockChange),
            CloseButtonText = Strings.Get(StringKeys.CommonCancel),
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
        PasswordBox password = new() { PlaceholderText = Strings.Get(StringKeys.SettingsLockPassword) };
        PasswordBox confirmation = new() { PlaceholderText = Strings.Get(StringKeys.SettingsLockConfirm) };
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
            Title = Strings.Get(StringKeys.SettingsLockSetTitle),
            Content = panel,
            PrimaryButtonText = Strings.Get(StringKeys.SettingsLockSave),
            CloseButtonText = Strings.Get(StringKeys.CommonCancel),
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
                error.Text = Strings.Get(StringKeys.SettingsLockTooShort);
                error.Visibility = Visibility.Visible;
                await Task.Delay(50);
                continue;
            }

            if (!string.Equals(value, confirmation.Password, StringComparison.Ordinal))
            {
                error.Text = Strings.Get(StringKeys.SettingsLockMismatch);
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
