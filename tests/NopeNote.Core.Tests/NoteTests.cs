using System;
using System.Collections.Generic;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public void NewDraftIsUntitledAndUnsaved()
    {
        Note note = new Note(Display);

        Assert.True(note.IsDraft);
        Assert.True(note.IsBodyLoaded);
        Assert.Equal("Untitled", note.DisplayTitle);
        Assert.True(note.HasUnsavedChanges);
        Assert.Equal(string.Empty, note.Excerpt);
        Assert.False(note.HasExcerpt);
        Assert.False(note.HasTags);
        Assert.False(note.HasFolder);
    }

    [Fact]
    public void HeadingLineBecomesTheTitle()
    {
        Note note = new Note(Display);

        note.Text = "# Weekly plan\nbody text";

        Assert.Equal("Weekly plan", note.DisplayTitle);
    }

    [Fact]
    public void FirstPlainLineBecomesTheFallbackTitle()
    {
        Note note = new Note(Display);

        note.Text = "- call mom\nmore";

        Assert.Equal("call mom", note.DisplayTitle);
    }

    [Fact]
    public void EmptyTextFallsBackToUntitled()
    {
        Note note = new Note(Display);

        note.Text = "   \n  ";

        Assert.Equal("Untitled", note.DisplayTitle);
    }

    [Fact]
    public void ExcerptCollapsesLinesAndTruncates()
    {
        Note note = new Note(Display);

        note.Text = "first line\n  second line";
        Assert.Equal("first line second line", note.Excerpt);
        Assert.True(note.HasExcerpt);

        note.Text = new string('a', 140);
        Assert.Equal(121, note.Excerpt.Length);
        Assert.EndsWith("…", note.Excerpt, StringComparison.Ordinal);
    }

    [Fact]
    public void SummaryNoteStartsWithoutBody()
    {
        NoteSummary summary = Summary("Daily note", new[] { "Work" }, "Work/Ideas");

        Note note = Note.FromSummary(summary, null, Display);

        Assert.False(note.IsDraft);
        Assert.False(note.IsBodyLoaded);
        Assert.Equal("Daily note", note.DisplayTitle);
        Assert.True(note.HasTags);
        Assert.True(note.HasFolder);
        Assert.False(note.HasUnsavedChanges);
        Assert.Equal(summary.Id, note.Id);
    }

    [Fact]
    public void UntitledSentinelIsLocalized()
    {
        NoteSummary summary = Summary("(Untitled note)", Array.Empty<string>());

        Note note = Note.FromSummary(summary, null, Display);

        Assert.Equal("Untitled", note.DisplayTitle);
    }

    [Fact]
    public void LoadedBodySyncsDocumentFields()
    {
        Note note = Note.FromSummary(Summary("Old"), null, Display);
        NoteDocument document = Document(
            note.Id,
            "fresh body",
            title: "New title",
            tags: new[] { "Home" },
            pinned: true,
            folder: "Personal");

        note.ApplyLoadedBody(document.Body, document.ContentHash, document);

        Assert.True(note.IsBodyLoaded);
        Assert.Equal("fresh body", note.Text);
        Assert.Equal("New title", note.DisplayTitle);
        Assert.Equal("Home", Assert.Single(note.Tags));
        Assert.True(note.IsPinned);
        Assert.Equal("Personal", note.Folder);
        Assert.Equal(document.Summary.Updated, note.Updated);
        Assert.Equal(document.ContentHash, note.ContentHash);
        Assert.False(note.HasUnsavedChanges);
    }

    [Fact]
    public void CachedBodyRebuildsTheDraftBaseline()
    {
        Note note = Note.FromSummary(Summary("Old"), null, Display);

        note.ApplyLoadedBody("cached body", "cache-hash", null);

        Assert.True(note.IsBodyLoaded);
        Assert.Equal("cached body", note.Text);
        Assert.Equal("cache-hash", note.ContentHash);
        Assert.Equal("Old", note.DisplayTitle);
        Assert.False(note.HasUnsavedChanges);
    }

    [Fact]
    public void FirstSaveAssignsTheIdAndClearsDirtyState()
    {
        Note note = new Note(Display);
        note.Text = "body";

        NoteDocument saved = Document(Guid.NewGuid(), "body", title: "Body");

        note.ApplySavedDocument(saved);

        Assert.False(note.IsDraft);
        Assert.Equal(saved.Summary.Id, note.Id);
        Assert.Equal("Body", note.DisplayTitle);
        Assert.Equal(saved.ContentHash, note.ContentHash);
        Assert.False(note.HasUnsavedChanges);
        Assert.Equal(saved.Summary.Updated, note.Updated);
    }

    [Fact]
    public void RestoredDocumentReplacesTheBodyAndBaseline()
    {
        Note note = Note.FromSummary(Summary("Old"), null, Display);
        note.ApplyLoadedBody("old body", "old-hash", null);

        NoteDocument restored = Document(note.Id, "restored body", title: "Restored");

        note.ApplyRestoredDocument(restored);

        Assert.Equal("restored body", note.Text);
        Assert.Equal("Restored", note.DisplayTitle);
        Assert.False(note.HasUnsavedChanges);
    }

    [Fact]
    public void EditingAfterSaveMakesTheNoteDirty()
    {
        Note note = new Note(Display);
        note.Text = "one";
        note.ApplySavedDocument(Document(Guid.NewGuid(), "one", title: "One"));

        note.Text = "two";

        Assert.True(note.HasUnsavedChanges);
    }

    private static NoteSummary Summary(
        string title,
        IReadOnlyList<string>? tags = null,
        string folder = "")
    {
        DateTimeOffset stamp = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        return new NoteSummary(
            Guid.NewGuid(),
            title,
            stamp,
            stamp,
            tags ?? Array.Empty<string>(),
            Pinned: false,
            folder,
            $".vault/notes/{Guid.NewGuid():N}.md");
    }

    private static NoteDocument Document(
        Guid id,
        string body,
        string title = "",
        IReadOnlyList<string>? tags = null,
        bool pinned = false,
        string folder = "")
    {
        DateTimeOffset stamp = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        NoteSummary summary = new(
            id,
            title,
            stamp,
            stamp,
            tags ?? Array.Empty<string>(),
            pinned,
            folder,
            $".vault/notes/{id:N}.md");

        return new NoteDocument(summary, body, Array.Empty<string>(), body)
        {
            ContentHash = "hash-" + id.ToString("N"),
        };
    }

    private sealed class FakeDisplayText : INoteDisplayText
    {
        public string Untitled => "Untitled";

        public string Broken => "Broken";

        public string Unreadable => "Unreadable";

        public string SelectionCheckName => "Select note";
    }
}
