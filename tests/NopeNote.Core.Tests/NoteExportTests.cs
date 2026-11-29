using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class NoteExportTests
{
    [Fact]
    public void MarkdownPutsTheTitleOnTopOfTheBody()
    {
        Assert.Equal("# Title\n\nBody line", NoteExport.Build("Title", "Body line", NoteExportFormat.Markdown));
    }

    [Fact]
    public void HtmlUsesTheSharedTemplate()
    {
        string html = NoteExport.Build("Title", "Body", NoteExportFormat.Html);

        Assert.Equal(NoteHtmlExport.BuildDocument("Title", "Body"), html);
    }

    [Fact]
    public async Task WriteWritesUtf8WithoutBom()
    {
        string path = Path.Combine(Path.GetTempPath(), "nopenote-export-" + Guid.NewGuid().ToString("N") + ".md");
        try
        {
            await NoteExport.WriteAsync(path, "Note", "正文", NoteExportFormat.Markdown);

            byte[] bytes = await File.ReadAllBytesAsync(path);
            Assert.Equal((byte)'#', bytes[0]);
            Assert.Equal("# Note\n\n正文", Encoding.UTF8.GetString(bytes));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task WriteReplacesAnExistingFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "nopenote-export-" + Guid.NewGuid().ToString("N") + ".html");
        File.WriteAllText(path, "old content");
        try
        {
            await NoteExport.WriteAsync(path, "Note", "Body", NoteExportFormat.Html);

            string text = await File.ReadAllTextAsync(path);
            Assert.DoesNotContain("old content", text);
            Assert.StartsWith("<!DOCTYPE html>", text);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
