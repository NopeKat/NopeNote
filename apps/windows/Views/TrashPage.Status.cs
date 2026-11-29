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
    private void OpenNotesButton_Click(object sender, RoutedEventArgs e)
    {
        Frame?.Navigate(typeof(NotesPage), _services);
    }

    private void ShowStatus(string title, string message, InfoBarSeverity severity)
    {
        _statusTimer.Stop();
        StatusBar.Show(StatusInfoBar, title, message, severity);
    }

    // 成功提示不常驻，几秒后自动收起；出错提示保持可见，等用户处理。
    private void ShowSuccess(string message)
    {
        ShowStatus(Strings.Get(StringKeys.TrashSuccessTitle), message, InfoBarSeverity.Success);
        _statusTimer.Start();
    }
}
