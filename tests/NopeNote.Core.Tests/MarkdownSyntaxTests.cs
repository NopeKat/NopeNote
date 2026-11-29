using System.IO;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class MarkdownSyntaxTests
{
    [Fact]
    public void ImageLinesExposeAltAndPath()
    {
        Assert.True(MarkdownSyntax.TryParseImageLine("  ![cover shot](atts/a.png)  ", out string alt, out string path));
        Assert.Equal("cover shot", alt);
        Assert.Equal("atts/a.png", path);

        Assert.True(MarkdownSyntax.TryParseImageLine("![](a.png)", out alt, out path));
        Assert.Equal(string.Empty, alt);
        Assert.Equal("a.png", path);
    }

    [Fact]
    public void InlineImagesAndPlainTextAreNotImageLines()
    {
        Assert.False(MarkdownSyntax.TryParseImageLine("see ![x](y.png)", out _, out _));
        Assert.False(MarkdownSyntax.TryParseImageLine("plain text", out _, out _));
    }

    [Fact]
    public void LinkLinesExposeTextAndPath()
    {
        Assert.True(MarkdownSyntax.TryParseLinkLine("[Plan](Work/Plan.md)", out string text, out string path));
        Assert.Equal("Plan", text);
        Assert.Equal("Work/Plan.md", path);
        Assert.False(MarkdownSyntax.TryParseLinkLine("Plan -> Work/Plan.md", out _, out _));
    }

    [Fact]
    public void TableStartsOnlyWhenTheNextLineIsASeparator()
    {
        Assert.True(MarkdownSyntax.IsTableStart(new[] { "| a | b |", "| --- | --- |" }, 0));
        Assert.False(MarkdownSyntax.IsTableStart(new[] { "| a | b |", "| c | d |" }, 0));
        Assert.False(MarkdownSyntax.IsTableStart(new[] { "no pipes", "| --- | --- |" }, 0));
        Assert.False(MarkdownSyntax.IsTableStart(new[] { "| a | b |" }, 0));
    }

    [Fact]
    public void SeparatorNeedsAtLeastTwoColumns()
    {
        Assert.True(MarkdownSyntax.IsTableSeparator("| --- | --- |"));
        Assert.True(MarkdownSyntax.IsTableSeparator(":--- | ---:"));
        Assert.False(MarkdownSyntax.IsTableSeparator("| -- |"));
        Assert.False(MarkdownSyntax.IsTableSeparator("| text | text |"));
    }

    [Fact]
    public void RowsAreTrimmedAndSplitOnPipes()
    {
        Assert.Equal(new[] { "a", "b" }, MarkdownSyntax.SplitTableRow("| a | b |"));
        Assert.Equal(new[] { "a", "b", "c" }, MarkdownSyntax.SplitTableRow("a|b|c"));
        Assert.Equal(new[] { "a" }, MarkdownSyntax.SplitTableRow(" | a | "));
    }

    [Fact]
    public void AttachmentLinksMapOntoTheVaultAttachmentsFolder()
    {
        string vault = Path.Combine(Path.GetTempPath(), "nopenote-links", "vault");
        string? resolved = NoteLinks.ResolveVaultPath(vault, "../atts/x.png");

        Assert.NotNull(resolved);
        Assert.Equal(
            Path.Combine(vault, ".vault", "atts", "x.png"),
            resolved);
    }

    [Fact]
    public void PathsStayInsideTheVault()
    {
        string vault = Path.Combine(Path.GetTempPath(), "nopenote-links", "vault");

        Assert.NotNull(NoteLinks.ResolveVaultPath(vault, "notes/a.md"));
        Assert.NotNull(NoteLinks.ResolveVaultPath(vault, @"notes\a.md"));
        Assert.Null(NoteLinks.ResolveVaultPath(vault, "../secret.txt"));
        Assert.Null(NoteLinks.ResolveVaultPath(vault, @"..\vault2\secret.txt"));
    }
}
