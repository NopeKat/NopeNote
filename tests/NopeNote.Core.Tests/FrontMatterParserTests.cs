using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System;
using Xunit;

namespace NopeNote.Core.Tests;

public class FrontMatterParserTests
{
    private static readonly Guid Id = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static string Doc(string frontMatter, string body = "Body text.")
        => $"---\n{frontMatter.TrimEnd('\n')}\n---\n\n{body}";

    private const string Valid = """
        id: 11111111-1111-4111-8111-111111111111
        created: 2026-11-21T09:00:00Z
        updated: 2026-11-21T09:10:00Z
        title: Weekly plan
        tags: [work, home]
        pinned: true
        folder: Plans
        """;

    [Fact]
    public void ParsesEverySummaryField()
    {
        NoteDocument document = FrontMatterParser.Parse(Id, "note.md", Doc(Valid));

        Assert.Equal(Id, document.Summary.Id);
        Assert.Equal("Weekly plan", document.Summary.Title);
        Assert.Equal(new[] { "work", "home" }, document.Summary.Tags);
        Assert.True(document.Summary.Pinned);
        Assert.Equal("Plans", document.Summary.Folder);
        Assert.Equal("note.md", document.Summary.RelativePath);
        Assert.Equal("2026-11-21T09:00:00Z", document.Summary.Created.ToString("yyyy-MM-ddTHH:mm:ssZ"));
        Assert.Equal("Body text.", document.Body);
        Assert.Contains("title: Weekly plan", document.FrontMatterLines);
    }

    [Fact]
    public void MissingTitleFallsBackToTheFirstHeading()
    {
        string frontMatter = """
            id: 11111111-1111-4111-8111-111111111111
            created: 2026-11-21T09:00:00Z
            updated: 2026-11-21T09:10:00Z
            """;

        NoteDocument document = FrontMatterParser.Parse(Id, "note.md", Doc(frontMatter, "# From heading\nbody"));

        Assert.Equal("From heading", document.Summary.Title);
    }

    [Fact]
    public void MissingHeadingFallsBackToTheFirstPlainLine()
    {
        string frontMatter = """
            id: 11111111-1111-4111-8111-111111111111
            created: 2026-11-21T09:00:00Z
            updated: 2026-11-21T09:10:00Z
            """;

        NoteDocument document = FrontMatterParser.Parse(Id, "note.md", Doc(frontMatter, "- buy milk\nmore"));

        Assert.Equal("buy milk", document.Summary.Title);
    }

    [Fact]
    public void EmptyBodyKeepsTheUntitledSentinel()
    {
        string frontMatter = """
            id: 11111111-1111-4111-8111-111111111111
            created: 2026-11-21T09:00:00Z
            updated: 2026-11-21T09:10:00Z
            """;

        NoteDocument document = FrontMatterParser.Parse(Id, "note.md", Doc(frontMatter, string.Empty));

        Assert.Equal("(Untitled note)", document.Summary.Title);
    }

    [Fact]
    public void TagsMayOmitTheBracketsAndKeepQuotedCommas()
    {
        string frontMatter = """
            id: 11111111-1111-4111-8111-111111111111
            created: 2026-11-21T09:00:00Z
            updated: 2026-11-21T09:10:00Z
            tags: "one, two", plain
            """;

        NoteDocument document = FrontMatterParser.Parse(Id, "note.md", Doc(frontMatter));

        Assert.Equal(new[] { "one, two", "plain" }, document.Summary.Tags);
    }

    [Fact]
    public void CrLfInputParsesLikeLf()
    {
        NoteDocument document = FrontMatterParser.Parse(
            Id,
            "note.md",
            "---\r\nid: 11111111-1111-4111-8111-111111111111\r\ncreated: 2026-11-21T09:00:00Z\r\nupdated: 2026-11-21T09:10:00Z\r\ntitle: CrLf\r\n---\r\n\r\nBody.");

        Assert.Equal("CrLf", document.Summary.Title);
        Assert.Equal("Body.", document.Body);
        Assert.DoesNotContain('\r', document.RawText);
    }

    [Fact]
    public void RejectsTextWithoutAFence()
    {
        Assert.Throws<VaultFormatException>(() => FrontMatterParser.Parse(Id, "note.md", "body only"));
    }

    [Fact]
    public void RejectsAnUnterminatedFence()
    {
        Assert.Throws<VaultFormatException>(
            () => FrontMatterParser.Parse(Id, "note.md", "---\nid: 11111111-1111-4111-8111-111111111111\n"));
    }

    [Fact]
    public void RejectsAMismatchedId()
    {
        string frontMatter = Valid.Replace("11111111-1111-4111-8111-111111111111", Guid.Empty.ToString("D"));

        Assert.Throws<VaultFormatException>(() => FrontMatterParser.Parse(Id, "note.md", Doc(frontMatter)));
    }

    [Fact]
    public void RejectsAnUpdatedStampBeforeCreated()
    {
        string frontMatter = """
            id: 11111111-1111-4111-8111-111111111111
            created: 2026-11-21T09:10:00Z
            updated: 2026-11-21T09:00:00Z
            """;

        Assert.Throws<VaultFormatException>(() => FrontMatterParser.Parse(Id, "note.md", Doc(frontMatter)));
    }

    [Fact]
    public void RejectsATimestampWithoutUtcSeconds()
    {
        string frontMatter = """
            id: 11111111-1111-4111-8111-111111111111
            created: 2026-11-21T09:00:00+08:00
            updated: 2026-11-21T09:10:00Z
            """;

        Assert.Throws<VaultFormatException>(() => FrontMatterParser.Parse(Id, "note.md", Doc(frontMatter)));
    }
}
