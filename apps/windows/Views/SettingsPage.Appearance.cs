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
    private void VerboseLogToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingVerboseLog)
        {
            return;
        }

        bool enabled = VerboseLogToggle.IsOn;
        _services.Settings.VerboseLogging = enabled;
        _services.Settings.SaveDeferred();
        FileLog.SetVerbose(enabled);
    }

    private void ThemeMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingThemeSelection || ThemeModeComboBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        ElementTheme theme = item.Tag?.ToString() switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        ThemeHelper.SetTheme(_services.Settings, theme);
    }

    private void UpdateThemeSelection()
    {
        _updatingThemeSelection = true;

        string tag = ThemeHelper.RootTheme switch
        {
            ElementTheme.Light => "Light",
            ElementTheme.Dark => "Dark",
            _ => "Default"
        };

        foreach (object item in ThemeModeComboBox.Items)
        {
            if (item is ComboBoxItem comboItem && comboItem.Tag?.ToString() == tag)
            {
                ThemeModeComboBox.SelectedItem = comboItem;
                break;
            }
        }

        _updatingThemeSelection = false;
    }

    private void LanguageMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingLanguageSelection || LanguageModeComboBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        string language = item.Tag?.ToString() ?? LanguageHelper.FollowSystem;
        if (language == LanguageHelper.SelectedLanguage(_services.Settings))
        {
            return;
        }

        // 语言立即生效，不再提示重启；主窗口会按新语言重建当前页和导航项。
        // 重建放在输入回调返回之后做，避免在原生弹出还在收拢时就拆掉宿主页面。
        LanguageModeComboBox.IsDropDownOpen = false;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Application.Current is App app)
            {
                app.ApplyLanguageChange(language);
            }
            else
            {
                LanguageHelper.Select(_services.Settings, language);
            }
        });
    }

    private void UpdateLanguageSelection()
    {
        _updatingLanguageSelection = true;

        foreach (object item in LanguageModeComboBox.Items)
        {
            if (item is ComboBoxItem comboItem &&
                (comboItem.Tag?.ToString() ?? LanguageHelper.FollowSystem) == LanguageHelper.SelectedLanguage(_services.Settings))
            {
                LanguageModeComboBox.SelectedItem = comboItem;
                break;
            }
        }

        _updatingLanguageSelection = false;
    }
}
