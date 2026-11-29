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
    private void SearchInput_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (_isReady)
        {
            ScheduleApplyFilter();
        }
    }

    // 连续输入时只让最后一次生效，避免每个按键都重建结果列表。
    private async void ScheduleApplyFilter()
    {
        int version = ++_filterVersion;
        _filterDelayCts?.Cancel();
        var delayCts = new CancellationTokenSource();
        _filterDelayCts = delayCts;

        try
        {
            await Task.Delay(FilterDelay, delayCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (version != _filterVersion || !_isReady)
        {
            return;
        }

        ApplyFilter();
    }

    private void SearchInput_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        _filterVersion++;
        ApplyFilter();
    }
}
