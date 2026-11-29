using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.System;

namespace NopeNote.Windows.Views;

public sealed partial class SearchPage : Page
{
    private async Task EnsureNotesLoadedAsync()
    {
        if (_loadFailed)
        {
            ApplyFilterIfChanged();
            return;
        }

        // 页面缓存复用同一个实例，仓库和版本都没变就不重过滤。
        if (ViewModel.IsLoaded && ReferenceEquals(ViewModel.StoreOrNull, _services.Vault.Store))
        {
            if (_loadedVersion == _services.Vault.DataVersion)
            {
                ApplyFilterIfChanged();
                return;
            }

            try
            {
                await ViewModel.LoadAsync(_services.SearchIndex);
                _loadedVersion = _services.Vault.DataVersion;
                RefreshFilterChoices();
                ApplyFilter();
            }
            catch (Exception exception)
            {
                ShowError(string.IsNullOrWhiteSpace(exception.Message)
                    ? exception.GetType().Name
                    : exception.Message);
            }

            return;
        }

        if (_isLoading)
        {
            return;
        }

        _isLoading = true;
        UpdateViewState();

        try
        {
            VaultOpenResult opened = await _services.Vault.GetVaultAsync();
            if (opened.Store is null)
            {
                ShowError(VaultProblemText.Describe(opened));
                return;
            }

            ViewModel.Attach(opened.Store);
            await ViewModel.LoadAsync(_services.SearchIndex);
            _loadedVersion = _services.Vault.DataVersion;
            ErrorInfoBar.IsOpen = false;
        }
        catch (Exception exception)
        {
            ShowError(ExceptionText.Describe(exception));
        }
        finally
        {
            _isLoading = false;
            RefreshFilterChoices();
            UpdateIndexNotice();
            ApplyFilter();
        }
    }

    private void UpdateIndexNotice()
    {
        bool indexed = _services.SearchIndex.IsEnabled;
        if (indexed)
        {
            IndexNoticeTextBlock.Text = Strings.Get(StringKeys.SearchIndexNotice);
        }

        IndexNoticeTextBlock.Visibility = indexed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowError(string detail)
    {
        _loadFailed = true;
        string hint = Strings.Get(StringKeys.NotesVaultOpenFailedHint);
        ErrorInfoBar.Message = string.IsNullOrWhiteSpace(detail)
            ? Strings.Get(StringKeys.SearchPageVaultError)
            : $"{detail} {hint}";
        ErrorInfoBar.IsOpen = true;
    }
}
