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
    private bool _updatingThemeSelection;
    private bool _updatingGitToggle;
    private bool _updatingLanguageSelection;
    private bool _updatingVerboseLog;
    private AppServices _services = null!;
    private AttachmentGcPlan? _attachmentPlan;

    public SettingsPage()
    {
        InitializeComponent();
        AppThemeCard.Header = Strings.Get(StringKeys.SettingsAppThemeHeader);
        AppThemeCard.Description = Strings.Get(StringKeys.SettingsAppThemeDescription);
        VaultCard.Header = Strings.Get(StringKeys.SettingsVaultHeader);
        LockCard.Header = Strings.Get(StringKeys.SettingsLockHeader);
        ExportCard.Header = Strings.Get(StringKeys.SettingsExportHeader);
        ExportCard.Description = Strings.Get(StringKeys.SettingsExportDescription);
        ExportButton.Content = Strings.Get(StringKeys.SettingsExportButton);
        VersionHistoryCard.Header = Strings.Get(StringKeys.SettingsVersionHistoryHeader);
        VersionHistoryCard.Description = Strings.Get(StringKeys.SettingsVersionHistoryDescription);
        AboutExpander.Header = Strings.Get(StringKeys.SettingsAboutHeader);
        AboutExpander.Description = Strings.Get(StringKeys.SettingsAboutDescription);
        LanguageCard.Header = Strings.Get(StringKeys.SettingsLanguageHeader);
        LanguageCard.Description = Strings.Get(StringKeys.SettingsLanguageDescription);
        AttachmentGcCard.Header = Strings.Get(StringKeys.SettingsAttachmentGcHeader);
        AttachmentGcCard.Description = Strings.Get(StringKeys.SettingsAttachmentGcDescription);
        AttachmentScanButton.Content = Strings.Get(StringKeys.SettingsAttachmentScanButton);
        AttachmentCleanButton.Content = Strings.Get(StringKeys.SettingsAttachmentCleanButton);
        AttachmentPurgeButton.Content = Strings.Get(StringKeys.SettingsAttachmentPurgeButton);
        AutomationProperties.SetName(AttachmentScanButton, Strings.Get(StringKeys.SettingsAttachmentScanButton));
        AutomationProperties.SetName(AttachmentCleanButton, Strings.Get(StringKeys.SettingsAttachmentCleanButton));
        AutomationProperties.SetName(AttachmentPurgeButton, Strings.Get(StringKeys.SettingsAttachmentPurgeButton));
        UpdateThemeSelection();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is AppServices services)
        {
            _services = services;
        }

        UpdateLockState();
        UpdateLanguageSelection();
        VaultCard.Description = _services.Settings.VaultPath;

        _updatingGitToggle = true;
        GitToggle.IsOn = VaultSettings.Read(_services.Settings.VaultPath).GitEnabled;
        _updatingGitToggle = false;

        _updatingVerboseLog = true;
        VerboseLogToggle.IsOn = _services.Settings.VerboseLogging;
        _updatingVerboseLog = false;

        UpdateAttachmentGcState();
    }
}
