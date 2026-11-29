using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using NopeNote.Core.Notes;
using System;

namespace NopeNote.Windows.Helpers;

/// <summary>
/// 行内排版：把一段文字按粗体、斜体、代码、链接、双链切成 Run。
/// </summary>
internal static partial class MarkdownRenderer
{
    private static void AddCheckItem(StackPanel panel, bool done, string text)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        stack.Children.Add(new TextBlock
        {
            Text = done ? "☑" : "☐",
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ResourceBrush("TextFillColorSecondaryBrush"),
        });

        TextBlock label = BuildInline(text);
        label.Opacity = done ? 0.6 : 1.0;
        stack.Children.Add(label);
        panel.Children.Add(stack);
    }

    private static TextBlock AddParagraph(StackPanel panel, string text, Thickness margin)
    {
        TextBlock block = BuildInline(text);
        block.Margin = margin;
        panel.Children.Add(block);
        return block;
    }

    private static TextBlock BuildInline(string text)
    {
        TextBlock block = new()
        {
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            LineHeight = 20,
        };

        foreach (MarkdownInlineSegment segment in MarkdownInline.Tokenize(text))
        {
            switch (segment.Kind)
            {
                case MarkdownInlineKind.Bold:
                    block.Inlines.Add(new Run
                    {
                        Text = segment.Text,
                        FontWeight = FontWeights.SemiBold,
                    });
                    break;
                case MarkdownInlineKind.Italic:
                    block.Inlines.Add(new Run
                    {
                        Text = segment.Text,
                        FontStyle = global::Windows.UI.Text.FontStyle.Italic,
                    });
                    break;
                case MarkdownInlineKind.Code:
                    block.Inlines.Add(new Run
                    {
                        Text = segment.Text,
                        FontFamily = new FontFamily("Consolas"),
                        Foreground = ResourceBrush("AccentTextFillColorPrimaryBrush"),
                    });
                    break;
                case MarkdownInlineKind.Link:
                    Hyperlink hyperlink = new();
                    hyperlink.Inlines.Add(new Run { Text = segment.Text });
                    if (segment.Target is not null &&
                        segment.Target.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        hyperlink.NavigateUri = new Uri(segment.Target);
                    }

                    block.Inlines.Add(hyperlink);
                    break;
                case MarkdownInlineKind.WikiLink:
                    block.Inlines.Add(new Run
                    {
                        Text = segment.Text,
                        Foreground = ResourceBrush("AccentTextFillColorPrimaryBrush"),
                    });
                    break;
                default:
                    block.Inlines.Add(new Run { Text = segment.Text });
                    break;
            }
        }

        return block;
    }
}
