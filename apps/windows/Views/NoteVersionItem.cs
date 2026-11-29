using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using NopeNote.Windows.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NopeNote.Windows.Views;
internal sealed class NoteVersionItem
{
    public NoteVersionItem(VaultSnapshotInfo snapshot)
    {
        SnapshotName = snapshot.Name;
        Label = snapshot.TakenAt.LocalDateTime.ToString("g");
    }

    public string SnapshotName { get; }

    public string Label { get; }
}
