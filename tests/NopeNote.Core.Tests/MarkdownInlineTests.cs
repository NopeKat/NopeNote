using System.Collections.Generic;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class MarkdownInlineTests
{
    [Fact]
    public void PlainTextBecomesOneSegment()
    {
        IReadOnlyList<MarkdownInlineSegment> segments = MarkdownInline.Tokenize("hello world");

        MarkdownInlineSegment segment = Assert.Single(segments);
        Assert.Equal(MarkdownInlineKind.Text, segment.Kind);
        Assert.Equal("hello world", segment.Text);
    }

    [Fact]
    public void BoldItalicAndCodeAreSplitFromSurroundingText()
    {
        IReadOnlyList<MarkdownInlineSegment> segments = MarkdownInline.Tokenize(
            "a **b** c *d* e `f`");

        Assert.Equal(6, segments.Count);
        Assert.Equal(MarkdownInlineKind.Text, segments[0].Kind);
        Assert.Equal("a ", segments[0].Text);
        Assert.Equal(MarkdownInlineKind.Bold, segments[1].Kind);
        Assert.Equal("b", segments[1].Text);
        Assert.Equal(MarkdownInlineKind.Italic, segments[3].Kind);
        Assert.Equal("d", segments[3].Text);
        Assert.Equal(MarkdownInlineKind.Code, segments[5].Kind);
        Assert.Equal("f", segments[5].Text);
    }

    [Fact]
    public void LinksKeepTheirLabelAndTarget()
    {
        IReadOnlyList<MarkdownInlineSegment> segments = MarkdownInline.Tokenize(
            "see [Plan](https://example.com/plan) now");

        Assert.Equal(3, segments.Count);
        Assert.Equal(MarkdownInlineKind.Link, segments[1].Kind);
        Assert.Equal("Plan", segments[1].Text);
        Assert.Equal("https://example.com/plan", segments[1].Target);
    }

    [Fact]
    public void WikiLinksBecomeTheirOwnSegment()
    {
        IReadOnlyList<MarkdownInlineSegment> segments = MarkdownInline.Tokenize("open [[Plan]]");

        Assert.Equal(MarkdownInlineKind.WikiLink, segments[1].Kind);
        Assert.Equal("Plan", segments[1].Text);
        Assert.Null(segments[1].Target);
    }

    [Fact]
    public void UnclosedMarkersStayAsText()
    {
        IReadOnlyList<MarkdownInlineSegment> segments = MarkdownInline.Tokenize("**unclosed and [broken](");

        MarkdownInlineSegment segment = Assert.Single(segments);
        Assert.Equal(MarkdownInlineKind.Text, segment.Kind);
        Assert.Equal("**unclosed and [broken](", segment.Text);
    }

    [Fact]
    public void AdjacentMatchesProduceNoEmptyTextSegments()
    {
        IReadOnlyList<MarkdownInlineSegment> segments = MarkdownInline.Tokenize("**a****b**");

        Assert.Equal(2, segments.Count);
        Assert.Equal(MarkdownInlineKind.Bold, segments[0].Kind);
        Assert.Equal("a", segments[0].Text);
        Assert.Equal("b", segments[1].Text);
    }
}
