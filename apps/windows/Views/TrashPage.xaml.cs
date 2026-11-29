using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;


namespace NopeNote.Windows.Views;

public sealed partial class TrashPage : Page
{
    private IReadOnlyList<TrashItem> _items = Array.Empty<TrashItem>();
    private bool _isLoading;
    private IVaultStore? _loadedStore;
    private int _loadedVersion = -1;
    private AppServices _services = null!;
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(4) };

    public TrashPage()
    {
        InitializeComponent();
        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            StatusInfoBar.IsOpen = false;
        };
        Loaded += TrashPage_Loaded;
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is AppServices services)
        {
            _services = services;
        }
    }

    private async void TrashPage_Loaded(object sender, RoutedEventArgs e)
    {
        IVaultStore? store = _services.Vault.Store;
        if (_loadedStore is not null &&
            ReferenceEquals(_loadedStore, store) &&
            _loadedVersion == _services.Vault.DataVersion)
        {
            return;
        }

        await LoadAsync();
    }

}
