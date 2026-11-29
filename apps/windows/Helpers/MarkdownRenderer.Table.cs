using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NopeNote.Core.Notes;
using System.Collections.Generic;

namespace NopeNote.Windows.Helpers;

internal static partial class MarkdownRenderer
{
    private static int AddTable(StackPanel panel, string[] lines, int start)
    {
        string[] headers = MarkdownSyntax.SplitTableRow(lines[start]);
        int end = start + 2;
        var rows = new List<string[]>();
        while (end < lines.Length && lines[end].IndexOf('|') >= 0)
        {
            rows.Add(MarkdownSyntax.SplitTableRow(lines[end]));
            end++;
        }

        Grid grid = new() { ColumnSpacing = 0, RowSpacing = 0 };
        for (int column = 0; column < headers.Length; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int row = 0; row <= rows.Count; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (int column = 0; column < headers.Length; column++)
        {
            AddCell(grid, column, 0, headers[column], isHeader: true);
        }

        for (int row = 0; row < rows.Count; row++)
        {
            for (int column = 0; column < headers.Length; column++)
            {
                string value = column < rows[row].Length ? rows[row][column] : string.Empty;
                AddCell(grid, column, row + 1, value, isHeader: false);
            }
        }

        panel.Children.Add(new Border
        {
            BorderBrush = ResourceBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = grid,
        });

        return end;
    }

    private static void AddCell(Grid grid, int column, int row, string value, bool isHeader)
    {
        TextBlock text = BuildInline(value);
        text.Padding = new Thickness(8, 5, 8, 5);
        text.FontWeight = isHeader ? FontWeights.SemiBold : FontWeights.Normal;

        Border cell = new()
        {
            BorderBrush = ResourceBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(0, 0, column == 0 ? 0 : 1, row == 0 ? 0 : 1),
            Background = isHeader ? ResourceBrush("CardBackgroundFillColorSecondaryBrush") : null,
            Child = text,
        };

        Grid.SetColumn(cell, column);
        Grid.SetRow(cell, row);
        grid.Children.Add(cell);
    }
}
