using System.Net;

namespace NopeNote.Core.Notes;

/// <summary>导出为 HTML 的固定模板：标题与正文都做 HTML 转义，正文保持等宽换行。</summary>
public static class NoteHtmlExport
{
    public static string BuildDocument(string title, string body)
    {
        string escaped = WebUtility.HtmlEncode(body);
        string heading = WebUtility.HtmlEncode(title);
        return "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>" +
               heading +
               "</title><style>body{font-family:Segoe UI,sans-serif;max-width:760px;margin:40px auto;line-height:1.6;color:#222}h1{font-size:22px}pre{white-space:pre-wrap;background:#f5f5f5;padding:16px;border-radius:6px}</style></head><body><h1>" +
               heading +
               "</h1><pre>" +
               escaped +
               "</pre></body></html>";
    }
}
