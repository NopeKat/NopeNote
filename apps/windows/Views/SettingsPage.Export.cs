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
    private async void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        nint hwnd = WindowHelper.GetWindowHandle(WindowHelper.ActiveWindows.FirstOrDefault());
        if (hwnd == 0)
        {
            return;
        }

        FileSavePicker picker = new()
        {
            SuggestedFileName = $"nopenote-backup-{DateTime.Now:yyyyMMdd-HHmm}.zip",
        };
        picker.FileTypeChoices.Add(Strings.Get(StringKeys.SettingsExportFileType), new List<string> { ".zip" });
        InitializeWithWindow.Initialize(picker, hwnd);

        global::Windows.Storage.StorageFile? file = await picker.PickSaveFileAsync();
        if (file is null)
        {
            return;
        }

        ExportButton.IsEnabled = false;
        try
        {
            await VaultExporter.ExportAsync(_services.Settings.VaultPath, file.Path);
            await DialogHost.ShowAsync(Dialogs.Notice(
                XamlRoot,
                Strings.Get(StringKeys.SettingsExportDoneTitle),
                Strings.Format(StringKeys.SettingsExportDoneMessage, file.Path)));
        }
        catch (Exception exception)
        {
            await DialogHost.ShowAsync(Dialogs.Notice(
                XamlRoot,
                Strings.Get(StringKeys.SettingsExportFailedTitle),
                exception.Message));
        }
        finally
        {
            ExportButton.IsEnabled = true;
        }
    }
}
