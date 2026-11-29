using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace NopeNote.Windows.Helpers;

/// <summary>
/// 确认类对话框的统一构造：标题、正文、一个主按钮、一个取消按钮。
/// 返回按钮布局之外的决定（要不要主按钮、带几段正文）仍由调用方给出。
/// </summary>
internal static class Dialogs
{
    public static ContentDialog Confirm(
        XamlRoot root,
        string title,
        object content,
        string primaryText,
        ContentDialogButton defaultButton = ContentDialogButton.None)
    {
        return new ContentDialog
        {
            XamlRoot = root,
            Title = title,
            Content = content,
            PrimaryButtonText = primaryText,
            CloseButtonText = Strings.Get(StringKeys.CommonCancel),
            DefaultButton = defaultButton,
        };
    }

    /// <summary>只有一个关闭按钮的提示框。</summary>
    public static ContentDialog Notice(XamlRoot root, string title, object content)
    {
        return new ContentDialog
        {
            XamlRoot = root,
            Title = title,
            Content = content,
            CloseButtonText = Strings.Get(StringKeys.CommonClose),
        };
    }

    /// <summary>带一个输入框的确认框，默认回车即提交。</summary>
    public static ContentDialog Prompt(XamlRoot root, string title, TextBox input, string primaryText)
    {
        ArgumentNullException.ThrowIfNull(input);
        return Confirm(root, title, input, primaryText, ContentDialogButton.Primary);
    }
}
