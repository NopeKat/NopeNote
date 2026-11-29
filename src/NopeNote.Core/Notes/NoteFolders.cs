using System;

namespace NopeNote.Core.Notes;

/// <summary>文件夹路径的归一化：统一分隔符、去掉首尾斜杠、折叠重复斜杠。</summary>
public static class NoteFolders
{
    public static string Normalize(string? folder)
    {
        string value = (folder ?? string.Empty).Replace('\\', '/').Trim().Trim('/');
        while (value.Contains("//", StringComparison.Ordinal))
        {
            value = value.Replace("//", "/", StringComparison.Ordinal);
        }

        return value;
    }
}
