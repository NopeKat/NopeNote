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
        AppThemeCard.Header = Strings.Get("SettingsAppThemeHeader");
        AppThemeCard.Description = Strings.Get("SettingsAppThemeDescription");
        VaultCard.Header = Strings.Get("SettingsVaultHeader");
        LockCard.Header = Strings.Get("SettingsLockHeader");
        ExportCard.Header = Strings.Get("SettingsExportHeader");
        ExportCard.Description = Strings.Get("SettingsExportDescription");
        ExportButton.Content = Strings.Get("SettingsExportButton");
        VersionHistoryCard.Header = Strings.Get("SettingsVersionHistoryHeader");
        VersionHistoryCard.Description = Strings.Get("SettingsVersionHistoryDescription");
        AboutExpander.Header = Strings.Get("SettingsAboutHeader");
        AboutExpander.Description = Strings.Get("SettingsAboutDescription");
        LanguageCard.Header = Strings.Get("SettingsLanguageHeader");
        LanguageCard.Description = Strings.Get("SettingsLanguageDescription");
        AttachmentGcCard.Header = Strings.Get("SettingsAttachmentGcHeader");
        AttachmentGcCard.Description = Strings.Get("SettingsAttachmentGcDescription");
        AttachmentScanButton.Content = Strings.Get("SettingsAttachmentScanButton");
        AttachmentCleanButton.Content = Strings.Get("SettingsAttachmentCleanButton");
        AttachmentPurgeButton.Content = Strings.Get("SettingsAttachmentPurgeButton");
        AutomationProperties.SetName(AttachmentScanButton, Strings.Get("SettingsAttachmentScanButton"));
        AutomationProperties.SetName(AttachmentCleanButton, Strings.Get("SettingsAttachmentCleanButton"));
        AutomationProperties.SetName(AttachmentPurgeButton, Strings.Get("SettingsAttachmentPurgeButton"));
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
