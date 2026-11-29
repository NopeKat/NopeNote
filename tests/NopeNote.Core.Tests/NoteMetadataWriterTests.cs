using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteMetadataWriterTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public async Task MatchesOnlyReportsRealChanges()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        Note note = Assert.Single(await NoteRepository.LoadAsync(store, new FakeIndex(), Display));

        Assert.True(new NoteMetadataInput("工作, 周会", string.Empty, false).Matches(note));
        // 标签按顺序比较，换位置会被当成改动。
        Assert.False(new NoteMetadataInput("周会, 工作", string.Empty, false).Matches(note));
        Assert.False(new NoteMetadataInput("工作", string.Empty, false).Matches(note));
        Assert.False(new NoteMetadataInput("工作, 周会", string.Empty, true).Matches(note));
        Assert.False(new NoteMetadataInput("工作, 周会", "工作", false).Matches(note));
    }

    [Fact]
    public async Task SaveWritesTagsFolderAndPin()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        Note note = Assert.Single(await NoteRepository.LoadAsync(store, new FakeIndex(), Display));
        RecordingObserver observer = new();

        await new NoteMetadataWriter(store, observer).SaveAsync(
            note,
            new NoteMetadataInput("alpha, beta", "Work/Ideas", true));

        Assert.Single(observer.SavedNotes);
        Assert.Empty(observer.Conflicts);
        Assert.Equal(new[] { "alpha", "beta" }, note.Tags);
        Assert.Equal("Work/Ideas", note.Folder);
        Assert.True(note.IsPinned);

        NoteDocument? document = await store.ReadNoteAsync(note.Id);
        Assert.NotNull(document);
        Assert.Equal("Work/Ideas", document!.Summary.Folder);
        Assert.True(document.Summary.Pinned);
    }

    [Fact]
    public async Task SaveAlignsToDiskAndReportsConflictWhenTheNoteChangedElsewhere()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        Note note = Assert.Single(await NoteRepository.LoadAsync(store, new FakeIndex(), Display));
        await store.UpdateNoteAsync(note.Id, title: "changed elsewhere");

        RecordingObserver observer = new();
        NoteMetadataInput input = new("alpha", string.Empty, false);

        await new NoteMetadataWriter(store, observer).SaveAsync(note, input);

        Assert.Empty(observer.SavedNotes);
        Assert.Single(observer.Conflicts);
        Assert.Same(input, observer.Conflicts[0].Input);
        Assert.Equal("changed elsewhere", note.DisplayTitle);
    }

    private static async Task<IVaultStore> OpenAsync(VaultFixture fixture)
    {
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return opened.Store!;
    }

    private sealed class FakeIndex : INoteIndex
    {
        public void Configure(string vaultRoot, int noteCount)
        {
        }

        public void Prune(HashSet<Guid> keep)
        {
        }

        public Task SaveAsync() => Task.CompletedTask;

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

    private sealed record ConflictCall(Note Note, VaultConflictException Conflict, NoteMetadataInput Input);

    private sealed class RecordingObserver : INoteMetadataObserver
    {
        private readonly List<Note> _saved = new();
        private readonly List<Exception> _reloadFailures = new();
        private readonly List<Note> _gone = new();
        private readonly List<ConflictCall> _conflicts = new();
        private readonly List<Exception> _failures = new();

        public IReadOnlyList<Note> SavedNotes => _saved;

        public IReadOnlyList<Exception> ReloadFailures => _reloadFailures;

        public IReadOnlyList<Note> Gone => _gone;

        public IReadOnlyList<ConflictCall> Conflicts => _conflicts;

        public IReadOnlyList<Exception> Failures => _failures;

        public void Saved(Note note) => _saved.Add(note);

        public void ReloadFailed(Exception exception) => _reloadFailures.Add(exception);

        public void NoteGone(Note note) => _gone.Add(note);

        public void Conflict(Note note, VaultConflictException conflict, NoteMetadataInput input)
            => _conflicts.Add(new ConflictCall(note, conflict, input));

        public void Failed(Note note, Exception exception) => _failures.Add(exception);
    }
}
