using Microsoft.UI.Xaml.Controls;

namespace NopeNote.Windows.Helpers;

/// <summary>
/// InfoBar 的统一填充：标题、正文、级别一次设完并展开。
/// 各页面仍各自决定什么时候收起来、要不要带重试或冲突按钮。
/// </summary>
internal static class StatusBar
{
    public static void Show(InfoBar bar, string title, string message, InfoBarSeverity severity)
    {
        bar.Title = title;
        bar.Message = message;
        bar.Severity = severity;
        bar.IsOpen = true;
    }
}
