using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NopeNote.Core.Notes;

/// <summary>
/// 预览用的 Markdown 语法判定：整行的图片/链接、表格起始行、表格行切分。
/// 只做识别，不产出任何界面元素。
/// </summary>
public static class MarkdownSyntax
{
    private static readonly Regex ImageLine = new(
        @"^!\[(?<alt>[^\]]*)\]\((?<path>[^)]+)\)\s*$",
        RegexOptions.Compiled);

    private static readonly Regex LinkLine = new(
        @"^\[(?<text>[^\]]+)\]\((?<path>[^)]+)\)\s*$",
        RegexOptions.Compiled);

    private static readonly Regex TableSeparator = new(
        @"^\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)+\|?$",
        RegexOptions.Compiled);

    /// <summary>整行就是一张图片：<c>![alt](path)</c>。</summary>
    public static bool TryParseImageLine(string line, out string alt, out string path)
    {
        Match match = ImageLine.Match(line.Trim());
        alt = match.Success ? match.Groups["alt"].Value : string.Empty;
        path = match.Success ? match.Groups["path"].Value : string.Empty;
        return match.Success;
    }

    /// <summary>整行就是一个链接：<c>[text](path)</c>。</summary>
    public static bool TryParseLinkLine(string line, out string text, out string path)
    {
        Match match = LinkLine.Match(line.Trim());
        text = match.Success ? match.Groups["text"].Value : string.Empty;
        path = match.Success ? match.Groups["path"].Value : string.Empty;
        return match.Success;
    }

    public static bool IsTableSeparator(string line) => TableSeparator.IsMatch(line.Trim());

    /// <summary>当前行含竖线，下一行是分隔行，才算表格开头。</summary>
    public static bool IsTableStart(IReadOnlyList<string> lines, int index)
    {
        if (index + 1 >= lines.Count || lines[index].IndexOf('|') < 0)
        {
            return false;
        }

        return IsTableSeparator(lines[index + 1]);
    }

    /// <summary>去掉首尾竖线，按竖线切开并逐格去空白。</summary>
    public static string[] SplitTableRow(string line)
    {
        string trimmed = line.Trim().Trim('|');
        return Array.ConvertAll(trimmed.Split('|'), cell => cell.Trim());
    }
}
