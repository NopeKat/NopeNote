using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using System;
using System.Threading.Tasks;
using Windows.Graphics;

namespace NopeNote.Windows.Views;

/// <summary>A second window bound to one note, for side-by-side editing.</summary>
public sealed partial class NoteWindow : Window, INoteDraftSaveObserver
{
    private readonly Guid _noteId;
    private readonly AppServices _services;
    private readonly DispatcherTimer _autoSaveTimer = new();
    private NoteDraft? _draft;
    private bool _saving;
    private bool _sizing;
    private bool _writable;
    private bool _closing;
    private bool _promptingClose;
    private string? _conflictPath;

    public NoteWindow(Guid noteId, AppServices services)
    {
        _noteId = noteId;
        _services = services;
        InitializeComponent();

        Title = Strings.Get(StringKeys.NoteWindowTitle);
        SaveButton.Content = Strings.Get(StringKeys.NoteWindowSave);
        CloseButton.Content = Strings.Get(StringKeys.CommonClose);
        OpenCopyButton.Content = Strings.Get(StringKeys.ConflictShowCopy);
        _autoSaveTimer.Interval = TimeSpan.FromSeconds(1.2);
        _autoSaveTimer.Tick += AutoSaveTimer_Tick;
        AppWindow.SetIcon("Assets/Tiles/NopeNoteIcon.ico");
        AppWindow.Closing += AppWindow_Closing;
    }

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        BackdropHelper.Apply(this);

        if (!_sizing)
        {
            double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
            AppWindow.Resize(new SizeInt32((int)(760 * scale), (int)(620 * scale)));
            _sizing = true;
        }

        await LoadAsync();
        Editor.Focus(FocusState.Programmatic);
    }

    private async Task LoadAsync()
    {
        try
        {
            VaultOpenResult opened = await _services.Vault.GetVaultAsync();
            if (opened.Store is null)
            {
                ShowError(VaultProblemText.Describe(opened));
                return;
            }

            NoteDocument? document = await opened.Store.ReadNoteAsync(_noteId);
            if (document is null)
            {
                ShowError(Strings.Get(StringKeys.NoteWindowMissing));
                return;
            }

            _draft = NoteDraft.Open(document);
            Editor.Text = document.Body;
            _writable = opened.Store.Capabilities.Writable;
            Editor.IsReadOnly = !_writable;
            SaveButton.IsEnabled = _writable;
            TitleTextBlock.Text = NoteTitle.Display(document.Summary.Title);
            Editor.IsEnabled = true;
        }
        catch (Exception exception)
        {
            ShowError(Describe(exception));
        }
    }

    private static string Describe(Exception exception) => ExceptionText.Describe(exception);

    private void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_draft is null)
        {
            return;
        }

        StatusTextBlock.Text = string.Empty;
        UpdateBodySizeStatus();
        _autoSaveTimer.Stop();
        if (_draft.IsDirty(Editor.Text))
        {
            _autoSaveTimer.Start();
        }
    }

    private void UpdateBodySizeStatus()
    {
        if (NoteBodySize.IsOverNoticeThreshold(Editor.Text))
        {
            StatusTextBlock.Text = Strings.Get(StringKeys.NoteBodyTooLarge);
        }
    }

    private async void AutoSaveTimer_Tick(object? sender, object e)
    {
        _autoSaveTimer.Stop();
        await SaveAsync();
    }

    private void SaveAccelerator_Invoked(
        KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _ = SaveAsync();
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        await SaveAsync();
    }

    private async Task<bool> SaveAsync()
    {
        NoteDraft? draft = _draft;
        if (draft is null || _saving || !_writable)
        {
            return false;
        }

        string text = Editor.Text;
        if (!draft.IsDirty(text))
        {
            StatusTextBlock.Text = Strings.Get(StringKeys.NoteWindowSaved);
            return true;
        }

        IVaultStore? store = _services.Vault.Store;
        if (store is null)
        {
            ShowError(Strings.Get(StringKeys.NoteWindowMissing));
            return false;
        }

        _saving = true;
        try
        {
            return await new NoteDraftSaver(store, this, NoteSaveLog.Instance)
                .SaveAsync(draft, text);
        }
        finally
        {
            _saving = false;
        }
    }

    void INoteDraftSaveObserver.Saved(NoteDocument document)
    {
        TitleTextBlock.Text = NoteTitle.Display(document.Summary.Title);
        StatusTextBlock.Text = Strings.Get(StringKeys.NoteWindowSaved);
        UpdateBodySizeStatus();
        _services.Vault.NotifyDataChanged();
    }

    void INoteDraftSaveObserver.Conflict(VaultConflictException conflict, string vaultRoot)
        => ShowConflict(conflict.ConflictPath, vaultRoot);

    void INoteDraftSaveObserver.Failed(Exception exception)
        => ShowError(exception.Message);

    private void ShowError(string message)
    {
        _conflictPath = null;
        OpenCopyButton.Visibility = Visibility.Collapsed;
        ErrorTextBlock.Text = message;
        ErrorTextBlock.Visibility = Visibility.Visible;
    }

    private void ShowConflict(string conflictPath, string vaultRoot)
    {
        string fullPath = NoteConflictPath.Resolve(conflictPath, vaultRoot);
        _conflictPath = fullPath;
        ErrorTextBlock.Text = Strings.Format(StringKeys.NoteWindowConflict, fullPath);
        ErrorTextBlock.Visibility = Visibility.Visible;
        OpenCopyButton.Visibility = Visibility.Visible;
    }

    private void OpenCopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_conflictPath is null)
        {
            return;
        }

        if (!ConflictNotice.TryShowInExplorer(_conflictPath))
        {
            ErrorTextBlock.Text = Strings.Get(StringKeys.ConflictOpenFailed);
        }
    }

    private async void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (await ConfirmCloseAsync())
        {
            _closing = true;
            Close();
        }
    }

    private async void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closing)
        {
            return;
        }

        if (_promptingClose)
        {
            args.Cancel = true;
            return;
        }

        if (_draft is null || !_draft.IsDirty(Editor.Text))
        {
            return;
        }

        args.Cancel = true;
        _promptingClose = true;
        try
        {
            if (await ConfirmCloseAsync())
            {
                _closing = true;
                Close();
            }
        }
        finally
        {
            _promptingClose = false;
        }
    }

    private async Task<bool> ConfirmCloseAsync()
    {
        if (_draft is null || !_draft.IsDirty(Editor.Text))
        {
            return true;
        }

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = Strings.Get(StringKeys.NoteWindowUnsavedTitle),
            Content = Strings.Get(StringKeys.NoteWindowUnsavedBody),
            PrimaryButtonText = Strings.Get(StringKeys.NoteWindowSave),
            SecondaryButtonText = Strings.Get(StringKeys.NoteWindowDiscard),
            CloseButtonText = Strings.Get(StringKeys.CommonCancel),
            DefaultButton = ContentDialogButton.Primary,
        };

        ContentDialogResult result = await DialogHost.ShowAsync(dialog);
        if (result == ContentDialogResult.Primary)
        {
            return await SaveAsync();
        }

        return result == ContentDialogResult.Secondary;
    }
}
