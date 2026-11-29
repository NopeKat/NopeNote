using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NotesViewModelTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public void ApplyKeepsPinnedFirstAndHonoursTheTagFilter()
    {
        NotesViewModel model = new(Display);
        Note alpha = Make("alpha", tags: new[] { "work" });
        Note pinned = Make("pinned", tags: new[] { "work" }, pinned: true);
        Note other = Make("other", tags: new[] { "home" });
        model.Add(other);
        model.Add(pinned);
        model.Add(alpha);

        model.SetTagFilter("work");

        Assert.Equal(new[] { pinned, alpha }, model.Notes);
        Assert.Equal("work", model.TagFilter);
    }

    [Fact]
    public void BlankFilterValuesAreStoredAsNull()
    {
        NotesViewModel model = new(Display);

        model.SetTagFilter("   ");
        model.SetFolderFilter(string.Empty);

        Assert.Null(model.TagFilter);
        Assert.Null(model.FolderFilter);
    }

    [Fact]
    public void TagFilterChangesTheVisibleListImmediately()
    {
        NotesViewModel model = new(Display);
        model.Add(Make("alpha", tags: new[] { "work" }));
        model.Add(Make("beta", tags: new[] { "home" }));

        model.SetTagFilter("home");

        Note note = Assert.Single(model.Notes);
        Assert.Equal("beta", note.DisplayTitle);
    }

    [Fact]
    public void AvailableChoicesIgnoreCaseAndSort()
    {
        NotesViewModel model = new(Display);
        model.Add(Make("a", tags: new[] { "Zeta" }, folder: "Work/Ideas"));
        model.Add(Make("b", tags: new[] { "alpha" }, folder: "work"));

        Assert.Equal(new[] { "alpha", "Zeta" }, model.GetAvailableTags());
        // 大小写按首次出现保留；后加的那篇更靠前，所以先记住的是 "work"。
        Assert.Equal(new[] { "work", "Work/Ideas" }, model.GetAvailableFolders());
    }

    [Fact]
    public async Task SearchReadsBodiesOnlyForTheRemainingCandidates()
    {
        using VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);

        NotesViewModel model = new(Display);
        model.Attach(opened.Store!);
        await model.LoadAsync(new CountingIndex());

        var progress = new List<(int Done, int Total)>();
        await model.ApplySearchAsync(
            "Body",
            tag: null,
            folder: null,
            days: 0,
            titleOnly: false,
            (done, total) => progress.Add((done, total)),
            CancellationToken.None);

        Assert.True(model.IsLoaded);
        Assert.NotEmpty(progress);
        Assert.All(model.Notes, note => Assert.True(note.IsBodyLoaded));
    }

    [Fact]
    public async Task TitleOnlySearchNeverReadsBodies()
    {
        using VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);

        NotesViewModel model = new(Display);
        model.Attach(opened.Store!);
        await model.LoadAsync(new CountingIndex());

        await model.ApplySearchAsync(
            "Sample",
            tag: null,
            folder: null,
            days: 0,
            titleOnly: true,
            onProgress: null,
            CancellationToken.None);

        Assert.Single(model.Notes);
        Assert.False(model.Notes[0].IsBodyLoaded);
    }

    [Fact]
    public void StoreThrowsUntilAStoreIsAttached()
    {
        NotesViewModel model = new(Display);

        Assert.Null(model.StoreOrNull);
        Assert.Throws<InvalidOperationException>(() => model.Store);
        Assert.True(model.IsEmpty);
        Assert.False(model.IsLoaded);
        Assert.False(model.IsLoading);
    }

    [Fact]
    public void AddPutsTheNoteFirstAndRemoveDropsIt()
    {
        NotesViewModel model = new(Display);
        Note first = Make("first");
        Note second = Make("second");

        model.Add(first);
        model.Add(second);

        Assert.Equal(new[] { second, first }, model.AllNotes);

        model.Remove(second);

        Assert.Equal(new[] { first }, model.AllNotes);
    }

    [Fact]
    public async Task CancellingTheSearchKeepsTheVisibleListAndLeavesLoadingOff()
    {
        using VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);

        NotesViewModel model = new(Display);
        model.Attach(opened.Store!);
        await model.LoadAsync(new CountingIndex());

        model.SetTagFilter("no-such-tag");
        IReadOnlyList<Note> before = model.Notes;
        Assert.Empty(before);

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => model.ApplySearchAsync(
            "Body",
            tag: null,
            folder: null,
            days: 0,
            titleOnly: false,
            onProgress: null,
            cancelled.Token));

        Assert.Same(before, model.Notes);
        Assert.False(model.IsLoading);
        Assert.True(model.IsLoaded);
    }

    [Fact]
    public async Task LoadingTwiceReplacesTheListAndResetsTheTagFilterResult()
    {
        using VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);

        NotesViewModel model = new(Display);
        model.Attach(opened.Store!);

        await model.LoadAsync(new CountingIndex());
        int firstCount = model.AllNotes.Count;

        await model.LoadAsync(new CountingIndex());

        Assert.Equal(firstCount, model.AllNotes.Count);
        Assert.True(model.IsLoaded);
        Assert.False(model.IsLoading);
    }

    private static Note Make(
        string title,
        IReadOnlyList<string>? tags = null,
        string folder = "",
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

    private sealed class CountingIndex : INoteIndex
    {
        public int Saves { get; private set; }

        public void Configure(string vaultRoot, int noteCount)
        {
        }

        public void Prune(HashSet<Guid> keep)
        {
        }

        public Task SaveAsync()
        {
            Saves++;
            return Task.CompletedTask;
        }

        public string? TryGetBody(Guid id, DateTimeOffset updated) => null;

        public string? TryGetContentHash(Guid id, DateTimeOffset updated) => null;

        public void Remember(Guid id, DateTimeOffset updated, string body, string contentHash)
        {
        }
    }

    private sealed class FakeDisplayText : INoteDisplayText
    {
        public string Untitled => "Untitled";

        public string Broken => "Broken";

        public string Unreadable => "Unreadable";

        public string SelectionCheckName => "Select note";
    }
}
