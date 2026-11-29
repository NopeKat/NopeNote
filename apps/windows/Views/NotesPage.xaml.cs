using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NopeNote.Windows.Views;

public sealed partial class NotesPage : Page
{
    private enum RetryOperation
    {
        None,
        LoadNotes,
        SaveNote,
        DeleteNote
    }

    private static readonly TimeSpan PreviewRefreshDelay = TimeSpan.FromMilliseconds(200);

    private bool _isLoadingNotes;
    private bool _loadFailed;
    private int _selectionVersion;
    private int _loadedVersion = -1;
    private bool _isUpdatingTagFilter;
    private bool _isUpdatingMetadata;
    private Guid? _pendingNoteId;
    private Note? _retryNote;
    private RetryOperation _retryOperation = RetryOperation.None;
    private string? _conflictPath;
    private readonly NoteSaveQueue _saveQueue = null!;
    private readonly DispatcherTimer _autoSaveTimer = new();
    private readonly DispatcherTimer _previewTimer = new();
    private readonly DispatcherTimer _successTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    private AppServices _services = null!;

    public NotesPage()
    {
        ViewModel = new NotesViewModel(NoteDisplayText.Instance);
        _saveQueue = new NoteSaveQueue(
            new NotesSaveObserver(this),
            new NoteSaveAdapter(() => ViewModel.Store),
            NoteSaveLog.Instance);
        InitializeComponent();
        NoteEditor.Header = Strings.Get(StringKeys.NotesEditorHeader);
        HistoryButton.Label = Strings.Get(StringKeys.NotesHistoryButtonLabel);
        TagsEditor.PlaceholderText = Strings.Get(StringKeys.NotesTagsPlaceholder);
        PinCheckBox.Content = Strings.Get(StringKeys.NotesPinLabel);
        VaultNoticeDismiss.Content = Strings.Get(StringKeys.VaultDiagnosticsDismiss);
        ApplyToolbarStrings();
        AttachmentDropHintText.Text = Strings.Get(StringKeys.NotesAttachmentDropCaption);
        InitializeFeatures();
        _autoSaveTimer.Interval = TimeSpan.FromSeconds(1.2);
        _autoSaveTimer.Tick += AutoSaveTimer_Tick;
        _previewTimer.Interval = PreviewRefreshDelay;
        _previewTimer.Tick += PreviewTimer_Tick;
        _successTimer.Tick += (_, _) =>
        {
            _successTimer.Stop();
            ErrorInfoBar.IsOpen = false;
        };
        Loaded += NotesPage_Loaded;
        SizeChanged += NotesPage_SizeChanged;
        Unloaded += NotesPage_Unloaded;
    }

    private async void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;

        if (SelectedNote is null)
        {
            return;
        }

        await PersistEditorTextAsync();
    }

    private void EscapeAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // 只有窄布局下详情是覆盖在列表上的，Esc 才需要退回列表。
        if (SelectedNote is null || ActualWidth >= NarrowWidthThreshold)
        {
            return;
        }

        args.Handled = true;
        ClearSelection();
    }

    private void ApplyToolbarStrings()
    {
        ApplyToolbarText(BoldButton, "NotesToolbarBold");
        ApplyToolbarText(ItalicButton, "NotesToolbarItalic");
        ApplyToolbarText(HeadingButton, "NotesToolbarHeading");
        ApplyToolbarText(BulletButton, "NotesToolbarBulletedList");
        ApplyToolbarText(ChecklistButton, "NotesToolbarChecklist");
        ApplyToolbarText(CodeButton, "NotesToolbarInlineCode");
        ApplyToolbarText(TableButton, "NotesToolbarInsertTable");
        ApplyToolbarText(LinkButton, "NotesToolbarLinkNote");
    }

    private static void ApplyToolbarText(Button button, string resourceKey)
    {
        string text = Strings.Get(resourceKey);
        ToolTipService.SetToolTip(button, text);
        AutomationProperties.SetName(button, text);
    }

    public NotesViewModel ViewModel { get; }

    public Note? SelectedNote { get; private set; }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is NotesNavigation navigation)
        {
            _services = navigation.Services;
            _pendingNoteId = navigation.NoteId;
            LoadTemplateMenu();
        }

        TrySelectPendingNote();
    }

    private static double NarrowWidthThreshold =>
        (double)Microsoft.UI.Xaml.Application.Current.Resources["MasterDetailBreakpointWidth"];

    private void NotesPage_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyLayout(e.NewSize.Width < NarrowWidthThreshold);
    }

    private async void NotesPage_Loaded(object sender, RoutedEventArgs e)
    {
        _services.Vault.CommitFailed -= OnGitCommitFailed;
        _services.Vault.CommitFailed += OnGitCommitFailed;
        ApplyLayout(ActualWidth < NarrowWidthThreshold);
        await EnsureNotesLoadedAsync();
    }

    private async void NotesPage_Unloaded(object sender, RoutedEventArgs e)
    {
        _services.Vault.CommitFailed -= OnGitCommitFailed;
        _autoSaveTimer.Stop();
        _previewTimer.Stop();
        await PersistEditorTextAsync();
    }

    private void OnGitCommitFailed(string message)
    {
        DispatcherQueue.TryEnqueue(
            () => ShowError(
                Strings.Get(StringKeys.GitCommitFailedTitle),
                Strings.Format(StringKeys.GitCommitFailedMessage, message),
                RetryOperation.None,
                null,
                InfoBarSeverity.Warning));
    }

}
