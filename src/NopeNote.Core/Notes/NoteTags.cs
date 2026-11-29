using System;
using System.Collections.Generic;

namespace NopeNote.Core.Notes;

/// <summary>标签的解析、合并与比较；批量改标签和元数据栏共用同一套规则。</summary>
public static class NoteTags
{
    private static readonly char[] Separators = { ',', '，', '、' };

    /// <summary>按逗号、中文逗号、顿号切分，去空白、去重（不区分大小写），保留首次出现的写法。</summary>
    public static List<string> Parse(string text)
    {
        var tags = new List<string>();
        foreach (string part in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            string tag = part.Trim();
            if (tag.Length == 0)
            {
                continue;
            }

            if (!tags.Exists(existing =>
                    string.Equals(existing, tag, StringComparison.OrdinalIgnoreCase)))
            {
                tags.Add(tag);
            }
        }

        return tags;
    }

    /// <summary>把新标签并进现有标签，顺序保持原样，同名不重复。</summary>
    public static List<string> Merge(IReadOnlyList<string> existing, IReadOnlyList<string> added)
    {
        var merged = new List<string>(existing);
        foreach (string tag in added)
        {
            if (!merged.Exists(item =>
                    string.Equals(item, tag, StringComparison.OrdinalIgnoreCase)))
            {
                merged.Add(tag);
            }
        }

        return merged;
    }

    /// <summary>数量相同且逐个不区分大小写相等，才视为没有变化。</summary>
    public static bool Equal(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int index = 0; index < left.Count; index++)
        {
            if (!string.Equals(left[index], right[index], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
