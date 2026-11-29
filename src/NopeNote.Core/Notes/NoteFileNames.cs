using System.IO;

namespace NopeNote.Core.Notes;

/// <summary>导出文件名清洗：非法字符替换为短横线，两端空白去掉。</summary>
public static class NoteFileNames
{
    public static string Sanitize(string name)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '-');
        }

        return name.Trim();
    }
}
