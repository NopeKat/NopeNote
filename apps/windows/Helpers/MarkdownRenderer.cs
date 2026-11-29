using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NopeNote.Core.Notes;
using System;

namespace NopeNote.Windows.Helpers;

/// <summary>
/// Small Markdown renderer for the preview pane: headings, emphasis, lists,
/// checkboxes, quotes, code fences, tables and local images.
/// 这里只做逐行分派与空状态；每一类块自己一个部分文件。
/// </summary>
internal static partial class MarkdownRenderer
{
    internal static UIElement Render(string markdown, string vaultPath)
    {
        var panel = new StackPanel { Spacing = 6 };
        string[] lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        int index = 0;
        while (index < lines.Length)
        {
            string line = lines[index];

            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                index = AddCodeBlock(panel, lines, index);
                continue;
            }

            if (MarkdownSyntax.IsTableStart(lines, index))
            {
                index = AddTable(panel, lines, index);
                continue;
            }

            if (line.Length == 0)
            {
                index++;
                continue;
            }

            if (MarkdownSyntax.TryParseImageLine(line, out string alt, out string imagePath))
            {
                AddImage(panel, vaultPath, imagePath, alt);
                index++;
                continue;
            }

            if (MarkdownSyntax.TryParseLinkLine(line, out string linkText, out string linkPath) &&
                !linkPath.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                AddFileLink(panel, vaultPath, linkText, linkPath);
                index++;
                continue;
            }

            string trimmed = line.TrimStart();
            if (trimmed.StartsWith('#'))
            {
                AddHeading(panel, trimmed);
                index++;
                continue;
            }

            if (trimmed.StartsWith("- [ ]", StringComparison.Ordinal) ||
                trimmed.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase))
            {
                bool done = trimmed.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase);
                AddCheckItem(panel, done, trimmed[5..].Trim());
                index++;
                continue;
            }

            if (trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                AddParagraph(panel, "•  " + trimmed[2..], new Thickness(14, 0, 0, 0));
                index++;
                continue;
            }

            int dot = trimmed.IndexOf(". ", StringComparison.Ordinal);
            if (dot > 0 && dot <= 3 && int.TryParse(trimmed[..dot], out _))
            {
                AddParagraph(panel, trimmed, new Thickness(14, 0, 0, 0));
                index++;
                continue;
            }

            if (trimmed.StartsWith("> ", StringComparison.Ordinal))
            {
                TextBlock quote = AddParagraph(panel, trimmed[2..], new Thickness(12, 0, 0, 0));
                quote.FontStyle = global::Windows.UI.Text.FontStyle.Italic;
                quote.Foreground = ResourceBrush("TextFillColorSecondaryBrush");
                index++;
                continue;
            }

            AddParagraph(panel, line, new Thickness(0));
            index++;
        }

        if (panel.Children.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = Strings.Get(StringKeys.NotesPreviewEmpty),
                Foreground = ResourceBrush("TextFillColorSecondaryBrush"),
            });
        }

        return panel;
    }

    private static void AddHeading(StackPanel panel, string trimmed)
    {
        int level = 0;
        while (level < trimmed.Length && trimmed[level] == '#')
        {
            level++;
        }

        string heading = trimmed[level..].Trim();
        if (heading.Length == 0 || level > 6)
        {
            return;
        }

        panel.Children.Add(new TextBlock
        {
            Text = heading,
            FontSize = level switch { 1 => 24, 2 => 20, 3 => 17, _ => 15 },
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, level <= 2 ? 10 : 4, 0, 2),
        });
    }

    private static Brush ResourceBrush(string key)
    {
        if (Application.Current.Resources.TryGetValue(key, out object? value) && value is Brush brush)
        {
            return brush;
        }

        return new SolidColorBrush(Microsoft.UI.Colors.Gray);
    }
}
