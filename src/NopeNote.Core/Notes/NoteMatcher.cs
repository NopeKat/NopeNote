namespace NopeNote.Core.Notes;

/// <summary>
/// 唯一的匹配求值器：笔记列表过滤与搜索页共用同一份规则。
/// 分两阶段：<see cref="MatchesSummary"/> 只用摘要里已有的字段筛候选，
/// <see cref="Matches"/> 再用（按需读出的）正文做最终判断。
/// </summary>
public static class NoteMatcher
{
    /// <summary>
    /// 第一阶段：只靠标题、标签、文件夹和更新时间判断是否可能命中。
    /// 普通词在非仅标题模式下无法从摘要否定，因此一律保留为候选。
    /// </summary>
    public static bool MatchesSummary(NoteQuery query, NoteMatchTarget target)
    {
        if (!MatchesFilters(query, target))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(query.Text) || !query.UseSyntax)
        {
            return true;
        }

        foreach (NoteQueryToken token in NoteQueryParser.Parse(query.Text))
        {
            if (token.Kind == NoteQueryTokenKind.Tag)
            {
                if (!HasTag(target.Tags, token.Term))
                {
                    return false;
                }

                continue;
            }

            if (token.Kind == NoteQueryTokenKind.Folder)
            {
                if (!IsInFolder(target.Folder, token.Term))
                {
                    return false;
                }

                continue;
            }

            // 正文或标签仍可能命中，先留作候选。
            if (!query.TitleOnly)
            {
                continue;
            }

            if (token.Term.Length == 0)
            {
                continue;
            }

            if (!Contains(target.Title, token.Term))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>第二阶段：完整的匹配，对已加载正文的笔记求最终结果。</summary>
    public static bool Matches(NoteQuery query, NoteMatchTarget target)
    {
        if (!MatchesFilters(query, target))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(query.Text))
        {
            return true;
        }

        return query.UseSyntax
            ? MatchesSyntax(query, target)
            : MatchesPlain(query, target);
    }

    /// <summary>标签、文件夹与时间范围三个下拉条件的公共判断。</summary>
    private static bool MatchesFilters(NoteQuery query, NoteMatchTarget target)
    {
        if (query.Tag is not null && !HasTag(target.Tags, query.Tag))
        {
            return false;
        }

        if (query.Folder is not null && !IsInFolder(target.Folder, query.Folder))
        {
            return false;
        }

        if (query.Days > 0 && target.Updated.LocalDateTime < DateTime.Now.AddDays(-query.Days))
        {
            return false;
        }

        return true;
    }

    /// <summary>整串子串匹配：标题、正文或任一标签命中即可。</summary>
    private static bool MatchesPlain(NoteQuery query, NoteMatchTarget target)
    {
        if (Contains(target.Body, query.Text) || Contains(target.Title, query.Text))
        {
            return true;
        }

        foreach (string tag in target.Tags)
        {
            if (Contains(tag, query.Text))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>逐 token 匹配，支持 tag: / folder: / title: 前缀，每个 token 都必须命中。</summary>
    private static bool MatchesSyntax(NoteQuery query, NoteMatchTarget target)
    {
        foreach (NoteQueryToken token in NoteQueryParser.Parse(query.Text))
        {
            if (token.Kind == NoteQueryTokenKind.Tag)
            {
                if (!HasTag(target.Tags, token.Term))
                {
                    return false;
                }

                continue;
            }

            if (token.Kind == NoteQueryTokenKind.Folder)
            {
                if (!IsInFolder(target.Folder, token.Term))
                {
                    return false;
                }

                continue;
            }

            if (token.Term.Length == 0)
            {
                continue;
            }

            bool hit = Contains(target.Title, token.Term);
            if (!hit && !query.TitleOnly)
            {
                hit = Contains(target.Body, token.Term);
                foreach (string noteTag in target.Tags)
                {
                    if (Contains(noteTag, token.Term))
                    {
                        hit = true;
                        break;
                    }
                }
            }

            if (!hit)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>匹配该文件夹本身或其子文件夹；前缀相同的兄弟文件夹不算。</summary>
    private static bool IsInFolder(string noteFolder, string filter)
    {
        string normalized = filter.Trim().Trim('/');
        if (normalized.Length == 0)
        {
            return true;
        }

        return string.Equals(noteFolder, normalized, StringComparison.OrdinalIgnoreCase) ||
               noteFolder.StartsWith(normalized + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasTag(IReadOnlyList<string> tags, string tag)
    {
        foreach (string existing in tags)
        {
            if (string.Equals(existing, tag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(string text, string term)
        => text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
}
