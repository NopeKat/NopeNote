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
    private static readonly TimeSpan FilterDelay = TimeSpan.FromMilliseconds(200);

    private bool _isLoading;
    private bool _isReady;
    private bool _loadFailed;
    private int _filterVersion;
    private int _loadedVersion = -1;
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _filterDelayCts;
    private AppServices _services = null!;
    private string? _appliedQuery;
    private bool _isUpdatingFilters;
    private readonly SolidColorBrush _highlightBrush = new(Colors.Gold) { Opacity = 0.35 };

    public SearchPage()
    {
        ViewModel = new NotesViewModel(NoteDisplayText.Instance);
        InitializeComponent();
        _isReady = true;
        SearchTagFilter.PlaceholderText = Strings.Get(StringKeys.NotesAllTags);
        SearchFolderFilter.PlaceholderText = Strings.Get(StringKeys.NotesAllFolders);
        SearchTitleOnly.Content = Strings.Get(StringKeys.SearchTitleOnly);
        Loaded += SearchPage_Loaded;
    }

    public NotesViewModel ViewModel { get; }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is AppServices services)
        {
            _services = services;
        }
    }

    public void FocusSearch()
    {
        SearchInput.Focus(FocusState.Programmatic);
    }

    private async void SearchPage_Loaded(object sender, RoutedEventArgs e)
    {
        SearchInput.Focus(FocusState.Programmatic);
        await EnsureNotesLoadedAsync();
    }

}
