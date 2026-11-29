using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;

namespace NopeNote.Windows.Helpers;

internal static partial class MarkdownRenderer
{
    private static int AddCodeBlock(StackPanel panel, string[] lines, int start)
    {
        int end = start + 1;
        while (end < lines.Length && !lines[end].TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            end++;
        }

        string code = string.Join("\n", lines[(start + 1)..end]);
        TextBlock text = new()
        {
            Text = code.Length == 0 ? " " : code,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 13,
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
        };

        panel.Children.Add(new Border
        {
            Background = ResourceBrush("CardBackgroundFillColorSecondaryBrush"),
            BorderBrush = ResourceBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12, 10, 12, 10),
            Child = text,
        });

        return Math.Min(end + 1, lines.Length);
    }
}
