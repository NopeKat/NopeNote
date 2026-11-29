using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace NopeNote.Windows.Helpers;

/// <summary>布尔事实转可见性：true 显示，false 折叠。模型里不再出现 Visibility。</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is bool visible && visible ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility.Visible;
}
