using System;
using System.Collections.Generic;
using System.Linq;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class NoteCollectionsTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public void FoldersIncludeEveryParentLevelOnce()
    {
        IReadOnlyList<string> folders = NoteCollections.Folders(new[]
        {
            Make("a", folder: "Work/Ideas"),
            Make("b", folder: "work/ideas"),
            Make("c", folder: "Work"),
            Make("d", folder: string.Empty),
        });

        Assert.Equal(new[] { "Work", "Work/Ideas" }, folders);
    }

    [Fact]
    public void TagsAreDedupedIgnoringCaseAndSorted()
    {
        IReadOnlyList<string> tags = NoteCollections.Tags(new[]
        {
            Make("a", tags: new[] { "beta", "Alpha" }),
            Make("b", tags: new[] { "ALPHA" }),
        });

        Assert.Equal(new[] { "Alpha", "beta" }, tags);
    }

    [Fact]
    public void FilterKeepsOrderAndPutsPinnedFirst()
    {
        Note first = Make("first");
        Note pinned = Make("pinned", pinned: true);
        Note last = Make("last");

        IReadOnlyList<Note> result = NoteCollections.Filter(
            new[] { first, pinned, last },
            new NoteQuery());

        Assert.Equal(new[] { pinned, first, last }, result);
    }

    [Fact]
    public void FilterDropsNotesThatDoNotMatch()
    {
        Note alpha = Make("alpha");
        Note beta = Make("beta");

        IReadOnlyList<Note> result = NoteCollections.Filter(
            new[] { alpha, beta },
            new NoteQuery { Text = "alp" });

        Assert.Single(result);
        Assert.Same(alpha, result[0]);
    }

    [Fact]
    public void BodyIsNeededOnlyForAKeywordOutsideTitleOnlyMode()
    {
        Assert.True(new NoteQuery { Text = "x" }.RequiresBody);
        Assert.False(new NoteQuery { Text = "x", TitleOnly = true }.RequiresBody);
        Assert.False(new NoteQuery { Text = "   " }.RequiresBody);
        Assert.False(new NoteQuery { Tag = "t" }.RequiresBody);
    }

    private static Note Make(
        string title,
        string folder = "",
        IReadOnlyList<string>? tags = null,
        bool pinned = false)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return Note.FromSummary(
            new NoteSummary(
                Guid.NewGuid(),
                title,
                now,
                now,
                tags ?? Array.Empty<string>(),
                pinned,
                folder,
                title + ".md"),
            null,
            Display);
    }

    private sealed class FakeDisplayText : INoteDisplayText
    {
        public string Untitled => "Untitled";

        public string Broken => "Broken";

        public string Unreadable => "Unreadable";

        public string SelectionCheckName => "Select note";
    }
}
