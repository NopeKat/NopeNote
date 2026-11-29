using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace NopeNote.Core.Notes;

/// <summary>导出格式；新增格式时只在这里加分支。</summary>
public enum NoteExportFormat
{
    Markdown,
    Html,
}

/// <summary>
/// 导出的内容与落盘：Markdown 以标题作一级标题，HTML 用固定模板，
/// 统一 UTF-8 无 BOM 写出。
/// </summary>
public static class NoteExport
{
    public static string Build(string title, string body, NoteExportFormat format)
        => format == NoteExportFormat.Markdown
            ? $"# {title}\n\n{body}"
            : NoteHtmlExport.BuildDocument(title, body);

    public static async Task WriteAsync(
        string path,
        string title,
        string body,
        NoteExportFormat format)
    {
        await File.WriteAllTextAsync(
            path,
            Build(title, body, format),
            new UTF8Encoding(false));
    }
}
