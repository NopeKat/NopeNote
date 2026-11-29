using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NopeNote.Core.Notes;

/// <summary>
/// 笔记里的 [[双链]] 解析：判断某篇是否指向给定标题，以及列出所有指向它的笔记。
/// 只认整段标题或路径末段，比较不区分大小写。
/// </summary>
public static class NoteWikiLinks
{
    private static readonly Regex Pattern = new(
        @"\[\[(?<target>[^\]]+)\]\]",
        RegexOptions.Compiled);

    public static bool LinksTo(string text, string title)
    {
        foreach (Match match in Pattern.Matches(text))
        {
            string target = match.Groups["target"].Value.Trim();
            string lastSegment = target[(target.LastIndexOf('/') + 1)..];
            if (string.Equals(lastSegment, title, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(target, title, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>列出正文里链到目标笔记的其他笔记，目标自身按实例排除。</summary>
    public static IReadOnlyList<Note> FindSources(IReadOnlyList<Note> notes, Note target)
    {
        var sources = new List<Note>();
        foreach (Note note in notes)
        {
            if (!ReferenceEquals(note, target) && LinksTo(note.Text, target.DisplayTitle))
            {
                sources.Add(note);
            }
        }

        return sources;
    }
}
