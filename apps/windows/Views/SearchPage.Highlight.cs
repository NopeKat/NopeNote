using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using NopeNote.Windows.Services;
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.System;

namespace NopeNote.Windows.Views;

public sealed partial class SearchPage : Page
{
    private void SearchResultText_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is not TextBlock textBlock)
        {
            return;
        }

        textBlock.TextHighlighters.Clear();
        if (args.NewValue is Note note)
        {
            // 等绑定把 Text 写进来之后再按真实文本算范围。
            textBlock.DispatcherQueue.TryEnqueue(() => ApplyHighlight(textBlock, note));
        }
    }

    private void ApplyHighlight(TextBlock textBlock, Note note)
    {
        textBlock.TextHighlighters.Clear();

        string query = _appliedQuery ?? string.Empty;
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        var highlighter = new TextHighlighter { Background = _highlightBrush };
        int index = 0;
        while (highlighter.Ranges.Count < 30)
        {
            int match = note.Excerpt.IndexOf(query, index, StringComparison.OrdinalIgnoreCase);
            if (match < 0)
            {
                break;
            }

            highlighter.Ranges.Add(new TextRange(match, query.Length));
            index = match + query.Length;
        }

        if (highlighter.Ranges.Count > 0)
        {
            textBlock.TextHighlighters.Add(highlighter);
        }
    }
}
