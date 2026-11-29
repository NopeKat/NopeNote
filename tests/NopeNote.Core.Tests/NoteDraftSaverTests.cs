using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteDraftSaverTests
{
    [Fact]
    public async Task SaveWritesTheEditedBody()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        NoteDocument document = (await store.ReadNoteAsync(VaultFixture.NoteId))!;
        NoteDraft draft = NoteDraft.Open(document);
        RecordingObserver observer = new();

        bool saved = await new NoteDraftSaver(store, observer, new RecordingLog()).SaveAsync(draft, "edited body");

        Assert.True(saved);
        Assert.Single(observer.SavedDocuments);
        NoteDocument? stored = await store.ReadNoteAsync(VaultFixture.NoteId);
        Assert.Contains("edited body", stored!.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConflictReportsTheCopyAndRebasesTheDraft()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        NoteDocument document = (await store.ReadNoteAsync(VaultFixture.NoteId))!;
        NoteDraft draft = NoteDraft.Open(document);

        // 别处先改一次，草稿手上的版本就过期了。
        await store.UpdateNoteAsync(VaultFixture.NoteId, title: "changed elsewhere");

        RecordingObserver observer = new();
        NoteDraftSaver saver = new(store, observer, new RecordingLog());

        bool first = await saver.SaveAsync(draft, "local text");
        Assert.False(first);
        Assert.Single(observer.Conflicts);
        Assert.Equal(fixture.Root, observer.Conflicts[0].VaultRoot);
        Assert.Empty(observer.SavedDocuments);

        // 重基之后，同一份草稿再存一次就能落到磁盘。
        bool second = await saver.SaveAsync(draft, "local text after rebase");
        Assert.True(second);
        Assert.Single(observer.SavedDocuments);
        NoteDocument? stored = await store.ReadNoteAsync(VaultFixture.NoteId);
        Assert.Contains("local text after rebase", stored!.Body, StringComparison.Ordinal);
    }

    private static async Task<IVaultStore> OpenAsync(VaultFixture fixture)
    {
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return opened.Store!;
    }

    private sealed record ConflictCall(VaultConflictException Conflict, string VaultRoot);

    private sealed class RecordingObserver : INoteDraftSaveObserver
    {
        private readonly List<NoteDocument> _saved = new();
        private readonly List<ConflictCall> _conflicts = new();
        private readonly List<Exception> _failures = new();

        public IReadOnlyList<NoteDocument> SavedDocuments => _saved;

        public IReadOnlyList<ConflictCall> Conflicts => _conflicts;

        public IReadOnlyList<Exception> Failures => _failures;

        public void Saved(NoteDocument document) => _saved.Add(document);

        public void Conflict(VaultConflictException conflict, string vaultRoot)
            => _conflicts.Add(new ConflictCall(conflict, vaultRoot));

        public void Failed(Exception exception) => _failures.Add(exception);
    }

    private sealed class RecordingLog : INoteSaveLog
    {
        private readonly List<string> _warnings = new();

        public IReadOnlyList<string> Warnings => _warnings;

        public void Warn(string message) => _warnings.Add(message);

        public void Error(string message, Exception exception)
        {
        }
    }
}
