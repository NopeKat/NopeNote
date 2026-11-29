namespace NopeNote.Core.Notes;

/// <summary>查询里一个 token 的类型。</summary>
public enum NoteQueryTokenKind
{
    /// <summary>普通词：先看标题，再看正文与标签。</summary>
    Text,

    /// <summary>`title:` 前缀：只看标题。</summary>
    Title,

    /// <summary>`tag:` 前缀：按标签名精确匹配。</summary>
    Tag,

    /// <summary>`folder:` 前缀：匹配该文件夹及其子文件夹。</summary>
    Folder,
}

/// <summary>解析后的 token：类型加上去掉前缀后的词。</summary>
public readonly record struct NoteQueryToken(NoteQueryTokenKind Kind, string Term);

/// <summary>
/// 把查询文本切成 token：空格分隔，`tag:` / `folder:` / `title:` 前缀大小写不敏感。
/// 空词（例如只输入了 `title:`）原样保留，由求值器按各自的规则跳过或拒绝，
/// 以免搜索行为与旧实现出现差异。
/// </summary>
public static class NoteQueryParser
{
    private static readonly char[] Separators = { ' ' };

    public static IReadOnlyList<NoteQueryToken> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<NoteQueryToken>();
        }

        string[] parts = text.Split(
            Separators,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var tokens = new List<NoteQueryToken>(parts.Length);
        foreach (string part in parts)
        {
            if (part.StartsWith("tag:", StringComparison.OrdinalIgnoreCase))
            {
                tokens.Add(new NoteQueryToken(NoteQueryTokenKind.Tag, part[4..]));
                continue;
            }

            if (part.StartsWith("folder:", StringComparison.OrdinalIgnoreCase))
            {
                tokens.Add(new NoteQueryToken(NoteQueryTokenKind.Folder, part[7..]));
                continue;
            }

            if (part.StartsWith("title:", StringComparison.OrdinalIgnoreCase))
            {
                tokens.Add(new NoteQueryToken(NoteQueryTokenKind.Title, part[6..]));
                continue;
            }

            tokens.Add(new NoteQueryToken(NoteQueryTokenKind.Text, part));
        }

        return tokens;
    }
}
