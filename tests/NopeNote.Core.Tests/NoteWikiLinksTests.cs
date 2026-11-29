using System;
using System.Collections.Generic;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class NoteWikiLinksTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public void PlainWikiLinkMatchesTheTitle()
    {
        Assert.True(NoteWikiLinks.LinksTo("see [[Plan]] for details", "Plan"));
    }

    [Fact]
    public void PathLinkMatchesItsLastSegment()
    {
        Assert.True(NoteWikiLinks.LinksTo("see [[Work/Plan]]", "Plan"));
        Assert.False(NoteWikiLinks.LinksTo("see [[Work/Plan]]", "Work"));
    }

    [Fact]
    public void ComparisonIgnoresCaseAndSurroundingSpaces()
    {
        Assert.True(NoteWikiLinks.LinksTo("[[  plan  ]]", "Plan"));
        Assert.True(NoteWikiLinks.LinksTo("[[PLAN]]", "plan"));
    }

    [Fact]
    public void TextWithoutLinksNeverMatches()
    {
        Assert.False(NoteWikiLinks.LinksTo(string.Empty, "Plan"));
        Assert.False(NoteWikiLinks.LinksTo("Plan", "Plan"));
        Assert.False(NoteWikiLinks.LinksTo("[[Planner]]", "Plan"));
    }

    [Fact]
    public void FindSourcesSkipsTheTargetAndNonLinkedNotes()
    {
        Note target = Make("Plan", "Plan\n\nno links here");
        Note linked = Make("Daily", "Daily\n\ntomorrow: [[Plan]]");
        Note unlinked = Make("Other", "Other\n\nnothing to see");

        Assert.Equal("Plan", target.DisplayTitle);

        IReadOnlyList<Note> sources = NoteWikiLinks.FindSources(
            new[] { target, linked, unlinked },
            target);

        Assert.Single(sources);
        Assert.Same(linked, sources[0]);
    }

    private static Note Make(string title, string body)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Note note = Note.FromSummary(
            new NoteSummary(
                Guid.NewGuid(),
                title,
                now,
                now,
                Array.Empty<string>(),
                false,
                string.Empty,
                title + ".md"),
            null,
            Display);
        note.Text = body;
        return note;
    }

    private sealed class FakeDisplayText : INoteDisplayText
    {
        public string Untitled => "Untitled";

        public string Broken => "Broken";

        public string Unreadable => "Unreadable";

        public string SelectionCheckName => "Select note";
    }
}
