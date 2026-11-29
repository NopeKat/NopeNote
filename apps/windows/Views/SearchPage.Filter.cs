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
    private async void ApplyFilter()
    {
        // 先记录关键词，列表重建时模板里的高亮处理才能取到当前值。
        _appliedQuery = SearchInput.Text;

        string? tag = (SearchTagFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        string? folder = (SearchFolderFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        int days = (SearchDateFilter.SelectedItem as ComboBoxItem)?.Tag is int value ? value : 0;
        bool titleOnly = SearchTitleOnly.IsChecked == true;

        // 新输入直接取消上一次搜索，避免旧任务读完全库再覆盖结果。
        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        if (ViewModel.StoreOrNull is not null)
        {
            _isLoading = true;
            UpdateViewState();
            try
            {
                await ViewModel.ApplySearchAsync(
                    SearchInput.Text,
                    tag,
                    folder,
                    days,
                    titleOnly,
                    UpdateProgressText,
                    cts.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                ShowError(exception.Message);
            }
            finally
            {
                if (ReferenceEquals(cts, _searchCts))
                {
                    _isLoading = false;
                }
            }
        }

        if (cts.IsCancellationRequested)
        {
            return;
        }

        HideProgressText();
        UpdateViewState();
    }

    private void UpdateProgressText(int done, int total)
    {
        ProgressTextBlock.Text = string.Format(Strings.Get(StringKeys.SearchProgressFormat), done, total);
        ProgressTextBlock.Visibility = Visibility.Visible;
    }

    private void HideProgressText()
    {
        ProgressTextBlock.Visibility = Visibility.Collapsed;
    }

    private void RefreshFilterChoices()
    {
        _isUpdatingFilters = true;

        string? selectedTag = (SearchTagFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        SearchTagFilter.Items.Clear();
        SearchTagFilter.Items.Add(new ComboBoxItem { Content = Strings.Get(StringKeys.NotesAllTags), Tag = null });
        foreach (string tag in ViewModel.GetAvailableTags())
        {
            SearchTagFilter.Items.Add(new ComboBoxItem { Content = tag, Tag = tag });
        }

        SearchTagFilter.SelectedIndex = 0;
        if (selectedTag is not null)
        {
            foreach (object entry in SearchTagFilter.Items)
            {
                if (entry is ComboBoxItem item &&
                    string.Equals(item.Tag as string, selectedTag, StringComparison.OrdinalIgnoreCase))
                {
                    SearchTagFilter.SelectedItem = item;
                    break;
                }
            }
        }

        string? selectedFolder = (SearchFolderFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        SearchFolderFilter.Items.Clear();
        SearchFolderFilter.Items.Add(new ComboBoxItem { Content = Strings.Get(StringKeys.NotesAllFolders), Tag = null });
        foreach (string folder in ViewModel.GetAvailableFolders())
        {
            SearchFolderFilter.Items.Add(new ComboBoxItem { Content = folder, Tag = folder });
        }

        SearchFolderFilter.SelectedIndex = 0;
        if (selectedFolder is not null)
        {
            foreach (object entry in SearchFolderFilter.Items)
            {
                if (entry is ComboBoxItem item &&
                    string.Equals(item.Tag as string, selectedFolder, StringComparison.OrdinalIgnoreCase))
                {
                    SearchFolderFilter.SelectedItem = item;
                    break;
                }
            }
        }

        int selectedDays = (SearchDateFilter.SelectedItem as ComboBoxItem)?.Tag is int days ? days : 0;
        SearchDateFilter.Items.Clear();
        SearchDateFilter.Items.Add(new ComboBoxItem { Content = Strings.Get(StringKeys.SearchDateAny), Tag = 0 });
        SearchDateFilter.Items.Add(new ComboBoxItem { Content = Strings.Get(StringKeys.SearchDateWeek), Tag = 7 });
        SearchDateFilter.Items.Add(new ComboBoxItem { Content = Strings.Get(StringKeys.SearchDateMonth), Tag = 30 });
        SearchDateFilter.Items.Add(new ComboBoxItem { Content = Strings.Get(StringKeys.SearchDateYear), Tag = 365 });
        SearchDateFilter.SelectedIndex = 0;
        foreach (object entry in SearchDateFilter.Items)
        {
            if (entry is ComboBoxItem item && item.Tag is int value && value == selectedDays)
            {
                SearchDateFilter.SelectedItem = item;
                break;
            }
        }

        _isUpdatingFilters = false;
    }

    private void SearchFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingFilters && _isReady)
        {
            ScheduleApplyFilter();
        }
    }

    private void SearchTitleOnly_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingFilters && _isReady)
        {
            ScheduleApplyFilter();
        }
    }
}
