using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteBatchRunnerTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public async Task ApplyUpdatesEachNoteAndClearsSelection()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        IReadOnlyList<Note> notes = await LoadAsync(store);
        foreach (Note note in notes)
        {
            note.IsSelected = true;
        }

        RecordingObserver observer = new();
        await new NoteBatchRunner(store, observer).ApplyAsync(notes, SetTagsAsync("batch"));

        Assert.Empty(observer.Missing);
        Assert.Empty(observer.Conflicts);
        Assert.Empty(observer.UpdateFailures);
        foreach (Note note in notes)
        {
            Assert.Contains("batch", note.Tags);
            Assert.False(note.IsSelected);
        }
    }

    [Fact]
    public async Task ApplySkipsNotesThatNoLongerExistAndKeepsGoing()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        IReadOnlyList<Note> notes = await LoadAsync(store);
        await store.TrashNoteAsync(VaultFixture.NoteId);

        RecordingObserver observer = new();
        await new NoteBatchRunner(store, observer).ApplyAsync(notes, SetTagsAsync("batch"));

        Assert.Single(observer.Missing);
        Assert.Empty(observer.UpdateFailures);
        Assert.All(notes, note => Assert.False(note.IsSelected));
    }

    [Fact]
    public async Task ApplyStopsOnConflict()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        Note note = (await LoadAsync(store))[0];
        note.IsSelected = true;

        RecordingObserver observer = new();
        await new NoteBatchRunner(store, observer).ApplyAsync(
            new[] { note },
            (target, vault, current) => vault.UpdateNoteAsync(
                target.Id,
                tags: new[] { "batch" },
                expectedUpdated: DateTimeOffset.MinValue,
                expectedHash: current.ContentHash));

        Assert.Single(observer.Conflicts);
        Assert.Empty(observer.UpdateFailures);
        Assert.True(note.IsSelected);
    }

    [Fact]
    public async Task DeleteReportsEveryDeletedNoteAndCountsThem()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        IReadOnlyList<Note> notes = await LoadAsync(store);

        RecordingObserver observer = new();
        int deleted = await new NoteBatchRunner(store, observer).DeleteAsync(notes);

        Assert.Equal(notes.Count, deleted);
        Assert.Equal(notes.Count, observer.DeletedNotes.Count);
        Assert.Empty(observer.DeleteFailures);
        foreach (Note note in notes)
        {
            Assert.Null(await store.ReadNoteAsync(note.Id));
        }
    }

    private static Func<Note, IVaultStore, NoteDocument, Task<NoteDocument>> SetTagsAsync(string tag)
        => (note, store, current) => store.UpdateNoteAsync(
            note.Id,
            tags: new[] { tag },
            expectedUpdated: current.Summary.Updated,
            expectedHash: current.ContentHash);

    private static async Task<IReadOnlyList<Note>> LoadAsync(IVaultStore store)
        => await NoteRepository.LoadAsync(store, new FakeIndex(), Display);

    private static async Task<IVaultStore> OpenAsync(VaultFixture fixture)
    {
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return opened.Store!;
    }

    private sealed class RecordingObserver : INoteBatchObserver
    {
        private readonly List<Note> _missing = new();
        private readonly List<VaultConflictException> _conflicts = new();
        private readonly List<Exception> _updateFailures = new();
        private readonly List<Exception> _deleteFailures = new();
        private readonly List<Note> _deleted = new();

        public IReadOnlyList<Note> Missing => _missing;

        public IReadOnlyList<VaultConflictException> Conflicts => _conflicts;

        public IReadOnlyList<Exception> UpdateFailures => _updateFailures;

        public IReadOnlyList<Exception> DeleteFailures => _deleteFailures;

        public IReadOnlyList<Note> DeletedNotes => _deleted;

        public void NoteMissing(Note note) => _missing.Add(note);

        public void Conflict(VaultConflictException conflict) => _conflicts.Add(conflict);

        public void UpdateFailed(Note note, Exception exception) => _updateFailures.Add(exception);

        public void DeleteFailed(Note note, Exception exception) => _deleteFailures.Add(exception);

        public void Deleted(Note note) => _deleted.Add(note);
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
}
