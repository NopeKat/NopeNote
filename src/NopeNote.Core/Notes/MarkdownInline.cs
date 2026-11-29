using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NopeNote.Core.Notes;

/// <summary>行内标记的种类。</summary>
public enum MarkdownInlineKind
{
    Text,
    Bold,
    Italic,
    Code,
    Link,
    WikiLink,
}

/// <summary>一段行内内容；链接把目标放在 <see cref="Target"/>，其余为 null。</summary>
public sealed record MarkdownInlineSegment(MarkdownInlineKind Kind, string Text, string? Target = null);

/// <summary>
/// 行内标记切分：粗体、斜体、行内代码、链接、双链，按出现顺序切成片段。
/// 未闭合的标记原样留在文本里。
/// </summary>
public static class MarkdownInline
{
    private static readonly Regex Pattern = new(
        @"(?<bold>\*\*(?<bt>[^*]+)\*\*)|(?<italic>\*(?<it>[^*]+)\*)|(?<code>`(?<ct>[^`]+)`)|(?<link>\[(?<lt>[^\]]+)\]\((?<lp>[^)]+)\))|(?<wiki>\[\[(?<wt>[^\]]+)\]\])",
        RegexOptions.Compiled);

    public static IReadOnlyList<MarkdownInlineSegment> Tokenize(string text)
    {
        var segments = new List<MarkdownInlineSegment>();
        int position = 0;
        foreach (Match match in Pattern.Matches(text))
        {
            if (match.Index > position)
            {
                segments.Add(new MarkdownInlineSegment(
                    MarkdownInlineKind.Text,
                    text[position..match.Index]));
            }

            if (match.Groups["bold"].Success)
            {
                segments.Add(new MarkdownInlineSegment(
                    MarkdownInlineKind.Bold,
                    match.Groups["bt"].Value));
            }
            else if (match.Groups["italic"].Success)
            {
                segments.Add(new MarkdownInlineSegment(
                    MarkdownInlineKind.Italic,
                    match.Groups["it"].Value));
            }
            else if (match.Groups["code"].Success)
            {
                segments.Add(new MarkdownInlineSegment(
                    MarkdownInlineKind.Code,
                    match.Groups["ct"].Value));
            }
            else if (match.Groups["link"].Success)
            {
                segments.Add(new MarkdownInlineSegment(
                    MarkdownInlineKind.Link,
                    match.Groups["lt"].Value,
                    match.Groups["lp"].Value));
            }
            else if (match.Groups["wiki"].Success)
            {
                segments.Add(new MarkdownInlineSegment(
                    MarkdownInlineKind.WikiLink,
                    match.Groups["wt"].Value));
            }

            position = match.Index + match.Length;
        }

        if (position < text.Length)
        {
            segments.Add(new MarkdownInlineSegment(
                MarkdownInlineKind.Text,
                text[position..]));
        }

        return segments;
    }
}
