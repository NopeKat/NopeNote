using System;
using System.Collections.Generic;

namespace NopeNote.Core.Notes;

/// <summary>
/// 列表页要的几个纯集合操作：可选文件夹（含各级父目录）、可选标签、
/// 置顶优先的排序。规则集中在这里，界面只负责绑定。
/// </summary>
public static class NoteCollections
{
    /// <summary>所有笔记的文件夹连同各级父目录，去重后按名称排序。</summary>
    public static IReadOnlyList<string> Folders(IReadOnlyList<Note> notes)
    {
        var folders = new List<string>();
        foreach (Note note in notes)
        {
            string path = note.Folder;
            while (path.Length > 0)
            {
                if (!folders.Exists(existing =>
                        string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)))
                {
                    folders.Add(path);
                }

                int separator = path.LastIndexOf('/');
                path = separator > 0 ? path[..separator] : string.Empty;
            }
        }

        folders.Sort(StringComparer.OrdinalIgnoreCase);
        return folders;
    }

    /// <summary>所有笔记用到的标签，不区分大小写去重（保留首次写法），排序后返回。</summary>
    public static IReadOnlyList<string> Tags(IReadOnlyList<Note> notes)
    {
        var tags = new List<string>();
        foreach (Note note in notes)
        {
            foreach (string tag in note.Tags)
            {
                if (!tags.Exists(existing =>
                        string.Equals(existing, tag, StringComparison.OrdinalIgnoreCase)))
                {
                    tags.Add(tag);
                }
            }
        }

        tags.Sort(StringComparer.OrdinalIgnoreCase);
        return tags;
    }

    /// <summary>筛选后把置顶的提到最前，两组各自保持原有先后顺序。</summary>
    public static IReadOnlyList<Note> Filter(IReadOnlyList<Note> notes, NoteQuery query)
    {
        var pinned = new List<Note>(notes.Count);
        var others = new List<Note>(notes.Count);

        foreach (Note note in notes)
        {
            if (!NoteMatcher.Matches(query, note.ToMatchTarget()))
            {
                continue;
            }

            (note.IsPinned ? pinned : others).Add(note);
        }

        pinned.AddRange(others);
        return pinned;
    }
}
